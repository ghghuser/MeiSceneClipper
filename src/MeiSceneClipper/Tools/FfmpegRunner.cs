using System.Diagnostics;
using System.Text;
using MeiSceneClipper.UI;

namespace MeiSceneClipper.Tools;

/// <summary>
/// FFmpeg（tools/ffmpeg.exe）を実行する。引数は配列で渡し（文字列に連結しない）、標準出力・標準エラーは詰まらないよう
/// 読み捨て／末尾だけ保持する。中断できる。UIスレッドを止めないよう、呼び出し側は await する。
/// </summary>
internal static class FfmpegRunner
{
    public static string ExePath { get; } = Path.Combine(AppPaths.ExeDir, "tools", "ffmpeg.exe");

    public static bool Exists => File.Exists(ExePath);

    /// <summary>成功は null、失敗は原因（FFmpegの出力の末尾）を返す。</summary>
    public static async Task<string?> RunAsync(IReadOnlyList<string> args, CancellationToken cancel = default)
    {
        if (!Exists) return Loc.Format("ffmpeg.missing", ExePath);

        var info = new ProcessStartInfo(ExePath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            StandardErrorEncoding = Encoding.UTF8,
            StandardOutputEncoding = Encoding.UTF8,
        };
        foreach (var a in args) info.ArgumentList.Add(a);

        var tail = new Queue<string>();
        using var process = new Process { StartInfo = info };
        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is null) return;
            lock (tail)
            {
                tail.Enqueue(e.Data);
                while (tail.Count > 12) tail.Dequeue();
            }
        };
        process.OutputDataReceived += (_, _) => { }; // 読み捨て（詰まり防止）

        try
        {
            process.Start();
            process.BeginErrorReadLine();
            process.BeginOutputReadLine();
            await process.WaitForExitAsync(cancel).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            TryKill(process);
            return Loc.Get("ffmpeg.cancelled");
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            return Loc.Format("ffmpeg.start", ex.Message);
        }

        if (process.ExitCode == 0) return null;
        string text;
        lock (tail) text = string.Join("\n", tail);
        CrashLog.Write("ffmpeg.log", $"終了コード {process.ExitCode}\n引数: {string.Join(" ", args.Select(a => '"' + a + '"'))}\n{text}");
        return Loc.Format("ffmpeg.failed", process.ExitCode, tail.LastOrDefault() ?? "");
    }

    internal static void TryKill(Process p)
    {
        try { if (!p.HasExited) p.Kill(true); }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
    }
}

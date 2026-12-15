using System.Diagnostics;
using System.Text;
using MeiSceneClipper.Core;

namespace MeiSceneClipper.Tools;

/// <summary>元ファイルの音声の形式を調べる（ffmpeg.exe に -i だけ渡したときの表示を読む。ffprobeは使わない）。</summary>
internal static class FfmpegProbe
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);

    /// <summary>音声が見つからない・実行できない・時間切れのときは null。</summary>
    public static async Task<AudioInfo?> ProbeAsync(string path, CancellationToken cancel = default)
    {
        if (!FfmpegRunner.Exists) return null;
        var info = new ProcessStartInfo(FfmpegRunner.ExePath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            StandardErrorEncoding = Encoding.UTF8,
            StandardOutputEncoding = Encoding.UTF8,
        };
        foreach (var a in new[] { "-hide_banner", "-nostdin", "-i", path }) info.ArgumentList.Add(a);

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        linked.CancelAfter(Timeout);
        using var process = new Process { StartInfo = info };
        try
        {
            process.Start();
            var errorText = process.StandardError.ReadToEndAsync(linked.Token);
            var outputText = process.StandardOutput.ReadToEndAsync(linked.Token);
            await process.WaitForExitAsync(linked.Token).ConfigureAwait(true);
            var text = await errorText.ConfigureAwait(true);
            await outputText.ConfigureAwait(true);
            return AudioProbe.Parse(text);
        }
        catch (OperationCanceledException)
        {
            FfmpegRunner.TryKill(process);
            return null;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            return null;
        }
    }
}

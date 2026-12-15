using System.Globalization;

namespace MeiSceneClipper.Core;

/// <summary>無劣化カットの計画。FFmpegへ渡す引数（配列。文字列に連結しない）と、出力ファイルの名前の決め方。</summary>
public static class CutPlan
{
    /// <summary>
    /// 無劣化カットの引数。音声ストリームの先頭1本だけを、再エンコードせずにコピーする
    /// （動画・カバー画像は含めない）。入力の前に -ss を置くので、開始位置へ素早く移動する。
    /// </summary>
    public static List<string> BuildCutArgs(string input, string output, long startMs, long endMs) => new()
    {
        "-hide_banner", "-nostdin", "-y",
        "-ss", Seconds(startMs),
        "-i", input,
        "-t", Seconds(Math.Max(0, endMs - startMs)),
        "-map", "0:a:0",
        "-c:a", "copy",
        "-map_metadata", "0",
        output,
    };

    /// <summary>FFmpegの時刻指定（秒、小数3桁、小数点は常にピリオド）。</summary>
    public static string Seconds(long ms) => (ms / 1000.0).ToString("0.000", CultureInfo.InvariantCulture);

    /// <summary>
    /// 出力の拡張子。音声のファイルは元と同じ。動画のコンテナは音声だけを取り出すため、
    /// 音声向けの拡張子にする（mp4/mov/m4v→.m4a、mkv→.mka）。拡張子が無ければ .mka。
    /// </summary>
    public static string OutputExtension(string inputPath)
    {
        var ext = Path.GetExtension(inputPath).ToLowerInvariant();
        return ext switch
        {
            "" => ".mka",
            ".mp4" or ".mov" or ".m4v" => ".m4a",
            ".mkv" => ".mka",
            _ => ext,
        };
    }

    /// <summary>ファイル名に使えない文字を除く。空になったら空文字を返す。</summary>
    public static string Sanitize(string name)
    {
        var bad = new HashSet<char>(Path.GetInvalidFileNameChars()) { ':', '*', '?', '"', '<', '>', '|', '/', '\\' };
        var cleaned = new string(name.Where(c => !bad.Contains(c) && c >= ' ').ToArray()).Trim().TrimEnd('.');
        return cleaned;
    }

    /// <summary>
    /// 既定のファイル名（拡張子なし）。{元のタイトル}_{区間名（あれば）}_{開始}-{終了}。
    /// 時刻は 00h01m05s のように、時・分・秒（切り捨て）。
    /// </summary>
    public static string SuggestName(string sourceFileName, string rangeName, long startMs, long endMs)
    {
        var baseName = Sanitize(Path.GetFileNameWithoutExtension(sourceFileName));
        if (baseName.Length == 0) baseName = "audio";
        var part = Sanitize(rangeName);
        var times = $"{TimeToken(startMs)}-{TimeToken(endMs)}";
        return part.Length == 0 ? $"{baseName}_{times}" : $"{baseName}_{part}_{times}";
    }

    /// <summary>ファイル名用の時刻（例: 01h05m30s）。</summary>
    public static string TimeToken(long ms)
    {
        var total = Math.Max(0, ms) / 1000;
        return string.Create(CultureInfo.InvariantCulture, $"{total / 3600:00}h{total / 60 % 60:00}m{total % 60:00}s");
    }

    /// <summary>書き込み途中のファイル名。完了したら本来の名前へ移す（失敗しても本来のファイルを壊さない）。</summary>
    public static string TempPathFor(string outputPath) =>
        Path.Combine(Path.GetDirectoryName(outputPath) ?? "", Path.GetFileNameWithoutExtension(outputPath) + ".part" + Path.GetExtension(outputPath));
}

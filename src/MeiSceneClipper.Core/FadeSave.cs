namespace MeiSceneClipper.Core;

/// <summary>
/// フェード付き保存の計画。FFmpegへ渡す引数（配列。文字列に連結しない）を作る。
/// 圧縮音声（MP3・AAC・Opus・Vorbisなど）は、区間全体を元と同じコーデック・同じビットレートで再エンコードする。
/// 端だけを再エンコードして中央を無劣化でつなぐ方式は、試作で継ぎ目に無音の穴が出たため採用していない
/// （PROJECT.md「フェード付き保存の方式」）。WAV・FLAC・ALACは可逆のため、再エンコードしても音は変わらない。
/// </summary>
public static class FadeSave
{
    private const int DefaultKbps = 128;

    /// <summary>元と同じ形式で再エンコードするためのエンコーダ引数。フェード付き保存に未対応のコーデックは null。</summary>
    public static List<string>? EncoderArgs(AudioInfo info)
    {
        var codec = info.Codec.ToLowerInvariant();
        var kbps = info.BitrateKbps > 0 ? info.BitrateKbps : 0;
        switch (codec)
        {
            case "mp3": return Lossy("libmp3lame", kbps > 0 ? kbps : 192);
            case "aac": return Lossy("aac", kbps > 0 ? kbps : DefaultKbps);
            case "opus": return Lossy("libopus", kbps > 0 ? kbps : 96);
            case "vorbis": return Lossy("libvorbis", kbps > 0 ? kbps : DefaultKbps);
            case "wmav1" or "wmav2": return Lossy(codec, kbps > 0 ? kbps : DefaultKbps);
            case "flac": return new List<string> { "-c:a", "flac", "-sample_fmt", Wide(info) ? "s32" : "s16" };
            case "alac": return new List<string> { "-c:a", "alac", "-sample_fmt", Wide(info) ? "s32p" : "s16p" };
        }
        return codec.StartsWith("pcm_", StringComparison.Ordinal) ? new List<string> { "-c:a", codec } : null;
    }

    private static List<string> Lossy(string encoder, int kbps) =>
        new() { "-c:a", encoder, "-b:a", kbps.ToString(System.Globalization.CultureInfo.InvariantCulture) + "k" };

    /// <summary>16ビットを超える（s32 など）なら true。</summary>
    private static bool Wide(AudioInfo info) =>
        info.BitsPerSample > 16 || info.SampleFormat.StartsWith("s32", StringComparison.Ordinal);

    /// <summary>フェードの音量変化だけを行うフィルタ（直線）。フェードが無ければ空。時刻は切り出した範囲の先頭が0。</summary>
    public static string Filter(FadeSpan span)
    {
        var parts = new List<string>();
        if (span.FadeInMs > 0)
            parts.Add($"afade=t=in:st=0:d={CutPlan.Seconds(span.FadeInMs)}");
        if (span.FadeOutMs > 0)
            parts.Add($"afade=t=out:st={CutPlan.Seconds(span.LengthMs - span.FadeOutMs)}:d={CutPlan.Seconds(span.FadeOutMs)}");
        return string.Join(",", parts);
    }

    /// <summary>範囲を切り出して、フェードをかけ、エンコーダ引数どおりに出力する引数。</summary>
    public static List<string> BuildArgs(string input, string output, FadeSpan span, List<string> encoder)
    {
        var args = new List<string>
        {
            "-hide_banner", "-nostdin", "-y",
            "-ss", CutPlan.Seconds(span.StartMs),
            "-i", input,
            "-t", CutPlan.Seconds(span.LengthMs),
            "-map", "0:a:0",
        };
        var filter = Filter(span);
        if (filter.Length > 0)
        {
            args.Add("-af");
            args.Add(filter);
        }
        args.AddRange(encoder);
        args.Add("-map_metadata");
        args.Add("0");
        args.Add(output);
        return args;
    }
}

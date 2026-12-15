using System.Text.RegularExpressions;

namespace MeiSceneClipper.Core;

/// <summary>元の音声ストリームの情報。FFmpegへ「-i」だけを渡したときの表示から読み取る（ffprobeは同梱しない）。</summary>
/// <param name="Codec">FFmpegのコーデック名（mp3・aac・flac・pcm_s16le など）</param>
/// <param name="SampleRate">サンプルレート（Hz）。読み取れなければ 0</param>
/// <param name="SampleFormat">サンプル形式（s16・s32・fltp など）。読み取れなければ空</param>
/// <param name="BitsPerSample">実際のビット深度（s32 (24 bit) なら 24）。表示が無ければ 0</param>
/// <param name="BitrateKbps">表示されたビットレート（kb/s）。表示が無ければ 0</param>
public sealed record AudioInfo(string Codec, int SampleRate, string SampleFormat, int BitsPerSample, int BitrateKbps);

public static partial class AudioProbe
{
    [GeneratedRegex(@"Stream #\d+:\d+[^\r\n]*?: Audio: ([^\r\n]+)")]
    private static partial Regex AudioLine();

    [GeneratedRegex(@"^(\d+) Hz$")]
    private static partial Regex RateToken();

    [GeneratedRegex(@"^(\d+) kb/s")]
    private static partial Regex BitrateToken();

    [GeneratedRegex(@"^(u8p?|s16p?|s32p?|s64p?|fltp?|dblp?)\b")]
    private static partial Regex FormatToken();

    [GeneratedRegex(@"\((\d+) bit\)")]
    private static partial Regex BitsToken();

    /// <summary>最初の音声ストリームの情報。音声が見つからなければ null。</summary>
    public static AudioInfo? Parse(string ffmpegOutput)
    {
        var match = AudioLine().Match(ffmpegOutput);
        if (!match.Success) return null;
        var tokens = SplitTopLevel(match.Groups[1].Value);
        var codec = tokens[0].Split(' ', '(')[0].Trim();
        if (codec.Length == 0) return null;

        var rate = 0;
        var bitrate = 0;
        var format = "";
        var bits = 0;
        foreach (var token in tokens.Skip(1))
        {
            var rateMatch = RateToken().Match(token);
            if (rateMatch.Success) { rate = int.Parse(rateMatch.Groups[1].Value); continue; }
            var bitrateMatch = BitrateToken().Match(token);
            if (bitrateMatch.Success) { bitrate = int.Parse(bitrateMatch.Groups[1].Value); continue; }
            var formatMatch = FormatToken().Match(token);
            if (formatMatch.Success && format.Length == 0)
            {
                format = formatMatch.Groups[1].Value;
                var bitsMatch = BitsToken().Match(token);
                if (bitsMatch.Success) bits = int.Parse(bitsMatch.Groups[1].Value);
            }
        }
        return new AudioInfo(codec, rate, format, bits, bitrate);
    }

    /// <summary>括弧の外にあるカンマで区切る（「aac (LC) (mp4a / 0x6134706D)」を壊さない）。</summary>
    private static List<string> SplitTopLevel(string text)
    {
        var parts = new List<string>();
        var depth = 0;
        var start = 0;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c is '(' or '[') depth++;
            else if (c is ')' or ']') depth = Math.Max(0, depth - 1);
            else if (c == ',' && depth == 0)
            {
                parts.Add(text[start..i].Trim());
                start = i + 1;
            }
        }
        parts.Add(text[start..].Trim());
        return parts;
    }
}

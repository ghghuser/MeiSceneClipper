using System.Globalization;
using System.Text;

namespace MeiSceneClipper.Core;

/// <summary>フェードのかけ方（区間ごとに指定する）。保存形式は文字列（作業の記録に残るため）。</summary>
public static class FadeModes
{
    /// <summary>切り出し範囲の頭と終わりの内側でフェードする。出力の長さは範囲と同じ。</summary>
    public const string Inside = "inside";

    /// <summary>範囲の外側の余白でフェードする。範囲そのものの音量は変わらず、余白の分だけ長くなる。</summary>
    public const string Outside = "outside";

    /// <summary>知らない値は「範囲内」として扱う。</summary>
    public static string Normalize(string? mode) =>
        string.Equals(mode, Outside, StringComparison.OrdinalIgnoreCase) ? Outside : Inside;
}

/// <summary>新しい区間に付けるフェードの既定値（設定で変更する）。</summary>
public sealed record FadeDefaults(string Mode, double InSec, double OutSec);

/// <summary>実際に出力へ含める範囲と、フェードの長さ。時刻はミリ秒。</summary>
public readonly record struct FadeSpan(long StartMs, long EndMs, long FadeInMs, long FadeOutMs)
{
    public long LengthMs => EndMs - StartMs;

    /// <summary>フェードが1つでもあれば true（false なら、無劣化カットでよい）。</summary>
    public bool HasFade => FadeInMs > 0 || FadeOutMs > 0;
}

public static class FadePlan
{
    /// <summary>フェード秒数の上限。壊れた値や誤入力で、極端な長さにならないようにする。</summary>
    public const double MaxFadeSec = 600;

    /// <summary>0〜上限に収め、ミリ秒の精度に丸める。数値でなければ 0。</summary>
    public static double ClampSec(double sec) =>
        double.IsNaN(sec) || sec <= 0 ? 0 : Math.Min(Math.Round(sec, 3), MaxFadeSec);

    /// <summary>入力欄の秒数を読む（全角数字・小数点のカンマも可。空欄は 0）。数字でない・負の値は false。上限は超えない範囲に収める。</summary>
    public static bool TryParseSec(string text, out double sec)
    {
        sec = 0;
        var t = text.Normalize(NormalizationForm.FormKC).Replace(',', '.').Trim();
        if (t.Length == 0) return true;
        if (!double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ||
            double.IsNaN(v) || double.IsInfinity(v) || v < 0) return false;
        sec = ClampSec(v);
        return true;
    }

    /// <summary>
    /// 区間とフェード設定から、出力する範囲とフェード長を決める。
    /// 範囲内: 範囲は変えず、頭と終わりの内側でフェードする。長さの合計が範囲を超える場合は、比率を保って縮める。
    /// 範囲外: 範囲の前後の余白を含め、余白でフェードする。余白がファイルの端を超える場合は、ある分だけで止める。
    /// </summary>
    public static FadeSpan Compute(long startMs, long endMs, long fileLengthMs, string? mode, double fadeInSec, double fadeOutSec)
    {
        var limit = fileLengthMs > 0 ? fileLengthMs : long.MaxValue / 4;
        var a = Math.Clamp(Math.Min(startMs, endMs), 0, limit);
        var b = Math.Clamp(Math.Max(startMs, endMs), a, limit);
        var fadeIn = (long)Math.Round(ClampSec(fadeInSec) * 1000);
        var fadeOut = (long)Math.Round(ClampSec(fadeOutSec) * 1000);

        if (FadeModes.Normalize(mode) == FadeModes.Outside)
        {
            var from = Math.Max(0, a - fadeIn);
            var to = Math.Min(limit, b + fadeOut);
            return new FadeSpan(from, to, a - from, to - b);
        }

        var length = b - a;
        if (fadeIn + fadeOut > length)
        {
            var ratio = length / (double)(fadeIn + fadeOut);
            fadeIn = (long)Math.Floor(fadeIn * ratio);
            fadeOut = Math.Min(length - fadeIn, (long)Math.Floor(fadeOut * ratio));
        }
        return new FadeSpan(a, b, fadeIn, fadeOut);
    }
}

namespace MeiSceneClipper.Core;

/// <summary>時刻の表示と、移動量の計算。時刻はミリ秒の整数で持つ。</summary>
public static class TimeFormat
{
    /// <summary>h:mm:ss（tenths が true なら h:mm:ss.d）。負の値は0として扱う。</summary>
    public static string Format(long ms, bool tenths = false)
    {
        if (ms < 0) ms = 0;
        var total = ms / 1000;
        var text = $"{total / 3600}:{total % 3600 / 60:00}:{total % 60:00}";
        return tenths ? $"{text}.{ms % 1000 / 100}" : text;
    }

    /// <summary>現在位置から delta ミリ秒動かした位置。0〜長さの範囲に収める。</summary>
    public static long Move(long positionMs, long deltaMs, long lengthMs) =>
        Math.Clamp(positionMs + deltaMs, 0, Math.Max(0, lengthMs));
}

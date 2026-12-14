namespace MeiSceneClipper.Core;

/// <summary>再生位置に対する、表示範囲の動き方。</summary>
public enum FollowMode
{
    /// <summary>常に再生位置を中央に表示する。</summary>
    Lock,

    /// <summary>再生位置が右端を越えたら、次のページへ流す。</summary>
    Flow,

    /// <summary>自動では動かさない。手で自由に動かす。</summary>
    Free,
}

/// <summary>
/// タイムラインの表示範囲（どこからどこまでを見ているか）。拡大縮小・スクロール・再生への追従の計算を担う。
/// UIに依存しない。時刻はミリ秒の整数。
/// </summary>
public sealed class TimelineViewport
{
    /// <summary>これより狭くは拡大しない（秒単位の細かい調整には十分）。</summary>
    public const long MinSpanMs = 5_000;

    private static readonly long[] TickSteps =
    {
        1_000, 2_000, 5_000, 10_000, 15_000, 30_000, 60_000, 120_000, 300_000,
        600_000, 900_000, 1_800_000, 3_600_000, 7_200_000, 21_600_000,
    };

    public long LengthMs { get; private set; }
    public long StartMs { get; private set; }
    public long SpanMs { get; private set; }
    public long EndMs => StartMs + SpanMs;
    public bool IsZoomed => SpanMs < LengthMs;

    /// <summary>ファイルの長さを設定し、全体表示に戻す。</summary>
    public void SetLength(long lengthMs)
    {
        LengthMs = Math.Max(0, lengthMs);
        ZoomFull();
    }

    public void ZoomFull()
    {
        StartMs = 0;
        SpanMs = LengthMs;
    }

    public double MsToX(long ms, double widthPx) =>
        SpanMs <= 0 ? 0 : (ms - StartMs) * widthPx / SpanMs;

    /// <summary>横位置(px)に対応する時刻。0〜長さの範囲に収める。</summary>
    public long XToMs(double x, double widthPx)
    {
        if (widthPx <= 0 || SpanMs <= 0) return 0;
        return Math.Clamp(StartMs + (long)Math.Round(x / widthPx * SpanMs), 0, LengthMs);
    }

    /// <summary>anchorMs の画面上の位置を動かさずに拡大縮小する。factor が1より大きいと拡大。</summary>
    public void ZoomAt(long anchorMs, double factor)
    {
        if (LengthMs <= 0 || factor <= 0) return;
        var minSpan = Math.Min(MinSpanMs, LengthMs);
        var newSpan = Math.Clamp((long)Math.Round(SpanMs / factor), minSpan, LengthMs);
        var relative = SpanMs <= 0 ? 0.5 : (double)(anchorMs - StartMs) / SpanMs;
        SpanMs = newSpan;
        StartMs = (long)Math.Round(anchorMs - relative * newSpan);
        Clamp();
    }

    public void ScrollBy(long deltaMs)
    {
        StartMs += deltaMs;
        Clamp();
    }

    public void CenterOn(long ms)
    {
        StartMs = ms - SpanMs / 2;
        Clamp();
    }

    /// <summary>範囲外なら、その時刻が見える位置までスクロールする（移動・ジャンプ直後用）。変化したら true。</summary>
    public bool EnsureVisible(long ms)
    {
        if (ms >= StartMs && ms <= EndMs) return false;
        var before = StartMs;
        CenterOn(ms);
        return StartMs != before;
    }

    /// <summary>
    /// 再生中の追従。直前まで見えていた再生位置が右端を越えたときだけ、次のページへ送る。
    /// 利用者が手でスクロールして再生位置が見えない間は、勝手に戻さない。変化したら true。
    /// </summary>
    public bool Follow(long previousMs, long currentMs)
    {
        if (!IsZoomed) return false;
        if (previousMs < StartMs || previousMs > EndMs || currentMs <= EndMs) return false;
        var before = StartMs;
        StartMs = currentMs - SpanMs / 10;
        Clamp();
        return StartMs != before;
    }

    /// <summary>モードに応じた、再生中の表示の追従。変化したら true。</summary>
    public bool Track(FollowMode mode, long previousMs, long currentMs)
    {
        switch (mode)
        {
            case FollowMode.Lock:
                var before = StartMs;
                CenterOn(currentMs);
                return StartMs != before;
            case FollowMode.Flow: return Follow(previousMs, currentMs);
            default: return false;
        }
    }

    /// <summary>移動・ジャンプ直後の表示。フリーでは動かさない。変化したら true。</summary>
    public bool Reveal(FollowMode mode, long ms)
    {
        if (mode == FollowMode.Free) return false;
        if (mode == FollowMode.Flow) return EnsureVisible(ms);
        var before = StartMs;
        CenterOn(ms);
        return StartMs != before;
    }

    /// <summary>目盛りの間隔。隣の目盛りが minPx 以上離れる最小の間隔を返す。</summary>
    public long TickStepMs(double widthPx, double minPx)
    {
        if (SpanMs <= 0 || widthPx <= 0) return TickSteps[0];
        foreach (var step in TickSteps)
            if (step * widthPx / SpanMs >= minPx) return step;
        return TickSteps[^1];
    }

    private void Clamp() => StartMs = Math.Clamp(StartMs, 0, Math.Max(0, LengthMs - SpanMs));
}

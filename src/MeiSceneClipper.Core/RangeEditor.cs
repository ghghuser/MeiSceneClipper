namespace MeiSceneClipper.Core;

/// <summary>区間マーク（切り出し用）の追加・編集・削除。開始点は終了点より必ず前に保つ。</summary>
public static class RangeEditor
{
    /// <summary>区間の最小の長さ（ミリ秒）。</summary>
    public const long MinLengthMs = 100;

    /// <summary>区間を追加する。範囲は 0〜長さに収める。収めた結果が最小の長さに満たなければ追加せず null。fade があれば、その既定値を付ける。</summary>
    public static RangeMark? Add(Session s, int fileId, long startMs, long endMs, long lengthMs, string name = "", FadeDefaults? fade = null)
    {
        var a = Math.Clamp(Math.Min(startMs, endMs), 0, Math.Max(0, lengthMs));
        var b = Math.Clamp(Math.Max(startMs, endMs), 0, Math.Max(0, lengthMs));
        if (b - a < MinLengthMs) return null;
        var id = s.Ranges.Count == 0 ? 1 : s.Ranges.Max(r => r.Id) + 1;
        var range = new RangeMark
        {
            Id = id,
            Start = new TimePoint { FileId = fileId, TimeMs = a },
            End = new TimePoint { FileId = fileId, TimeMs = b },
            Name = name,
        };
        if (fade is not null)
        {
            range.FadeMode = FadeModes.Normalize(fade.Mode);
            range.FadeInSec = FadePlan.ClampSec(fade.InSec);
            range.FadeOutSec = FadePlan.ClampSec(fade.OutSec);
        }
        s.Ranges.Add(range);
        Sort(s.Ranges);
        return range;
    }

    /// <summary>フェードの設定を変える。秒数は 0〜上限に収める。変化したら true。</summary>
    public static bool SetFade(Session s, int id, string mode, double fadeInSec, double fadeOutSec)
    {
        var r = s.Ranges.FirstOrDefault(x => x.Id == id);
        if (r is null) return false;
        var m = FadeModes.Normalize(mode);
        var fadeIn = FadePlan.ClampSec(fadeInSec);
        var fadeOut = FadePlan.ClampSec(fadeOutSec);
        if (r.FadeMode == m && Math.Abs(r.FadeInSec - fadeIn) < 1e-9 && Math.Abs(r.FadeOutSec - fadeOut) < 1e-9) return false;
        r.FadeMode = m;
        r.FadeInSec = fadeIn;
        r.FadeOutSec = fadeOut;
        return true;
    }

    public static bool Remove(Session s, int id) => s.Ranges.RemoveAll(r => r.Id == id) > 0;

    public static bool Rename(Session s, int id, string name)
    {
        var r = s.Ranges.FirstOrDefault(x => x.Id == id);
        if (r is null || r.Name == name) return false;
        r.Name = name;
        return true;
    }

    /// <summary>開始点を動かす。終了点の手前（最小の長さ分）までに収める。変化したら true。</summary>
    public static bool SetStart(Session s, int id, long ms)
    {
        var r = s.Ranges.FirstOrDefault(x => x.Id == id);
        if (r is null) return false;
        var t = Math.Clamp(ms, 0, r.End.TimeMs - MinLengthMs);
        if (t == r.Start.TimeMs) return false;
        r.Start.TimeMs = t;
        Sort(s.Ranges);
        return true;
    }

    /// <summary>終了点を動かす。開始点の後（最小の長さ分）から、ファイルの長さまでに収める。変化したら true。</summary>
    public static bool SetEnd(Session s, int id, long ms, long lengthMs)
    {
        var r = s.Ranges.FirstOrDefault(x => x.Id == id);
        if (r is null) return false;
        var t = Math.Clamp(ms, r.Start.TimeMs + MinLengthMs, Math.Max(r.Start.TimeMs + MinLengthMs, lengthMs));
        if (t == r.End.TimeMs) return false;
        r.End.TimeMs = t;
        return true;
    }

    public static bool NudgeStart(Session s, int id, long deltaMs)
    {
        var r = s.Ranges.FirstOrDefault(x => x.Id == id);
        return r is not null && SetStart(s, id, r.Start.TimeMs + deltaMs);
    }

    public static bool NudgeEnd(Session s, int id, long deltaMs, long lengthMs)
    {
        var r = s.Ranges.FirstOrDefault(x => x.Id == id);
        return r is not null && SetEnd(s, id, r.End.TimeMs + deltaMs, lengthMs);
    }

    private static void Sort(List<RangeMark> ranges) =>
        ranges.Sort((a, b) => a.Start.TimeMs != b.Start.TimeMs ? a.Start.TimeMs.CompareTo(b.Start.TimeMs) : a.Id.CompareTo(b.Id));
}

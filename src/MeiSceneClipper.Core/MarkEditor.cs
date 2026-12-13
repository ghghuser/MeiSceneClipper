namespace MeiSceneClipper.Core;

/// <summary>ジャンプ用マークの追加・編集・削除と、前/次のマークの検索。</summary>
public static class MarkEditor
{
    public static Mark Add(Session s, int fileId, long timeMs, string name = "")
    {
        var id = s.Marks.Count == 0 ? 1 : s.Marks.Max(m => m.Id) + 1;
        var mark = new Mark { Id = id, FileId = fileId, TimeMs = Math.Max(0, timeMs), Name = name };
        s.Marks.Add(mark);
        Sort(s.Marks);
        return mark;
    }

    public static bool Remove(Session s, int id) => s.Marks.RemoveAll(m => m.Id == id) > 0;

    public static bool Rename(Session s, int id, string name)
    {
        var m = s.Marks.FirstOrDefault(x => x.Id == id);
        if (m is null || m.Name == name) return false;
        m.Name = name;
        return true;
    }

    /// <summary>位置を delta ミリ秒動かす。0〜長さの範囲に収め、並び順を整える。</summary>
    public static bool Move(Session s, int id, long deltaMs, long lengthMs)
    {
        var m = s.Marks.FirstOrDefault(x => x.Id == id);
        if (m is null) return false;
        var moved = TimeFormat.Move(m.TimeMs, deltaMs, lengthMs);
        if (moved == m.TimeMs) return false;
        m.TimeMs = moved;
        Sort(s.Marks);
        return true;
    }

    /// <summary>位置を指定した時刻へ動かす（現在位置に合わせる操作用）。0〜長さの範囲に収める。</summary>
    public static bool SetTime(Session s, int id, long timeMs, long lengthMs)
    {
        var m = s.Marks.FirstOrDefault(x => x.Id == id);
        if (m is null) return false;
        var t = Math.Clamp(timeMs, 0, Math.Max(0, lengthMs));
        if (t == m.TimeMs) return false;
        m.TimeMs = t;
        Sort(s.Marks);
        return true;
    }

    private static void Sort(List<Mark> marks) =>
        marks.Sort((a, b) => a.TimeMs != b.TimeMs ? a.TimeMs.CompareTo(b.TimeMs) : a.Id.CompareTo(b.Id));

    /// <summary>
    /// 現在位置より前のマーク。マークへ飛んだ直後に押しても、そのマーク自身ではなく1つ前へ行けるよう、
    /// 許容幅（既定0.8秒）以内のマークは「現在位置」とみなして除く。marks は時刻順。
    /// </summary>
    public static Mark? Previous(IReadOnlyList<Mark> marks, long posMs, long toleranceMs = 800) =>
        marks.LastOrDefault(m => m.TimeMs < posMs - toleranceMs);

    /// <summary>現在位置より後のマーク。許容幅（既定0.3秒）以内は現在位置とみなす。</summary>
    public static Mark? Next(IReadOnlyList<Mark> marks, long posMs, long toleranceMs = 300) =>
        marks.FirstOrDefault(m => m.TimeMs > posMs + toleranceMs);
}

namespace MeiSceneClipper.Core;

/// <summary>読み込んだ作業の記録が、整合しているかを検査する。壊れた記録を使わないための最小限の検査。</summary>
public static class SessionValidator
{
    /// <summary>問題があれば最初の1件の説明、なければ null。</summary>
    public static string? Check(Session? s)
    {
        if (s is null) return "内容が空";
        if (s.Version != 1) return $"未対応のversion: {s.Version}";
        if (s.Files is null || s.Files.Count == 0) return "filesが空";
        if (s.Marks is null || s.Ranges is null || s.Excludes is null || s.Position is null) return "必須の項目が無い";

        var fileIds = new HashSet<int>();
        foreach (var f in s.Files)
            if (f is null || f.Id <= 0 || !fileIds.Add(f.Id)) return "fileのidが不正または重複";

        if (!fileIds.Contains(s.Position.FileId) || s.Position.TimeMs < 0) return "positionが不正";

        var markIds = new HashSet<int>();
        foreach (var m in s.Marks)
        {
            if (m is null || m.Id <= 0 || !markIds.Add(m.Id)) return "markのidが不正または重複";
            if (!fileIds.Contains(m.FileId) || m.TimeMs < 0) return $"mark {m.Id} の位置が不正";
        }

        return CheckSpans(s, fileIds);
    }

    private static string? CheckSpans(Session s, HashSet<int> fileIds)
    {
        var rangeIds = new HashSet<int>();
        foreach (var r in s.Ranges)
        {
            if (r is null || r.Id <= 0 || !rangeIds.Add(r.Id)) return "rangeのidが不正または重複";
            if (r.Start is null || r.End is null) return $"range {r.Id} の点が無い";
            if (!fileIds.Contains(r.Start.FileId) || !fileIds.Contains(r.End.FileId)) return $"range {r.Id} のfileIdが不正";
        }

        var excludeIds = new HashSet<int>();
        foreach (var x in s.Excludes)
        {
            if (x is null || x.Id <= 0 || !excludeIds.Add(x.Id)) return "excludeのidが不正または重複";
            if (x.Start is null || x.End is null) return $"exclude {x.Id} の点が無い";
            if (!fileIds.Contains(x.Start.FileId) || !fileIds.Contains(x.End.FileId)) return $"exclude {x.Id} のfileIdが不正";
        }
        return null;
    }
}

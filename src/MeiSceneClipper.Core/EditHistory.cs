namespace MeiSceneClipper.Core;

/// <summary>
/// 「元に戻す」の履歴。マークの編集と、ファイルの切り替え（別のファイルを開いた操作）を、1本の履歴に積む。
/// 切り替えを取り消すと、前に開いていたファイルへ戻る。
/// </summary>
public sealed record HistoryEntry(string SessionKey, List<Mark>? MarksBefore, string? PreviousPath, List<RangeMark>? RangesBefore = null)
{
    /// <summary>true なら、別のファイルを開いた操作。PreviousPath が戻り先。</summary>
    public bool IsFileSwitch => MarksBefore is null && RangesBefore is null;
}

public sealed class EditHistory
{
    public const int MaxDepth = 100;

    private readonly List<HistoryEntry> _stack = new();

    /// <summary>マークを変更する直前に、変更前の複製を積む。</summary>
    public void PushMarks(string sessionKey, IEnumerable<Mark> marks)
    {
        var copy = marks.Select(m => new Mark { Id = m.Id, FileId = m.FileId, TimeMs = m.TimeMs, Name = m.Name }).ToList();
        Add(new HistoryEntry(sessionKey, copy, null));
    }

    /// <summary>区間マークを変更する直前に、変更前の複製を積む。</summary>
    public void PushRanges(string sessionKey, IEnumerable<RangeMark> ranges)
    {
        var copy = ranges.Select(r => new RangeMark
        {
            Id = r.Id, Name = r.Name, FadeMode = r.FadeMode, FadeInSec = r.FadeInSec, FadeOutSec = r.FadeOutSec,
            JoinCrossfade = r.JoinCrossfade,
            Start = new TimePoint { FileId = r.Start.FileId, TimeMs = r.Start.TimeMs },
            End = new TimePoint { FileId = r.End.FileId, TimeMs = r.End.TimeMs },
        }).ToList();
        Add(new HistoryEntry(sessionKey, null, null, copy));
    }

    /// <summary>別のファイルを開いた直後に、開いていた側のパスを積む。</summary>
    public void PushFileSwitch(string previousPath) => Add(new HistoryEntry("", null, previousPath));

    /// <summary>直前に積んだ項目を取り消す（変更が起きなかった場合用）。</summary>
    public void DropLast()
    {
        if (_stack.Count > 0) _stack.RemoveAt(_stack.Count - 1);
    }

    /// <summary>最後に積んだ項目を取り出す。無ければ null。</summary>
    public HistoryEntry? Pop()
    {
        if (_stack.Count == 0) return null;
        var last = _stack[^1];
        _stack.RemoveAt(_stack.Count - 1);
        return last;
    }

    public void Clear() => _stack.Clear();

    private void Add(HistoryEntry entry)
    {
        _stack.Add(entry);
        if (_stack.Count > MaxDepth) _stack.RemoveAt(0);
    }
}

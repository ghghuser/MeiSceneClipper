namespace MeiSceneClipper.Core;

/// <summary>マーク編集の「元に戻す」用。変更の直前に、マーク一覧の複製を積む。</summary>
public sealed class MarkHistory
{
    public const int MaxDepth = 100;

    private readonly List<List<Mark>> _stack = new();

    public void Push(IEnumerable<Mark> marks)
    {
        _stack.Add(marks.Select(m => new Mark { Id = m.Id, FileId = m.FileId, TimeMs = m.TimeMs, Name = m.Name }).ToList());
        if (_stack.Count > MaxDepth) _stack.RemoveAt(0);
    }

    /// <summary>直前に積んだ状態を取り消す（変更が起きなかった場合用）。</summary>
    public void DropLast()
    {
        if (_stack.Count > 0) _stack.RemoveAt(_stack.Count - 1);
    }

    /// <summary>最後に積んだ状態を取り出す。無ければ null。</summary>
    public List<Mark>? Pop()
    {
        if (_stack.Count == 0) return null;
        var last = _stack[^1];
        _stack.RemoveAt(_stack.Count - 1);
        return last;
    }

    public void Clear() => _stack.Clear();
}

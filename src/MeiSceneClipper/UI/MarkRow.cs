using MeiSceneClipper.Core;

namespace MeiSceneClipper.UI;

/// <summary>マーク一覧の1行。名前が空なら位置の時刻だけを表示する。</summary>
public sealed class MarkRow
{
    public MarkRow(Mark mark)
    {
        Mark = mark;
        var time = TimeFormat.Format(mark.TimeMs, tenths: true);
        Text = mark.Name.Length == 0 ? time : $"{time}  {mark.Name}";
    }

    public Mark Mark { get; }
    public string Text { get; }
}

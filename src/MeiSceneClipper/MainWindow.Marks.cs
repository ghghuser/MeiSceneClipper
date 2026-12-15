using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MeiSceneClipper.Core;
using MeiSceneClipper.UI;

namespace MeiSceneClipper;

// ジャンプ用マークの追加・一覧・移動。変更のたびに作業の記録へ即時保存し、「元に戻す」用の履歴を積む。
public partial class MainWindow
{
    private readonly EditHistory _history = new();
    private bool _suppressSelection;

    private void AddMarkButton_Click(object sender, RoutedEventArgs e) => AddMarkHere();

    private void AddMarkHere()
    {
        if (_session is null || !_player.IsOpen) return;
        AddMarkAt(TakeActionPosition());
    }

    private void AddMarkAt(long ms)
    {
        if (_session is null || !_player.IsOpen) return;
        _history.PushMarks(_sessionKey, _session.Marks);
        var mark = MarkEditor.Add(_session, _session.Files[0].Id, ms);
        OnMarksChanged(mark.Id);
    }

    private void OnMarksChanged(int? selectId)
    {
        RebuildMarkList(selectId);
        SaveSession();
    }

    private void RebuildMarkList(int? selectId)
    {
        var marks = _session?.Marks ?? new List<Mark>();
        var rows = marks.Select(m => new MarkRow(m)).ToList();
        _suppressSelection = true;
        MarkList.ItemsSource = rows;
        var selected = selectId is int id ? rows.FirstOrDefault(r => r.Mark.Id == id) : null;
        MarkList.SelectedItem = selected;
        if (selected is not null) MarkList.ScrollIntoView(selected);
        _suppressSelection = false;

        // 時間軸（メインと全体表示バー）にも、マークの位置を渡す
        var times = marks.Select(m => m.TimeMs).ToList();
        Timeline.Marks = times;
        Overview.Marks = times;
        Timeline.SelectedMarkMs = selected?.Mark.TimeMs;
    }

    private MarkRow? SelectedRow() => MarkList.SelectedItem as MarkRow;

    private Mark? SelectedMark() => SelectedRow()?.Mark;

    private void MarkList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_suppressSelection) Timeline.SelectedMarkMs = SelectedMark()?.TimeMs;
    }

    private MarkRow? RowAt(object? source)
    {
        if (source is not DependencyObject element) return null;
        var item = ItemsControl.ContainerFromElement(MarkList, element) as ListBoxItem;
        return item?.DataContext as MarkRow;
    }

    /// <summary>一覧のマークを押すと、その位置へ即座に移動する（すでに選択中でも移動する）。</summary>
    private void MarkList_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (RowAt(e.OriginalSource) is { IsEditing: false } row) SeekTo(row.Mark.TimeMs);
    }

    /// <summary>右クリックした行を選択してからメニューを出す。行の外なら選択を外し、メニューは出さない。</summary>
    private void MarkList_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e) =>
        MarkList.SelectedItem = RowAt(e.OriginalSource);

    private void JumpToPreviousMark()
    {
        if (_session is null || !_player.IsOpen) return;
        var mark = MarkEditor.Previous(_session.Marks, _player.PositionMs);
        if (mark is not null) JumpTo(mark);
    }

    private void JumpToNextMark()
    {
        if (_session is null || !_player.IsOpen) return;
        var mark = MarkEditor.Next(_session.Marks, _player.PositionMs);
        if (mark is not null) JumpTo(mark);
    }

    private void JumpTo(Mark mark)
    {
        SeekTo(mark.TimeMs);
        RebuildMarkList(mark.Id);
    }
}

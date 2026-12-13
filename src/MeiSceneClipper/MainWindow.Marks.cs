using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MeiSceneClipper.Core;
using MeiSceneClipper.UI;

namespace MeiSceneClipper;

// ジャンプ用マークの一覧と操作。変更のたびに作業の記録へ即時保存する。
public partial class MainWindow
{
    private bool _suppressSelection;
    private int _editingMarkId;

    private void AddMarkButton_Click(object sender, RoutedEventArgs e) => AddMarkHere();

    private void AddMarkHere()
    {
        if (_session is null || !_player.IsOpen) return;
        var mark = MarkEditor.Add(_session, _session.Files[0].Id, _player.PositionMs);
        OnMarksChanged(mark.Id);
    }

    private void OnMarksChanged(int? selectId)
    {
        RebuildMarkList(selectId);
        SaveSession();
    }

    private void RebuildMarkList(int? selectId)
    {
        var rows = (_session?.Marks ?? new List<Mark>()).Select(m => new MarkRow(m)).ToList();
        _suppressSelection = true;
        MarkList.ItemsSource = rows;
        var selected = selectId is int id ? rows.FirstOrDefault(r => r.Mark.Id == id) : null;
        MarkList.SelectedItem = selected;
        if (selected is not null) MarkList.ScrollIntoView(selected);
        _suppressSelection = false;
        UpdateMarkEditor();
    }

    private Mark? SelectedMark() => (MarkList.SelectedItem as MarkRow)?.Mark;

    private void UpdateMarkEditor()
    {
        var mark = SelectedMark();
        _editingMarkId = mark?.Id ?? 0;
        NameBox.IsEnabled = DeleteButton.IsEnabled = mark is not null;
        NameBox.Text = mark?.Name ?? "";
    }

    private void MarkList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_suppressSelection) UpdateMarkEditor();
    }

    /// <summary>一覧のマークを押すと、その位置へ即座に移動する（すでに選択中でも移動する）。</summary>
    private void MarkList_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is not DependencyObject source) return;
        var item = ItemsControl.ContainerFromElement(MarkList, source) as ListBoxItem;
        if (item?.DataContext is MarkRow row) SeekTo(row.Mark.TimeMs);
    }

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

    private void NudgeSelectedMark(long deltaMs)
    {
        var mark = SelectedMark();
        if (mark is null || _session is null) return;
        if (!MarkEditor.Move(_session, mark.Id, deltaMs, _player.LengthMs)) return;
        OnMarksChanged(mark.Id);
        SeekTo(mark.TimeMs); // 調整した位置を、すぐ聞き直せるようにする
    }

    private void DeleteButton_Click(object sender, RoutedEventArgs e)
    {
        var mark = SelectedMark();
        if (mark is null || _session is null) return;
        MarkEditor.Remove(_session, mark.Id);
        OnMarksChanged(null);
    }

    private void NameBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        CommitName();
        Focus(); // 入力欄から抜けて、キー操作（Spaceなど）を受け付ける状態に戻す
        e.Handled = true;
    }

    private void NameBox_LostFocus(object sender, RoutedEventArgs e) => CommitName();

    /// <summary>名前を確定する。入力中に別のマークを選んでも、入力を始めたマークへ反映する。</summary>
    private void CommitName()
    {
        if (_session is null || _editingMarkId == 0) return;
        if (!MarkEditor.Rename(_session, _editingMarkId, NameBox.Text)) return;
        // 一覧の作り直しは、クリックによる選択が終わってから行う（作り直すとクリックした行が消えるため）
        Dispatcher.InvokeAsync(() => OnMarksChanged(SelectedMark()?.Id));
    }
}

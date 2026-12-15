using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using MeiSceneClipper.Core;
using MeiSceneClipper.UI;

namespace MeiSceneClipper;

// マークの右クリックメニュー（名前変更・位置の調整・削除）と、名前のその場編集、元に戻す。
// 同じ操作の置き場所を増やさないため、これらの常設ボタンは置かない。
public partial class MainWindow
{
    private void BuildMarkMenu()
    {
        var menu = new ContextMenu();
        menu.Items.Add(MenuEntry(Loc.Get("main.menu.rename"), StartRename));
        menu.Items.Add(MenuEntry(Loc.Get("main.menu.setHere"), SetMarkToCurrentPosition));
        menu.Items.Add(MenuEntry(Loc.Format("main.menu.nudge.minus", "1"), () => NudgeSelectedMark(-1_000)));
        menu.Items.Add(MenuEntry(Loc.Format("main.menu.nudge.minus", "0.1"), () => NudgeSelectedMark(-100)));
        menu.Items.Add(MenuEntry(Loc.Format("main.menu.nudge.plus", "0.1"), () => NudgeSelectedMark(100)));
        menu.Items.Add(MenuEntry(Loc.Format("main.menu.nudge.plus", "1"), () => NudgeSelectedMark(1_000)));
        menu.Items.Add(MenuEntry(Loc.Get("main.menu.delete"), DeleteSelectedMark)); // 誤クリックを避けて最後に置く
        MarkList.ContextMenu = menu;
        MarkList.ContextMenuOpening += (_, e) =>
        {
            if (SelectedMark() is null) e.Handled = true; // 行の上でなければ出さない
        };
    }

    private static MenuItem MenuEntry(string header, Action action)
    {
        var item = new MenuItem { Header = header };
        item.Click += (_, _) => action();
        return item;
    }

    private void DeleteSelectedMark()
    {
        var mark = SelectedMark();
        if (mark is null || _session is null) return;
        _history.PushMarks(_sessionKey, _session.Marks);
        MarkEditor.Remove(_session, mark.Id);
        OnMarksChanged(null);
    }

    private void NudgeSelectedMark(long deltaMs)
    {
        var mark = SelectedMark();
        if (mark is null || _session is null) return;
        _history.PushMarks(_sessionKey, _session.Marks);
        if (!MarkEditor.Move(_session, mark.Id, deltaMs, _player.LengthMs))
        {
            _history.DropLast();
            return;
        }
        OnMarksChanged(mark.Id);
        SeekTo(mark.TimeMs); // 調整した位置を、すぐ聞き直せるようにする
    }

    private void SetMarkToCurrentPosition()
    {
        var mark = SelectedMark();
        if (mark is null || _session is null || !_player.IsOpen) return;
        var position = TakeActionPosition();
        _history.PushMarks(_sessionKey, _session.Marks);
        if (!MarkEditor.SetTime(_session, mark.Id, position, _player.LengthMs))
        {
            _history.DropLast();
            return;
        }
        OnMarksChanged(mark.Id);
    }

    /// <summary>
    /// 元に戻す（Ctrl+Z）。マークの編集は変更前へ、別のファイルを開いた操作は前のファイルへ戻す
    /// （前のファイルのマークと位置は、ファイルごとの記録から復元される）。
    /// </summary>
    private void Undo()
    {
        while (_history.Pop() is { } entry)
        {
            if (entry.IsFileSwitch)
            {
                var path = entry.PreviousPath!;
                if (File.Exists(path)) OpenFile(path, recordUndo: false);
                else ShowMessage(Loc.Format("main.err.undoFile", path));
                return;
            }
            if (_session is null || entry.SessionKey != _sessionKey) continue; // 別のファイルの編集は、ここでは戻せない
            if (entry.RangesBefore is not null)
            {
                _session.Ranges.Clear();
                _session.Ranges.AddRange(entry.RangesBefore);
                OnRangesChanged(null);
                return;
            }
            _session.Marks.Clear();
            _session.Marks.AddRange(entry.MarksBefore!);
            OnMarksChanged(null);
            return;
        }
    }

    // 名前のその場編集: Enterで確定、Escで取り消し、入力欄の外を押しても確定する
    private void StartRename()
    {
        if (SelectedRow() is not { } row) return;
        row.EditText = row.Mark.Name;
        row.IsEditing = true;
    }

    private void EditBox_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is not true || sender is not TextBox box) return;
        Dispatcher.InvokeAsync(() =>
        {
            box.Focus();
            box.SelectAll();
        }, DispatcherPriority.Input);
    }

    private void EditBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not TextBox { DataContext: INameEditRow row }) return;
        if (e.Key == Key.Enter)
        {
            CommitRename(row);
            Focus(); // 入力欄から抜けて、キー操作（Spaceなど）を受け付ける状態に戻す
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            row.IsEditing = false;
            Focus();
            e.Handled = true;
        }
    }

    private void EditBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox { DataContext: INameEditRow row }) CommitRename(row);
    }

    private void CommitRename(INameEditRow row)
    {
        if (!row.IsEditing || _session is null) return;
        row.IsEditing = false;
        if (row is RangeRow rangeRow)
        {
            CommitRangeRename(rangeRow);
            return;
        }
        var markRow = (MarkRow)row;
        _history.PushMarks(_sessionKey, _session.Marks);
        if (!MarkEditor.Rename(_session, markRow.Mark.Id, row.EditText.Trim()))
        {
            _history.DropLast();
            return;
        }
        // 一覧の作り直しは、クリックによる選択が終わってから行う（作り直すとクリックした行が消えるため）
        Dispatcher.InvokeAsync(() => OnMarksChanged(SelectedMark()?.Id));
    }
}

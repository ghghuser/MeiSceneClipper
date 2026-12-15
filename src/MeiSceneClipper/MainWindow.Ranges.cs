using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using MeiSceneClipper.Core;
using MeiSceneClipper.Tools;
using MeiSceneClipper.UI;

namespace MeiSceneClipper;

// 区間マーク（切り出し用）: 「[」「]」で指定、一覧と時間軸の帯、右クリックメニュー、無劣化カットの保存（Ctrl+S）。
public partial class MainWindow
{
    private long? _pendingStartMs;
    private bool _saving;
    private bool _suppressRangeSelection;

    private bool RangesActive => RangeTab.IsSelected;

    private RangeRow? SelectedRangeRow() => RangeList.SelectedItem as RangeRow;

    private RangeMark? SelectedRange() => SelectedRangeRow()?.Range;

    private void ShowOk(string text)
    {
        MessageText.ContextMenu = null;
        MessageText.Text = text;
        MessageText.Foreground = (Brush)FindResource("Brush.Ok"); // 緑=動作中・成功
        MessageText.Visibility = Visibility.Visible;
    }

    // ---- 指定（[ ]） ----

    private void RangeStartButton_Click(object sender, RoutedEventArgs e) => RangeStartHere();
    private void RangeEndButton_Click(object sender, RoutedEventArgs e) => RangeEndHere();
    private void RangeSaveButton_Click(object sender, RoutedEventArgs e) => SaveSelectedRange();

    /// <summary>現在位置を、新しい区間の開始点として置く（終了点は「]」で決める）。</summary>
    private void RangeStartHere()
    {
        if (_session is null || !_player.IsOpen) return;
        RangeStartAt(TakeActionPosition());
    }

    private void RangeStartAt(long ms)
    {
        if (_session is null || !_player.IsOpen) return;
        SideTabs.SelectedItem = RangeTab;
        _pendingStartMs = ms;
        RangeList.SelectedItem = null;
        Timeline.PendingStartMs = _pendingStartMs;
        Overview.PendingStartMs = _pendingStartMs;
        ShowOk(Loc.Format("main.range.pending", TimeFormat.Format(_pendingStartMs.Value, tenths: true)));
    }

    /// <summary>開始点を置いてあれば、現在位置までの区間を作る。無ければ、選んでいる区間の終了点を現在位置にする。</summary>
    private void RangeEndHere()
    {
        if (_session is null || !_player.IsOpen) return;
        RangeEndAt(TakeActionPosition());
    }

    private void RangeEndAt(long position)
    {
        if (_session is null || !_player.IsOpen) return;
        SideTabs.SelectedItem = RangeTab;
        if (_pendingStartMs is long start)
        {
            _history.PushRanges(_sessionKey, _session.Ranges);
            var range = RangeEditor.Add(_session, _session.Files[0].Id, start, position, _player.LengthMs);
            if (range is null)
            {
                _history.DropLast();
                ShowMessage(Loc.Get("main.range.tooShort"));
                return;
            }
            _pendingStartMs = null;
            ClearMessage();
            OnRangesChanged(range.Id);
            return;
        }
        if (SelectedRange() is not null)
        {
            EditSelectedRange((s, id) => RangeEditor.SetEnd(s, id, position, _player.LengthMs));
            return;
        }
        ShowMessage(Loc.Get("main.range.needStart"));
    }

    // ---- 一覧 ----

    private void OnRangesChanged(int? selectId)
    {
        RebuildRangeList(selectId);
        SaveSession();
    }

    private void RebuildRangeList(int? selectId)
    {
        var ranges = _session?.Ranges ?? new List<RangeMark>();
        var rows = ranges.Select(r => new RangeRow(r)).ToList();
        _suppressRangeSelection = true;
        RangeList.ItemsSource = rows;
        var selected = selectId is int id ? rows.FirstOrDefault(r => r.Range.Id == id) : null;
        RangeList.SelectedItem = selected;
        if (selected is not null) RangeList.ScrollIntoView(selected);
        _suppressRangeSelection = false;

        var spans = ranges.Select(r => (r.Start.TimeMs, r.End.TimeMs)).ToList();
        Timeline.Ranges = spans;
        Overview.Ranges = spans;
        Timeline.PendingStartMs = _pendingStartMs;
        Overview.PendingStartMs = _pendingStartMs;
        UpdateRangeSelection();
    }

    private void UpdateRangeSelection()
    {
        int? index = RangeList.SelectedIndex >= 0 ? RangeList.SelectedIndex : null;
        Timeline.SelectedRangeIndex = index;
        Overview.SelectedRangeIndex = index;
    }

    private void RangeList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_suppressRangeSelection) UpdateRangeSelection();
    }

    private RangeRow? RangeRowAt(object? source)
    {
        if (source is not DependencyObject element) return null;
        return (ItemsControl.ContainerFromElement(RangeList, element) as ListBoxItem)?.DataContext as RangeRow;
    }

    /// <summary>一覧の区間: クリックで表示をその区間の中央へ、ダブルクリックで再生位置を開始点へ移す。</summary>
    private void RangeList_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (RangeRowAt(e.OriginalSource) is not { IsEditing: false } row) return;
        if (e.ClickCount >= 2) SeekTo(row.Range.Start.TimeMs);
        else Timeline.CenterOnMs((row.Range.Start.TimeMs + row.Range.End.TimeMs) / 2);
    }

    private void RangeList_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e) =>
        RangeList.SelectedItem = RangeRowAt(e.OriginalSource);

    // ---- 右クリックメニュー ----

    private void BuildRangeMenu()
    {
        var menu = new ContextMenu();
        menu.Items.Add(MenuEntry(Loc.Get("main.menu.rename"), StartRenameRange));
        menu.Items.Add(MenuEntry(Loc.Get("main.range.menu.save"), SaveSelectedRange));
        menu.Items.Add(MenuEntry(Loc.Get("main.range.menu.startHere"), () =>
            EditSelectedRange((s, id) => RangeEditor.SetStart(s, id, TakeActionPosition()), seekToStart: true)));
        menu.Items.Add(MenuEntry(Loc.Get("main.range.menu.endHere"), () =>
            EditSelectedRange((s, id) => RangeEditor.SetEnd(s, id, TakeActionPosition(), _player.LengthMs))));
        foreach (var (key, arg, delta) in new[]
                 {
                     ("main.range.menu.start.minus", "1", -1_000L), ("main.range.menu.start.minus", "0.1", -100L),
                     ("main.range.menu.start.plus", "0.1", 100L), ("main.range.menu.start.plus", "1", 1_000L),
                 })
        {
            var d = delta;
            menu.Items.Add(MenuEntry(Loc.Format(key, arg), () =>
                EditSelectedRange((s, id) => RangeEditor.NudgeStart(s, id, d), seekToStart: true)));
        }
        foreach (var (key, arg, delta) in new[]
                 {
                     ("main.range.menu.end.minus", "1", -1_000L), ("main.range.menu.end.minus", "0.1", -100L),
                     ("main.range.menu.end.plus", "0.1", 100L), ("main.range.menu.end.plus", "1", 1_000L),
                 })
        {
            var d = delta;
            menu.Items.Add(MenuEntry(Loc.Format(key, arg), () =>
                EditSelectedRange((s, id) => RangeEditor.NudgeEnd(s, id, d, _player.LengthMs), seekToEnd: true)));
        }
        menu.Items.Add(MenuEntry(Loc.Get("main.menu.delete"), DeleteSelectedRange));
        RangeList.ContextMenu = menu;
        RangeList.ContextMenuOpening += (_, e) =>
        {
            if (SelectedRange() is null) e.Handled = true;
        };
    }

    /// <summary>選んでいる区間を、履歴を積んでから変更する。変化が無ければ履歴を戻す。調整後は、その端を聞き直せるよう移動する。</summary>
    private void EditSelectedRange(Func<Session, int, bool> change, bool seekToStart = false, bool seekToEnd = false)
    {
        var range = SelectedRange();
        if (range is null || _session is null) return;
        _history.PushRanges(_sessionKey, _session.Ranges);
        if (!change(_session, range.Id))
        {
            _history.DropLast();
            return;
        }
        OnRangesChanged(range.Id);
        if (seekToStart) SeekTo(range.Start.TimeMs);
        else if (seekToEnd) SeekTo(Math.Max(range.Start.TimeMs, range.End.TimeMs - 1_500)); // 終わりの少し前から聞く
    }

    private void DeleteSelectedRange()
    {
        var range = SelectedRange();
        if (range is null || _session is null) return;
        _history.PushRanges(_sessionKey, _session.Ranges);
        RangeEditor.Remove(_session, range.Id);
        OnRangesChanged(null);
    }

    private void StartRenameRange()
    {
        if (SelectedRangeRow() is not { } row) return;
        row.EditText = row.Range.Name;
        row.IsEditing = true;
    }

    private void CommitRangeRename(RangeRow row)
    {
        if (_session is null) return;
        _history.PushRanges(_sessionKey, _session.Ranges);
        if (!RangeEditor.Rename(_session, row.Range.Id, row.EditText.Trim()))
        {
            _history.DropLast();
            return;
        }
        Dispatcher.InvokeAsync(() => OnRangesChanged(SelectedRange()?.Id));
    }

    // ---- 保存（無劣化カット） ----

    private async void SaveSelectedRange()
    {
        if (_saving || _session is null || !_player.IsOpen) return;
        try
        {
            await SaveSelectedRangeAsync();
        }
        catch (Exception ex)
        {
            CrashLog.Write("MeiSceneClipper.log", $"区間の保存で例外\n{ex}");
            ShowMessage(Loc.Format("main.range.failed", ex.Message));
            EndSaving();
        }
    }

    private async Task SaveSelectedRangeAsync()
    {
        var range = SelectedRange();
        if (range is null)
        {
            ShowMessage(Loc.Get("main.range.needSelect"));
            return;
        }
        if (!FfmpegRunner.Exists)
        {
            ShowMessage(Loc.Format("ffmpeg.missing", FfmpegRunner.ExePath));
            return;
        }

        var source = _session!.Files[0].Path;
        var ext = CutPlan.OutputExtension(source);
        var dialog = new SaveFileDialog
        {
            Title = Loc.Get("main.range.dialogTitle"),
            FileName = CutPlan.SuggestName(Path.GetFileName(source), range.Name, range.Start.TimeMs, range.End.TimeMs) + ext,
            DefaultExt = ext,
            AddExtension = true,
            Filter = $"{ext}|*{ext}",
            OverwritePrompt = true,
        };
        var dir = Directory.Exists(_settings.LastSaveDir) ? _settings.LastSaveDir : Path.GetDirectoryName(source);
        if (!string.IsNullOrEmpty(dir)) dialog.InitialDirectory = dir;
        if (dialog.ShowDialog(this) != true) return;

        var output = dialog.FileName;
        if (string.Equals(Path.GetFullPath(output), Path.GetFullPath(source), StringComparison.OrdinalIgnoreCase))
        {
            ShowMessage(Loc.Get("main.range.sameFile"));
            return;
        }
        _settings.LastSaveDir = Path.GetDirectoryName(output) ?? "";
        ApplySettings();

        _saving = true;
        RangeSaveButton.IsEnabled = false;
        ShowOk(Loc.Format("main.range.saving", Path.GetFileName(output)));

        // 書き込み中は別名にし、完了してから本来の名前へ移す（失敗しても既存のファイルを壊さない）
        var temp = CutPlan.TempPathFor(output);
        var error = await FfmpegRunner.RunAsync(CutPlan.BuildCutArgs(source, temp, range.Start.TimeMs, range.End.TimeMs));
        if (error is null)
        {
            try
            {
                File.Move(temp, output, overwrite: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                error = ex.Message;
            }
        }
        if (error is not null)
        {
            TryDelete(temp);
            ShowMessage(Loc.Format("main.range.failed", error));
        }
        else
        {
            ShowOk(Loc.Format("main.range.saved", output));
            ShowSavedMenu(output);
        }
        EndSaving();
    }

    /// <summary>保存した結果の表示を右クリックすると、そのファイルのあるフォルダを開く。</summary>
    private void ShowSavedMenu(string path)
    {
        var menu = new ContextMenu();
        menu.Items.Add(MenuEntry(Loc.Get("main.range.openFolder"), () => OpenInExplorer(path)));
        MessageText.ContextMenu = menu;
    }

    private void OpenInExplorer(string path)
    {
        try
        {
            // エクスプローラーで、保存したファイルを選んだ状態で開く（無ければフォルダだけ）
            var arg = File.Exists(path) ? $"/select,\"{path}\"" : $"\"{Path.GetDirectoryName(path)}\"";
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", arg) { UseShellExecute = false });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            ShowMessage(Loc.Format("main.range.failed", ex.Message));
        }
    }

    private void EndSaving()
    {
        _saving = false;
        RangeSaveButton.IsEnabled = true;
    }

    private static void TryDelete(string path)
    {
        try { File.Delete(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}

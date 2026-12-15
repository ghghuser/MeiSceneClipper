using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using MeiSceneClipper.Core;
using MeiSceneClipper.Tools;
using MeiSceneClipper.UI;

namespace MeiSceneClipper;

// 保存。フェードなしは圧縮フレームをそのままコピー（無劣化）、ありは区間全体を元と同じ形式・ビットレートで再エンコードする。
// 手動（Ctrl+S: 名前を付けて）、自動（保存先フォルダと名前の規則）、一括（すべての区間。Ctrl+Shift+S）。
public partial class MainWindow
{
    private bool _saving;
    private CancellationTokenSource? _saveCts;
    private AudioInfo? _audioInfo;
    private string _audioInfoPath = "";

    private void RangeSaveButton_Click(object sender, RoutedEventArgs e) => SaveSelectedRange();
    private void RangeAutoSaveButton_Click(object sender, RoutedEventArgs e) => AutoSaveSelected();
    private void RangeBatchButton_Click(object sender, RoutedEventArgs e) => SaveAllRanges();
    private void SaveCancelButton_Click(object sender, RoutedEventArgs e) => _saveCts?.Cancel();

    private void AutoSaveSelected()
    {
        var ranges = SelectedRanges();
        if (ranges.Count == 0) ShowMessage(Loc.Get("main.range.needSelect"));
        else SaveToFolder(ranges);
    }

    private void SaveAllRanges()
    {
        if (_session is null || _session.Ranges.Count == 0) ShowMessage(Loc.Get("main.save.noRanges"));
        else SaveToFolder(_session.Ranges.ToList());
    }

    private void BeginSaving()
    {
        _saving = true;
        _saveCts = new CancellationTokenSource();
        SetSaveButtons(idle: false);
    }

    private void EndSaving()
    {
        _saving = false;
        _saveCts?.Dispose();
        _saveCts = null;
        SetSaveButtons(idle: true);
    }

    private void SetSaveButtons(bool idle)
    {
        RangeSaveButton.IsEnabled = idle;
        RangeAutoSaveButton.IsEnabled = idle;
        RangeBatchButton.IsEnabled = idle;
        SaveCancelButton.Visibility = idle ? Visibility.Collapsed : Visibility.Visible;
    }

    private bool CanStartSave()
    {
        if (_saving || _session is null || !_player.IsOpen) return false;
        if (FfmpegRunner.Exists) return true;
        ShowMessage(Loc.Format("ffmpeg.missing", FfmpegRunner.ExePath));
        return false;
    }

    // ---- 手動保存（名前を付けて） ----

    private async void SaveSelectedRange()
    {
        if (!CanStartSave()) return;
        try
        {
            await SaveSelectedRangeAsync();
        }
        catch (Exception ex)
        {
            CrashLog.Write("MeiSceneClipper.log", $"区間の保存で例外\n{ex}");
            ShowMessage(Loc.Format("main.range.failed", ex.Message));
        }
        finally
        {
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

        var source = _session!.Files[0].Path;
        var ext = CutPlan.OutputExtension(source);
        var suggested = SaveNaming.Render(_settings.NameTemplate, Path.GetFileName(source), range.Name,
            range.Start.TimeMs, range.End.TimeMs, 1);
        var dialog = new SaveFileDialog
        {
            Title = Loc.Get("main.range.dialogTitle"),
            FileName = suggested + ext,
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

        BeginSaving();
        ShowOk(Loc.Format("main.range.saving", Path.GetFileName(output)));
        var error = await SaveRangeToAsync(range, source, _player.LengthMs, output, _saveCts!.Token);
        if (error is not null)
        {
            ShowMessage(Loc.Format("main.range.failed", error));
            return;
        }
        ShowOk(Loc.Format("main.range.saved", output));
        ShowSavedMenu(output);
    }

    // ---- 自動保存・一括保存（保存先フォルダと名前の規則に従う） ----

    private async void SaveToFolder(IReadOnlyList<RangeMark> ranges)
    {
        if (!CanStartSave()) return;
        try
        {
            await SaveToFolderAsync(ranges);
        }
        catch (Exception ex)
        {
            CrashLog.Write("MeiSceneClipper.log", $"自動保存で例外\n{ex}");
            ShowMessage(Loc.Format("main.range.failed", ex.Message));
        }
        finally
        {
            EndSaving();
        }
    }

    private async Task SaveToFolderAsync(IReadOnlyList<RangeMark> ranges)
    {
        var folder = ResolveAutoSaveDir();
        if (folder is null) return;
        var source = _session!.Files[0].Path;
        var lengthMs = _player.LengthMs;
        var ext = CutPlan.OutputExtension(source);

        BeginSaving();
        var cancel = _saveCts!.Token;
        var saved = new List<string>();
        var failures = new List<string>();
        for (var i = 0; i < ranges.Count && !cancel.IsCancellationRequested; i++)
        {
            var range = ranges[i];
            var baseName = SaveNaming.Render(_settings.NameTemplate, Path.GetFileName(source), range.Name,
                range.Start.TimeMs, range.End.TimeMs, i + 1);
            var output = SaveNaming.UniquePath(folder, baseName, ext, p => File.Exists(p));
            ShowOk(Loc.Format("main.save.progress", i + 1, ranges.Count, Path.GetFileName(output)));
            var error = await SaveRangeToAsync(range, source, lengthMs, output, cancel);
            if (error is null) saved.Add(output);
            else if (!cancel.IsCancellationRequested) failures.Add(error);
        }

        if (failures.Count > 0) ShowMessage(Loc.Format("main.save.partial", saved.Count, failures.Count, failures[0]));
        else if (cancel.IsCancellationRequested) ShowOk(Loc.Format("main.save.cancelled", saved.Count));
        else if (saved.Count == 1) ShowOk(Loc.Format("main.range.saved", saved[0]));
        else ShowOk(Loc.Format("main.save.done", saved.Count, folder));
        if (saved.Count > 0) ShowSavedMenu(saved[^1]);
    }

    /// <summary>自動保存・一括保存の保存先。未設定（または消えている）ときは、フォルダを選んでもらい、設定に残す。</summary>
    private string? ResolveAutoSaveDir()
    {
        if (Directory.Exists(_settings.AutoSaveDir)) return _settings.AutoSaveDir;
        var dialog = new OpenFolderDialog { Title = Loc.Get("main.save.pickFolder") };
        var start = Directory.Exists(_settings.LastSaveDir) ? _settings.LastSaveDir : Path.GetDirectoryName(_session!.Files[0].Path);
        if (!string.IsNullOrEmpty(start)) dialog.InitialDirectory = start;
        if (dialog.ShowDialog(this) != true || string.IsNullOrEmpty(dialog.FolderName)) return null;
        _settings.AutoSaveDir = dialog.FolderName;
        ApplySettings();
        return dialog.FolderName;
    }

    // ---- 保存結果 ----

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

    private static void TryDelete(string path)
    {
        try { File.Delete(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}

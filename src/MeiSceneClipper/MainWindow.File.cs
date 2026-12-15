using System.Windows;
using Microsoft.Win32;
using MeiSceneClipper.Core;
using MeiSceneClipper.UI;

namespace MeiSceneClipper;

// ファイルを開く、作業の記録（保存・復元）、起動時の再開。
public partial class MainWindow
{
    private void OpenButton_Click(object sender, RoutedEventArgs e) => ShowOpenDialog();

    private void ShowOpenDialog()
    {
        var dialog = new OpenFileDialog
        {
            Title = Loc.Get("main.dialog.title"),
            Filter = Loc.Get("main.dialog.filter"),
            CheckFileExists = true,
        };
        if (dialog.ShowDialog(this) == true) OpenFile(dialog.FileName);
    }

    /// <summary>起動時: 前回のファイルを開き、前回の位置へ戻る（設定で無効にできる）。再生は始めない。</summary>
    private void TryResume()
    {
        if (!_settings.ResumeOnStartup || _settings.LastFile.Length == 0) return;
        if (!File.Exists(_settings.LastFile))
        {
            ShowMessage(Loc.Format("main.err.lastMissing", _settings.LastFile));
            return;
        }
        OpenFile(_settings.LastFile);
    }

    // ファイルのドラッグ＆ドロップ。ショートカット（.lnk）は、指す先の元ファイルを開く
    private void Window_DragEnter(object sender, DragEventArgs e)
    {
        var accept = e.Data.GetDataPresent(DataFormats.FileDrop);
        e.Effects = accept ? DragDropEffects.Copy : DragDropEffects.None;
        DropOverlay.Visibility = accept ? Visibility.Visible : Visibility.Collapsed;
        e.Handled = true;
    }

    private void Window_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void Window_DragLeave(object sender, DragEventArgs e) => DropOverlay.Visibility = Visibility.Collapsed;

    private void Window_Drop(object sender, DragEventArgs e)
    {
        DropOverlay.Visibility = Visibility.Collapsed;
        e.Handled = true;
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] { Length: > 0 } files) return;
        var path = files[0];
        // ドロップ元（エクスプローラー）を待たせないよう、開く処理はドロップの処理が終わってから行う
        Dispatcher.InvokeAsync(() => OpenFile(path));
    }

    private void OpenFile(string path, bool recordUndo = true)
    {
        if (ShortcutResolver.IsShortcut(path))
        {
            var target = ShortcutResolver.Resolve(path);
            if (target is null || !File.Exists(target))
            {
                ShowMessage(Loc.Format("main.err.shortcut", path));
                return;
            }
            path = target;
        }

        SaveSession(); // 開いていた作業を先に記録する
        var previousPath = _session?.Files[0].Path;

        FileRef identity;
        try
        {
            identity = FileIdentity.Compute(path);
            _player.Open(path); // 失敗した場合、開いていたファイルはそのまま残る
        }
        catch (Exception ex)
        {
            // どの形式でも例外の種類はさまざま（IO、COM、未対応形式）。原因を赤字で見せ、ログにも残す
            CrashLog.Write("MeiSceneClipper.log", $"ファイルを開けない: {path}\n{ex}");
            ShowMessage(Loc.Format("main.err.open", path, ex.Message));
            return;
        }

        ClearMessage();
        _saveFailed = false;

        // 記録のキーは、サイズと先頭部分のハッシュ。移動・改名したファイルも、前の記録を引き継ぐ
        var key = SessionStore.KeyOf(identity);
        var result = _store.Load(key, () => NewSession(identity));
        _session = result.Session;
        _sessionKey = key;
        UpdateIdentity(_session.Files[0], identity);

        if (result.Status == LoadStatus.RestoredFromBackup) ShowMessage(Loc.Get("main.warn.restored"), warning: true);
        if (result.Status == LoadStatus.Failed) ShowMessage(Loc.Format("main.err.session", result.Detail ?? ""));

        _player.Seek(Math.Min(_session.Position.TimeMs, _player.LengthMs));
        Timeline.SetLength(_player.LengthMs);
        Overview.SetLength(_player.LengthMs);
        Timeline.Reveal(_settings.Follow, _player.PositionMs);
        _followPreviousMs = _player.PositionMs;
        // 別のファイルへ切り替えた操作を履歴に積む（Ctrl+Zで前のファイルへ戻れる）
        if (recordUndo && previousPath is not null && !string.Equals(previousPath, identity.Path, StringComparison.OrdinalIgnoreCase))
            _history.PushFileSwitch(previousPath);
        UpdateZoomText();
        FileNameText.Text = Path.GetFileName(identity.Path);
        RebuildMarkList(null);
        _pendingStartMs = null;
        SetProvisional(null);
        RebuildRangeList(null);
        RefreshPlayback();

        _settings.LastFile = identity.Path;
        var settingsError = _settings.Save(_settingsPath);
        if (settingsError is not null) ShowMessage(Loc.Format("main.err.save", settingsError));
        SaveSession();
    }

    private static Session NewSession(FileRef file) => new()
    {
        Files = { file },
        Position = new TimePoint { FileId = file.Id, TimeMs = 0 },
    };

    /// <summary>移動・改名があっても、パス・サイズ・更新日時・ハッシュを現在のファイルに合わせる。</summary>
    private static void UpdateIdentity(FileRef target, FileRef current)
    {
        target.Path = current.Path;
        target.Size = current.Size;
        target.Modified = current.Modified;
        target.HeadHash = current.HeadHash;
    }

    /// <summary>作業の記録を保存する。マークの変更のたびに即時、再生位置は5秒ごと、終了時にも呼ぶ。</summary>
    private void SaveSession()
    {
        if (_session is null || !_player.IsOpen) return;
        var position = _player.PositionMs;
        _session.Position = new TimePoint { FileId = _session.Files[0].Id, TimeMs = position };

        var error = _store.Save(_sessionKey, _session);
        if (error is not null)
        {
            _saveFailed = true;
            ShowMessage(Loc.Format("main.err.save", error));
            return;
        }
        _lastSavedPositionMs = position;
        if (_saveFailed)
        {
            _saveFailed = false;
            ClearMessage();
        }
    }

    private void SavePositionIfChanged()
    {
        if (_session is not null && _player.IsOpen && _player.PositionMs != _lastSavedPositionMs) SaveSession();
    }
}

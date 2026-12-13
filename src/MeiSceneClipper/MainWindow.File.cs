using System.Windows;
using Microsoft.Win32;
using MeiSceneClipper.Core;
using MeiSceneClipper.UI;

namespace MeiSceneClipper;

// ファイルを開く、作業の記録（保存・復元）、起動時の再開。
public partial class MainWindow
{
    private void OpenButton_Click(object sender, RoutedEventArgs e)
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

    private void OpenFile(string path)
    {
        SaveSession(); // 開いていた作業を先に記録する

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
        SeekBar.IsEnabled = true;
        FileNameText.Text = Path.GetFileName(identity.Path);
        RebuildMarkList(null);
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

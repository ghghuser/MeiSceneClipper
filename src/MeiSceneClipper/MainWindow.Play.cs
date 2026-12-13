using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using MeiSceneClipper.Core;
using MeiSceneClipper.UI;

namespace MeiSceneClipper;

public partial class MainWindow
{
    private bool _seekDragging;

    private void PlayButton_Click(object sender, RoutedEventArgs e) => TogglePlay();

    private void TogglePlay()
    {
        if (!_player.IsOpen) return;
        if (_player.IsPlaying)
        {
            _player.Pause();
            SaveSession(); // 止めた位置を、すぐ記録する
        }
        else
        {
            _player.Play();
        }
        RefreshPlayback();
    }

    private void SeekBy(long deltaMs)
    {
        if (!_player.IsOpen) return;
        _player.Seek(TimeFormat.Move(_player.PositionMs, deltaMs, _player.LengthMs));
        RefreshPlayback();
    }

    private void SeekTo(long ms)
    {
        if (!_player.IsOpen) return;
        _player.Seek(ms);
        RefreshPlayback();
    }

    private void SeekBar_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_seekDragging) return;
        _seekDragging = false;
        SeekTo((long)SeekBar.Value);
    }

    private void OnPlayerEnded(string? error)
    {
        RefreshPlayback();
        if (error is not null) ShowMessage(Loc.Format("main.err.play", error));
        SaveSession();
    }

    /// <summary>100msごとに、時刻・シークバー・再生ボタンの表示を更新する。</summary>
    private void RefreshPlayback()
    {
        if (!_player.IsOpen) return;
        if (!_seekDragging)
        {
            SeekBar.Maximum = Math.Max(1, _player.LengthMs);
            SeekBar.Value = _player.PositionMs;
        }
        ShowTime();
        PlayButton.Content = _player.IsPlaying ? Loc.Get("main.pause") : Loc.Get("main.play");
    }

    private void ShowTime()
    {
        var pos = _seekDragging ? (long)SeekBar.Value : _player.PositionMs;
        TimeText.Text = Loc.Format("main.time", TimeFormat.Format(pos), TimeFormat.Format(_player.LengthMs));
        // 緑=動作中
        TimeText.Foreground = (Brush)FindResource(_player.IsPlaying ? "Brush.Ok" : "Brush.Text");
    }

    /// <summary>キー操作。名前の入力欄にフォーカスがあるときは、通常の入力として扱う。</summary>
    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.FocusedElement is TextBox) return;
        var mods = Keyboard.Modifiers;
        var ctrl = mods.HasFlag(ModifierKeys.Control);
        var shift = mods.HasFlag(ModifierKeys.Shift);
        var plain = mods == ModifierKeys.None;

        switch (e.Key)
        {
            case Key.Space when plain: TogglePlay(); break;
            case Key.M when plain: AddMarkHere(); break;
            case Key.Up when plain: JumpToPreviousMark(); break;
            case Key.Down when plain: JumpToNextMark(); break;
            case Key.Left or Key.Right when !mods.HasFlag(ModifierKeys.Alt):
                // 5秒 / Ctrl 10秒 / Shift 30秒 / Ctrl+Shift 1分
                var seconds = (ctrl, shift) switch { (false, false) => 5, (true, false) => 10, (false, true) => 30, _ => 60 };
                SeekBy((e.Key == Key.Left ? -1 : 1) * seconds * 1000L);
                break;
            default: return;
        }
        e.Handled = true;
    }
}

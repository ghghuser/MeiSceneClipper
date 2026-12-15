using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using MeiSceneClipper.Core;
using MeiSceneClipper.UI;

namespace MeiSceneClipper;

// 再生・移動・時間軸（拡大縮小）・キー操作。
public partial class MainWindow
{
    // 再生/一時停止は、アイコンの字形（Segoe Fluent Icons / Segoe MDL2 Assets）で表す
    private const string PlayGlyph = "\uE768";
    private const string PauseGlyph = "\uE769";

    private long _followPreviousMs;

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
        SeekTo(TimeFormat.Move(_player.PositionMs, deltaMs, _player.LengthMs));
    }

    /// <summary>指定の位置へ移動する。移動先が時間軸の表示範囲外なら、見える位置までスクロールする。</summary>
    private void SeekTo(long ms)
    {
        if (!_player.IsOpen) return;
        _player.Seek(ms);
        Timeline.Reveal(_settings.Follow, _player.PositionMs);
        RefreshPlayback();
    }

    private void OnPlayerEnded(string? error)
    {
        RefreshPlayback();
        if (error is not null) ShowMessage(Loc.Format("main.err.play", error));
        SaveSession();
    }

    /// <summary>100msごとに、時刻・時間軸・再生ボタンの表示を更新する。</summary>
    private void RefreshPlayback()
    {
        if (!_player.IsOpen) return;
        var position = _player.PositionMs;
        if (_player.IsPlaying) Timeline.Track(_settings.Follow, _followPreviousMs, position);
        _followPreviousMs = position;
        Timeline.PositionMs = position;
        Overview.PositionMs = position;

        TimeText.Text = Loc.Format("main.time", TimeFormat.Format(position), TimeFormat.Format(_player.LengthMs));
        // 緑=動作中
        TimeText.Foreground = (Brush)FindResource(_player.IsPlaying ? "Brush.Ok" : "Brush.Text");
        PlayButton.Content = _player.IsPlaying ? PauseGlyph : PlayGlyph;
    }

    /// <summary>Ctrlなしのホイール。設定により「位置を前後に移動」か「表示を左右にスクロール」。Shiftで逆になる。</summary>
    private void OnTimelineWheel(double forwardNotches, bool shift)
    {
        var seek = (_settings.Wheel == WheelMode.SeekPosition) != shift;
        if (seek) SeekBy((long)(forwardNotches * _settings.WheelSeekSeconds * 1000));
        else Timeline.ScrollNotches(forwardNotches);
    }

    // 拡大縮小: ボタンは再生位置（見えていなければ表示の中央）を中心にする。ホイールはカーソル位置が中心
    private void ZoomIn_Click(object sender, RoutedEventArgs e) => Timeline.Zoom(1.6, ZoomAnchor());
    private void ZoomOut_Click(object sender, RoutedEventArgs e) => Timeline.Zoom(1 / 1.6, ZoomAnchor());
    private void ZoomFull_Click(object sender, RoutedEventArgs e) => Timeline.ZoomFull();

    private long ZoomAnchor()
    {
        var view = Timeline.Viewport;
        var position = _player.IsOpen ? _player.PositionMs : 0;
        return position >= view.StartMs && position <= view.EndMs ? position : view.StartMs + view.SpanMs / 2;
    }

    private void OnTimelineViewChanged()
    {
        Overview.InvalidateVisual();
        UpdateZoomText();
        UpdateScrollBar();
    }

    private void UpdateZoomText()
    {
        var view = Timeline.Viewport;
        ZoomText.Text = view.LengthMs <= 0 ? ""
            : view.IsZoomed ? Loc.Format("main.zoom.span", TimeFormat.Format(view.SpanMs))
            : Loc.Get("main.zoom.all");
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
            case Key.F2 when plain: if (RangesActive) StartRenameRange(); else StartRename(); break;
            case Key.Delete when plain: if (RangesActive) DeleteSelectedRange(); else DeleteSelectedMark(); break;
            case Key.OemOpenBrackets when plain: RangeStartHere(); break;
            case Key.OemCloseBrackets when plain: RangeEndHere(); break;
            case Key.S when mods == ModifierKeys.Control: SaveSelectedRange(); break;
            case Key.S when mods == (ModifierKeys.Control | ModifierKeys.Shift): SaveAllRanges(); break;
            case Key.Z when mods == ModifierKeys.Control: Undo(); break;
            case Key.Escape when plain && _provisionalMs is not null: SetProvisional(null); break;
            // 拡大縮小はブラウザと同じ: Ctrl + / Ctrl - / Ctrl 0
            case Key.OemPlus or Key.Add when ctrl && !mods.HasFlag(ModifierKeys.Alt): Timeline.Zoom(1.6, ZoomAnchor()); break;
            case Key.OemMinus or Key.Subtract when ctrl && !mods.HasFlag(ModifierKeys.Alt): Timeline.Zoom(1 / 1.6, ZoomAnchor()); break;
            case Key.D0 or Key.NumPad0 when ctrl && !mods.HasFlag(ModifierKeys.Alt): Timeline.ZoomFull(); break;
            case Key.O when mods == ModifierKeys.Control: ShowOpenDialog(); break;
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

public partial class MainWindow
{
    private const int WM_MOUSEHWHEEL = 0x020E;

    /// <summary>チルトホイール（横スクロール）は、時間軸の表示を左右に動かす。</summary>
    private IntPtr OnWndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg != WM_MOUSEHWHEEL) return IntPtr.Zero;
        var delta = (short)((wParam.ToInt64() >> 16) & 0xFFFF);
        Timeline.ScrollNotches(delta / 120.0); // 右へ倒すと正＝時間が進む向き
        handled = true;
        return IntPtr.Zero;
    }

    private void SetFollow(FollowMode mode)
    {
        _settings.Follow = mode;
        ApplySettings();
        UpdateFollowButtons();
        if (_player.IsOpen) Timeline.Reveal(mode, _player.PositionMs);
    }

    private void FollowLock_Click(object sender, RoutedEventArgs e) => SetFollow(FollowMode.Lock);
    private void FollowFlow_Click(object sender, RoutedEventArgs e) => SetFollow(FollowMode.Flow);
    private void FollowFree_Click(object sender, RoutedEventArgs e) => SetFollow(FollowMode.Free);

    /// <summary>選ばれているモードのボタンを強調する。</summary>
    private void UpdateFollowButtons()
    {
        FollowLockButton.Tag = _settings.Follow == FollowMode.Lock ? "on" : null;
        FollowFlowButton.Tag = _settings.Follow == FollowMode.Flow ? "on" : null;
        FollowFreeButton.Tag = _settings.Follow == FollowMode.Free ? "on" : null;
    }

    /// <summary>手で表示を動かしたら、自動では動かさない「自由」に切り替える。</summary>
    private void OnUserScrolled()
    {
        if (_settings.Follow != FollowMode.Free) SetFollow(FollowMode.Free);
    }

    private void TimeScroll_Scroll(object sender, System.Windows.Controls.Primitives.ScrollEventArgs e)
    {
        Timeline.ScrollToMs((long)e.NewValue);
    }

    /// <summary>表示範囲の変化を、横スクロールバーへ反映する（拡大していなければ隠す）。</summary>
    private void UpdateScrollBar()
    {
        var view = Timeline.Viewport;
        TimeScroll.Visibility = view.IsZoomed ? Visibility.Visible : Visibility.Hidden;
        if (!view.IsZoomed) return;
        TimeScroll.Minimum = 0;
        TimeScroll.Maximum = view.LengthMs - view.SpanMs;
        TimeScroll.ViewportSize = view.SpanMs;
        TimeScroll.LargeChange = view.SpanMs * 0.9;
        TimeScroll.SmallChange = view.SpanMs * 0.1;
        TimeScroll.Value = view.StartMs;
    }
}

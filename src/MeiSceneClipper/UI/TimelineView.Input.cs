using System.Windows.Input;

namespace MeiSceneClipper.UI;

// クリック（仮置き）・ダブルクリック（再生位置の移動。設定で入れ替え）・ドラッグで位置を選ぶ、ホイールで拡大縮小（Shift+ホイールで左右スクロール）。
public sealed partial class TimelineView
{
    /// <summary>マークの近く（この距離px以内）を押したら、そのマークの位置へ吸着する。</summary>
    private const double SnapPx = 6;

    private bool _dragging;
    private bool _doubleClick;

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (Viewport.LengthMs <= 0) return;
        _dragging = true;
        _doubleClick = e.ClickCount >= 2;
        CaptureMouse();
        _previewMs = SnapMs(e.GetPosition(this).X);
        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        _hoverX = e.GetPosition(this).X;
        if (_dragging) _previewMs = SnapMs(_hoverX);
        InvalidateVisual();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (!_dragging) return;
        var target = _previewMs;
        _dragging = false;
        _previewMs = null;
        ReleaseMouseCapture();
        InvalidateVisual();
        if (target is long ms)
        {
            // 1回目の操作と2回目（ダブルクリック）の操作は、設定で入れ替えられる
            var seek = _doubleClick != SwapClicks;
            if (seek) SeekRequested?.Invoke(ms);
            else PlaceRequested?.Invoke(ms);
        }
        e.Handled = true;
    }

    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseRightButtonUp(e);
        if (Viewport.LengthMs <= 0) return;
        ContextRequested?.Invoke(SnapMs(e.GetPosition(this).X));
        e.Handled = true;
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (!_dragging) return;
        _dragging = false; // 他の操作でキャプチャを奪われた場合は、移動せず取り消す
        _previewMs = null;
        InvalidateVisual();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (_dragging) return;
        _hoverX = -1;
        InvalidateVisual();
    }

    /// <summary>
    /// ホイール。Ctrl+ホイールは拡大縮小（ブラウザと同じ。カーソル位置が中心）。
    /// それ以外は WheelMoved で通知し、割り当て（位置の移動か、表示のスクロールか）は呼び出し側が決める。
    /// </summary>
    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        if (Viewport.LengthMs <= 0) return;
        var notches = e.Delta / 120.0; // 奥へ回す（上）が正
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            if (IsOverview) return;
            Viewport.ZoomAt(Viewport.XToMs(e.GetPosition(this).X, ActualWidth), Math.Pow(1.3, notches));
            NotifyViewChanged();
        }
        else
        {
            WheelMoved?.Invoke(-notches, Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)); // 手前へ回す（下）で時間が進む
        }
        e.Handled = true;
    }

    /// <summary>表示範囲を、表示幅の1割 × 目盛り数だけ左右へ動かす（正で右＝時間が進む方向）。</summary>
    public void ScrollNotches(double forwardNotches)
    {
        Viewport.ScrollBy((long)(forwardNotches * Viewport.SpanMs * 0.1));
        NotifyViewChanged();
        UserScrolled?.Invoke();
    }

    /// <summary>表示範囲の中央を、指定の時刻にする（再生位置は変えない）。手で動かしたのと同じ扱い。</summary>
    public void CenterOnMs(long ms)
    {
        Viewport.CenterOn(ms);
        NotifyViewChanged();
        UserScrolled?.Invoke();
    }

    /// <summary>横スクロールバー用。表示の左端を指定の時刻へ動かす。</summary>
    public void ScrollToMs(long startMs)
    {
        Viewport.ScrollBy(startMs - Viewport.StartMs);
        NotifyViewChanged();
        UserScrolled?.Invoke();
    }

    /// <summary>横位置に対応する時刻。マークの近くなら、そのマークの時刻に吸着する。</summary>
    private long SnapMs(double x)
    {
        var width = ActualWidth;
        x = Math.Clamp(x, 0, width);
        var best = Viewport.XToMs(x, width);
        var bestPx = SnapPx;
        foreach (var m in _marks)
        {
            var d = Math.Abs(Viewport.MsToX(m, width) - x);
            if (d > bestPx) continue;
            bestPx = d;
            best = m;
        }
        return best;
    }
}

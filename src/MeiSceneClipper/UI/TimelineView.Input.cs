using System.Windows.Input;

namespace MeiSceneClipper.UI;

// クリック・ドラッグで移動、ホイールで拡大縮小（Shift+ホイールで左右スクロール）。
public sealed partial class TimelineView
{
    /// <summary>マークの近く（この距離px以内）を押したら、そのマークの位置へ吸着する。</summary>
    private const double SnapPx = 6;

    private bool _dragging;

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (Viewport.LengthMs <= 0) return;
        _dragging = true;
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
        if (target is long ms) SeekRequested?.Invoke(ms);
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

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        if (IsOverview || Viewport.LengthMs <= 0) return;
        var width = ActualWidth;
        var notches = e.Delta / 120.0;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
            Viewport.ScrollBy((long)(-notches * Viewport.SpanMs * 0.1));
        else
            Viewport.ZoomAt(Viewport.XToMs(e.GetPosition(this).X, width), Math.Pow(1.3, notches)); // カーソル位置を中心に拡大縮小
        NotifyViewChanged();
        e.Handled = true;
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

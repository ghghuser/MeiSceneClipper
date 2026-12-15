using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using MeiSceneClipper.Core;

namespace MeiSceneClipper.UI;

/// <summary>
/// 時間軸の表示。目盛り、再生位置、ジャンプ用マーク、再生済みの範囲を描く。拡大縮小に対応する。
/// IsOverview が true のときは、常に全体を表示し、メイン側が今見ている範囲を枠で示す。
/// 波形はM5で、この部品の中央に描く。操作は TimelineView.Input.cs。
/// </summary>
public sealed partial class TimelineView : FrameworkElement
{
    private const double RulerHeight = 22;
    private static readonly Geometry HeadShape = CreateHeadShape();
    private static readonly Typeface Face = new("Segoe UI");

    private long _positionMs;
    private IReadOnlyList<long> _marks = Array.Empty<long>();
    private long? _selectedMarkMs;
    private IReadOnlyList<(long Start, long End)> _ranges = Array.Empty<(long, long)>();
    private int? _selectedRange;
    private long? _pendingStartMs;
    private long? _provisionalMs;
    private double _hoverX = -1;
    private long? _previewMs;

    public TimelineView()
    {
        ClipToBounds = true;
        Focusable = false;
        SnapsToDevicePixels = true;
        Cursor = Cursors.Hand;
    }

    public TimelineViewport Viewport { get; } = new();

    /// <summary>全体表示バーが、メイン側の表示範囲を示すために参照する。</summary>
    public TimelineViewport? WindowSource { get; set; }

    public bool IsOverview { get; set; }

    /// <summary>クリック・ドラッグの確定で、移動先の時刻を通知する。</summary>
    public event Action<long>? SeekRequested;

    /// <summary>仮置き（開始・終了・マークをつける前の目印）の位置を指定された。</summary>
    public event Action<long>? PlaceRequested;

    /// <summary>右クリック。その位置の時刻が渡される。</summary>
    public event Action<long>? ContextRequested;

    /// <summary>false: クリック=仮置き・ダブルクリック=再生位置の移動。true: その逆。</summary>
    public bool SwapClicks { get; set; }

    /// <summary>Ctrlなしのホイール。引数は、進む向きを正とした目盛り数と、Shiftが押されているか。</summary>
    public event Action<double, bool>? WheelMoved;

    /// <summary>利用者が手で表示をスクロールした（ホイール・チルト・スクロールバー）。</summary>
    public event Action? UserScrolled;

    /// <summary>拡大縮小・スクロールで表示範囲が変わった。</summary>
    public event Action? ViewChanged;

    public long PositionMs
    {
        get => _positionMs;
        set
        {
            if (_positionMs == value) return;
            _positionMs = value;
            InvalidateVisual();
        }
    }

    public IReadOnlyList<long> Marks
    {
        get => _marks;
        set { _marks = value; InvalidateVisual(); }
    }

    /// <summary>切り出し用の区間マーク（開始・終了の時刻）。</summary>
    public IReadOnlyList<(long Start, long End)> Ranges
    {
        get => _ranges;
        set { _ranges = value; InvalidateVisual(); }
    }

    public int? SelectedRangeIndex
    {
        get => _selectedRange;
        set
        {
            if (_selectedRange == value) return;
            _selectedRange = value;
            InvalidateVisual();
        }
    }

    /// <summary>「[」で置いた、まだ終了点が無い開始点。</summary>
    /// <summary>仮置きの位置。</summary>
    public long? ProvisionalMs
    {
        get => _provisionalMs;
        set
        {
            if (_provisionalMs == value) return;
            _provisionalMs = value;
            InvalidateVisual();
        }
    }

    public long? PendingStartMs
    {
        get => _pendingStartMs;
        set
        {
            if (_pendingStartMs == value) return;
            _pendingStartMs = value;
            InvalidateVisual();
        }
    }

    public long? SelectedMarkMs
    {
        get => _selectedMarkMs;
        set
        {
            if (_selectedMarkMs == value) return;
            _selectedMarkMs = value;
            InvalidateVisual();
        }
    }

    public void SetLength(long lengthMs)
    {
        Viewport.SetLength(lengthMs);
        InvalidateVisual();
    }

    public void Zoom(double factor, long anchorMs)
    {
        Viewport.ZoomAt(anchorMs, factor);
        NotifyViewChanged();
    }

    public void ZoomFull()
    {
        Viewport.ZoomFull();
        NotifyViewChanged();
    }

    public void Reveal(FollowMode mode, long ms)
    {
        if (Viewport.Reveal(mode, ms)) NotifyViewChanged();
    }

    public void Track(FollowMode mode, long previousMs, long currentMs)
    {
        if (Viewport.Track(mode, previousMs, currentMs)) NotifyViewChanged();
    }

    private void NotifyViewChanged()
    {
        InvalidateVisual();
        ViewChanged?.Invoke();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var w = ActualWidth;
        var h = ActualHeight;
        if (w < 4 || h < 4) return;

        dc.DrawRoundedRectangle(Res("Brush.Bg"), new Pen(Res("Brush.Border"), 1), new Rect(0.5, 0.5, w - 1, h - 1), 4, 4);
        if (Viewport.LengthMs <= 0) return;
        if (IsOverview) RenderOverview(dc, w, h);
        else RenderMain(dc, w, h);
    }

    private void RenderMain(DrawingContext dc, double w, double h)
    {
        var v = Viewport;
        var trackHeight = h - RulerHeight - 1;

        // 再生済みの範囲
        var playedX = Math.Clamp(v.MsToX(_positionMs, w), 0, w);
        if (playedX > 1) dc.DrawRectangle(Tint("Brush.Accent", 0.16), null, new Rect(1, RulerHeight, playedX - 1, trackHeight));

        // 中央線（波形はM5でここに描く）
        var mid = RulerHeight + trackHeight / 2;
        dc.DrawLine(new Pen(Res("Brush.Border"), 1), new Point(1, mid), new Point(w - 1, mid));

        // 目盛りと時刻
        var tickPen = new Pen(Res("Brush.TextSub"), 1);
        var step = v.TickStepMs(w, 90);
        for (var t = (v.StartMs + step - 1) / step * step; t <= v.EndMs; t += step)
        {
            var x = Math.Round(v.MsToX(t, w)) + 0.5;
            dc.DrawLine(tickPen, new Point(x, RulerHeight - 6), new Point(x, RulerHeight));
            dc.DrawText(Label(TimeFormat.Format(t), 11, Res("Brush.TextSub")), new Point(x + 4, 3));
        }
        dc.DrawLine(new Pen(Res("Brush.Border"), 1), new Point(1, RulerHeight), new Point(w - 1, RulerHeight));

        DrawRanges(dc, w, h, RulerHeight, overview: false);

        // マーク
        var markBrush = Res("Brush.Mark");
        var markPen = new Pen(Tint("Brush.Mark", 0.85), 1.5);
        var selectedPen = new Pen(Res("Brush.Text"), 2);
        foreach (var m in _marks)
        {
            if (m < v.StartMs || m > v.EndMs) continue;
            var x = Math.Round(v.MsToX(m, w)) + 0.5;
            var selected = _selectedMarkMs == m;
            dc.DrawLine(selected ? selectedPen : markPen, new Point(x, RulerHeight), new Point(x, h - 1));
            dc.DrawRoundedRectangle(selected ? Res("Brush.Text") : markBrush, null, new Rect(x - 4, RulerHeight + 2, 8, 8), 2, 2);
        }

        DrawProvisional(dc, w, h, overview: false);
        DrawPlayhead(dc, v.MsToX(_positionMs, w), h);

        // ドラッグ中は移動先、それ以外はカーソル位置を示す
        if (_previewMs is long preview)
        {
            var x = Math.Round(v.MsToX(preview, w)) + 0.5;
            dc.DrawLine(new Pen(Res("Brush.Accent"), 1.5) { DashStyle = DashStyles.Dash }, new Point(x, 0), new Point(x, h - 1));
            DrawTimeTag(dc, x, w, preview);
        }
        else if (_hoverX >= 0)
        {
            var hover = SnapMs(_hoverX);
            var x = Math.Round(v.MsToX(hover, w)) + 0.5;
            dc.DrawLine(new Pen(Tint("Brush.Text", 0.35), 1), new Point(x, RulerHeight), new Point(x, h - 1));
            DrawTimeTag(dc, x, w, hover);
        }
    }
}

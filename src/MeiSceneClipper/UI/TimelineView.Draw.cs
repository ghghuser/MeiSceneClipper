using System.Globalization;
using System.Windows;
using System.Windows.Media;
using MeiSceneClipper.Core;

namespace MeiSceneClipper.UI;

// 描画の補助（ブラシ・文字・再生位置・時刻の札）と、全体表示バーの描画。
public sealed partial class TimelineView
{
    private Brush Res(string key) => TryFindResource(key) as Brush ?? Brushes.Gray;

    private Brush Tint(string key, double opacity)
    {
        var brush = Res(key).CloneCurrentValue();
        brush.Opacity = opacity;
        return brush;
    }

    private FormattedText Label(string text, double size, Brush brush) =>
        new(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, size, brush,
            VisualTreeHelper.GetDpi(this).PixelsPerDip);

    private static Geometry CreateHeadShape()
    {
        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(new Point(-6, 0), true, true);
            ctx.LineTo(new Point(6, 0), true, false);
            ctx.LineTo(new Point(0, 9), true, false);
        }
        geometry.Freeze();
        return geometry;
    }

    private void RenderOverview(DrawingContext dc, double w, double h)
    {
        var v = Viewport;
        var playedX = Math.Clamp(v.MsToX(_positionMs, w), 0, w);
        dc.DrawRectangle(Tint("Brush.Accent", 0.16), null, new Rect(1, 1, Math.Max(0, playedX - 1), h - 2));

        DrawRanges(dc, w, h, 0, overview: true);

        var markPen = new Pen(Tint("Brush.Mark", 0.9), 1);
        foreach (var m in _marks)
        {
            var x = Math.Round(v.MsToX(m, w)) + 0.5;
            dc.DrawLine(markPen, new Point(x, 3), new Point(x, h - 3));
        }

        if (WindowSource is { IsZoomed: true } view)
        {
            var x1 = v.MsToX(view.StartMs, w);
            var x2 = v.MsToX(view.EndMs, w);
            dc.DrawRoundedRectangle(Tint("Brush.Accent", 0.25), new Pen(Res("Brush.Accent"), 1.5),
                new Rect(x1, 1.5, Math.Max(4, x2 - x1), h - 3), 3, 3);
        }
        DrawProvisional(dc, w, h, overview: true);
        DrawPlayhead(dc, v.MsToX(_positionMs, w), h);
    }

    private void DrawPlayhead(DrawingContext dc, double px, double h)
    {
        if (px < -6 || px > ActualWidth + 6) return;
        var x = Math.Round(px) + 0.5;
        dc.DrawLine(new Pen(Res("Brush.Text"), 2), new Point(x, 0), new Point(x, h - 1));
        dc.PushTransform(new TranslateTransform(x, 1));
        dc.DrawGeometry(Res("Brush.Text"), null, HeadShape);
        dc.Pop();
    }

    /// <summary>線の脇に、その位置の時刻を小さく出す。</summary>
    private void DrawTimeTag(DrawingContext dc, double x, double w, long ms)
    {
        var text = Label(TimeFormat.Format(ms, tenths: true), 11, Res("Brush.Text"));
        var width = text.Width + 12;
        var left = x + 8 + width > w ? x - 8 - width : x + 8;
        var box = new Rect(Math.Max(1, left), RulerHeight + 12, width, 18);
        dc.DrawRoundedRectangle(Tint("Brush.Panel", 0.95), new Pen(Res("Brush.Border"), 1), box, 3, 3);
        dc.DrawText(text, new Point(box.X + 6, box.Y + 2));
    }

    /// <summary>区間マークを、帯と両端の線で描く。選択中は濃く。開始点だけ置いた状態は破線で示す。</summary>
    private void DrawRanges(DrawingContext dc, double w, double h, double top, bool overview)
    {
        var v = Viewport;
        var edge = new Pen(Res("Brush.Range"), overview ? 1 : 2);
        for (var i = 0; i < _ranges.Count; i++)
        {
            var (start, end) = _ranges[i];
            if (end < v.StartMs || start > v.EndMs) continue;
            var x1 = Math.Clamp(v.MsToX(start, w), 0, w);
            var x2 = Math.Clamp(v.MsToX(end, w), 0, w);
            var selected = _selectedRange == i;
            dc.DrawRectangle(Tint("Brush.Range", selected ? 0.34 : 0.18), null, new Rect(x1, top + 1, Math.Max(1, x2 - x1), h - top - 2));
            if (start >= v.StartMs) dc.DrawLine(edge, new Point(Math.Round(x1) + 0.5, top), new Point(Math.Round(x1) + 0.5, h - 1));
            if (end <= v.EndMs) dc.DrawLine(edge, new Point(Math.Round(x2) + 0.5, top), new Point(Math.Round(x2) + 0.5, h - 1));
        }
        if (_pendingStartMs is long p && p >= v.StartMs && p <= v.EndMs)
        {
            var x = Math.Round(v.MsToX(p, w)) + 0.5;
            dc.DrawLine(new Pen(Res("Brush.Range"), 2) { DashStyle = DashStyles.Dash }, new Point(x, top), new Point(x, h - 1));
        }
    }

    /// <summary>仮置きの位置を、破線と時刻の札で示す。</summary>
    private void DrawProvisional(DrawingContext dc, double w, double h, bool overview)
    {
        if (_provisionalMs is not long p || p < Viewport.StartMs || p > Viewport.EndMs) return;
        var x = Math.Round(Viewport.MsToX(p, w)) + 0.5;
        dc.DrawLine(new Pen(Res("Brush.Text"), 1.5) { DashStyle = DashStyles.Dash }, new Point(x, overview ? 0 : RulerHeight), new Point(x, h - 1));
        if (!overview) DrawTimeTag(dc, x, w, p);
    }
}

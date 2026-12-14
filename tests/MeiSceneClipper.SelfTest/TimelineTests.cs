using MeiSceneClipper.Core;

namespace MeiSceneClipper.SelfTest;

/// <summary>タイムラインの表示範囲: 座標変換、拡大縮小、スクロール、追従、目盛り。</summary>
internal static class TimelineTests
{
    private const long Hours3 = 3 * 3_600_000L;

    public static void Run()
    {
        var v = new TimelineViewport();
        v.SetLength(Hours3);
        Check.That(!v.IsZoomed, "表示 初期は全体");
        Check.Equal(Hours3 / 2, v.XToMs(500, 1000), "表示 座標→時刻（全体）");
        Check.Equal(500.0, v.MsToX(Hours3 / 2, 1000), "表示 時刻→座標（全体）");
        Check.Equal(0L, v.XToMs(-50, 1000), "表示 左にはみ出しても0");
        Check.Equal(Hours3, v.XToMs(5000, 1000), "表示 右にはみ出しても長さ");

        // 拡大: アンカーの画面上の位置が動かない
        var anchor = Hours3 / 4;
        var xBefore = v.MsToX(anchor, 1000);
        v.ZoomAt(anchor, 4);
        Check.That(v.IsZoomed && v.SpanMs == Hours3 / 4, "拡大 幅が1/4");
        Check.That(Math.Abs(v.MsToX(anchor, 1000) - xBefore) < 1.0, "拡大 アンカーの位置を保つ");

        // 拡大の限界と縮小の限界
        for (var i = 0; i < 40; i++) v.ZoomAt(v.StartMs + v.SpanMs / 2, 2);
        Check.Equal(TimelineViewport.MinSpanMs, v.SpanMs, "拡大 最小幅で止まる");
        for (var i = 0; i < 40; i++) v.ZoomAt(v.StartMs + v.SpanMs / 2, 0.5);
        Check.That(!v.IsZoomed && v.StartMs == 0, "縮小 全体で止まる");

        // スクロールは端で止まる
        v.ZoomAt(Hours3 / 2, 6);
        v.ScrollBy(-Hours3);
        Check.Equal(0L, v.StartMs, "スクロール 先頭で止まる");
        v.ScrollBy(Hours3 * 2);
        Check.Equal(Hours3, v.EndMs, "スクロール 末尾で止まる");

        // 表示の確保
        v.ZoomFull();
        v.ZoomAt(0, 6);
        Check.That(!v.EnsureVisible(1_000), "確保 見えていれば動かさない");
        Check.That(v.EnsureVisible(Hours3 / 2) && v.StartMs <= Hours3 / 2 && v.EndMs >= Hours3 / 2, "確保 範囲外なら中央へ");

        // 追従
        v.ZoomFull();
        v.ZoomAt(0, 6);
        Check.That(!v.Follow(v.EndMs - 1000, v.EndMs - 500), "追従 範囲内なら動かない");
        Check.That(v.Follow(v.EndMs - 100, v.EndMs + 100), "追従 右端を越えたら次のページ");
        Check.That(!v.Follow(Hours3 - 1000, Hours3), "追従 末尾では動かない");
        v.ZoomFull();
        v.ZoomAt(0, 6);
        Check.That(!v.Follow(v.EndMs + 5_000, v.EndMs + 6_000), "追従 手でスクロールして見えない間は戻さない");

        // 目盛り: 隣の目盛りが十分離れる
        v.ZoomFull();
        var step = v.TickStepMs(1000, 90);
        Check.That(step * 1000.0 / v.SpanMs >= 90, "目盛り 間隔が十分");
        v.ZoomAt(0, 100);
        Check.That(v.TickStepMs(1000, 90) < step, "目盛り 拡大すると細かくなる");

        // 表示モード
        var m = new TimelineViewport();
        m.SetLength(Hours3);
        m.ZoomAt(0, 6);
        Check.That(m.Track(FollowMode.Lock, 0, 5_000_000) && Math.Abs(m.StartMs + m.SpanMs / 2 - 5_000_000) <= 1, "モード ロックは再生位置が中央");
        var keep = m.StartMs;
        Check.That(!m.Track(FollowMode.Free, 0, 9_000_000) && m.StartMs == keep, "モード フリーは動かさない");
        Check.That(!m.Reveal(FollowMode.Free, 100), "モード フリーは移動後も動かさない");
        Check.That(m.Reveal(FollowMode.Flow, 100) && m.StartMs <= 100, "モード 流れるは見える所まで動かす");

        // 長さが最小幅より短いファイル
        var tiny = new TimelineViewport();
        tiny.SetLength(2_000);
        tiny.ZoomAt(1_000, 8);
        Check.Equal(2_000L, tiny.SpanMs, "短いファイル 長さ未満には拡大しない");
        var empty = new TimelineViewport();
        empty.ZoomAt(0, 2);
        Check.Equal(0L, empty.XToMs(10, 100), "長さ0でも落ちない");
    }
}

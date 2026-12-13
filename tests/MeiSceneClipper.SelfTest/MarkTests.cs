using MeiSceneClipper.Core;

namespace MeiSceneClipper.SelfTest;

/// <summary>時刻表示、移動量、マークの追加・編集・前後検索。</summary>
internal static class MarkTests
{
    public static void Run()
    {
        Check.Equal("0:00:00", TimeFormat.Format(0), "時刻 0");
        Check.Equal("0:01:05", TimeFormat.Format(65_999), "時刻 65.999秒は切り捨て");
        Check.Equal("2:03:04", TimeFormat.Format(7_384_000), "時刻 2時間");
        Check.Equal("0:00:01.5", TimeFormat.Format(1_550, true), "時刻 小数1桁");
        Check.Equal("0:00:00", TimeFormat.Format(-5), "時刻 負は0");

        Check.Equal(95_000L, TimeFormat.Move(90_000, 5_000, 600_000), "移動 +5秒");
        Check.Equal(0L, TimeFormat.Move(3_000, -60_000, 600_000), "移動 先頭で止まる");
        Check.Equal(600_000L, TimeFormat.Move(590_000, 60_000, 600_000), "移動 末尾で止まる");
        Check.Equal(0L, TimeFormat.Move(10, 10, -1), "移動 長さ不明でも落ちない");

        var s = NewSession();
        var a = MarkEditor.Add(s, 1, 50_000);
        var b = MarkEditor.Add(s, 1, 10_000, "先");
        var c = MarkEditor.Add(s, 1, 90_000);
        Check.Equal("2,1,3", string.Join(",", s.Marks.Select(m => m.Id)), "マーク 時刻順に並ぶ");
        Check.Equal(3, c.Id, "マーク idは連番");

        MarkEditor.Remove(s, c.Id);
        Check.Equal(3, MarkEditor.Add(s, 1, 95_000).Id, "マーク 末尾を消した後のid");
        Check.Equal(0L, MarkEditor.Add(s, 1, -5).TimeMs, "マーク 負の位置は0");

        Check.That(MarkEditor.Rename(s, a.Id, "名"), "名前変更");
        Check.That(!MarkEditor.Rename(s, a.Id, "名"), "名前変更 同じ名前は変更なし");
        Check.That(MarkEditor.Move(s, a.Id, 100, 600_000) && a.TimeMs == 50_100, "位置の微調整 +0.1秒");
        Check.That(MarkEditor.Move(s, b.Id, 60_000, 600_000) && s.Marks.IndexOf(b) > s.Marks.IndexOf(a), "位置の微調整で順序が入れ替わる");
        Check.That(MarkEditor.SetTime(s, a.Id, 12_345, 600_000) && a.TimeMs == 12_345, "現在位置に合わせる");
        Check.That(!MarkEditor.SetTime(s, a.Id, 12_345, 600_000), "現在位置に合わせる 同じ位置は変更なし");
        MarkEditor.SetTime(s, a.Id, 9_999_999, 600_000);
        Check.Equal(600_000L, a.TimeMs, "現在位置に合わせる 長さを超えない");
        Check.That(MarkEditor.Remove(s, a.Id) && s.Marks.All(m => m.Id != a.Id), "削除");

        // 元に戻す: 変更前の状態を積み、取り出すと復元できる
        var history = new MarkHistory();
        var before = s.Marks.Count;
        history.Push(s.Marks);
        MarkEditor.Remove(s, b.Id);
        var undone = history.Pop();
        Check.Equal(before, undone?.Count ?? -1, "元に戻す 削除前の件数");
        Check.That(undone is not null && !ReferenceEquals(undone[0], s.Marks.FirstOrDefault()), "元に戻す 保存した複製は元と別物");
        Check.That(history.Pop() is null, "元に戻す 空なら null");
        for (var i = 0; i < 150; i++) history.Push(s.Marks);
        var depth = 0;
        while (history.Pop() is not null) depth++;
        Check.Equal(MarkHistory.MaxDepth, depth, "元に戻す 上限を超えて積まない");

        var nav = new List<Mark>
        {
            new() { Id = 1, TimeMs = 10_000 }, new() { Id = 2, TimeMs = 20_000 }, new() { Id = 3, TimeMs = 30_000 },
        };
        Check.Equal(1, MarkEditor.Previous(nav, 20_000)?.Id ?? -1, "前のマーク 直前に飛んだ状態から1つ前");
        Check.Equal(2, MarkEditor.Previous(nav, 21_000)?.Id ?? -1, "前のマーク 1秒以上過ぎていれば直前のマーク");
        Check.That(MarkEditor.Previous(nav, 10_500) is null, "前のマーク 先頭より前は無し");
        Check.Equal(3, MarkEditor.Next(nav, 20_000)?.Id ?? -1, "次のマーク 飛んだ状態から1つ先");
        Check.Equal(3, MarkEditor.Next(nav, 20_100)?.Id ?? -1, "次のマーク 少しずれていても1つ先");
        Check.That(MarkEditor.Next(nav, 30_000) is null, "次のマーク 末尾の先は無し");
    }

    internal static Session NewSession() => new()
    {
        Files = { new FileRef { Id = 1, Path = "x", Size = 1, HeadHash = "00" } },
        Position = new TimePoint { FileId = 1, TimeMs = 0 },
    };
}

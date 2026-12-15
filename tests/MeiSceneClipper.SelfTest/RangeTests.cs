using MeiSceneClipper.Core;

namespace MeiSceneClipper.SelfTest;

internal static class RangeTests
{
    private const long Len = 600_000;

    public static void Run()
    {
        var s = new Session { Files = { new FileRef { Id = 1 } } };
        var r = RangeEditor.Add(s, 1, 90_000, 30_000, Len, "a")!;
        Check.That(r.Start.TimeMs == 30_000 && r.End.TimeMs == 90_000, "区間 逆順でも開始<終了にそろえる");
        Check.That(RangeEditor.Add(s, 1, 5_000, 5_050, Len) is null, "区間 最小の長さ未満は追加しない");
        var r2 = RangeEditor.Add(s, 1, 500_000, 900_000, Len)!;
        Check.Equal(Len, r2.End.TimeMs, "区間 終了はファイルの長さに収める");
        var r0 = RangeEditor.Add(s, 1, 0, 10_000, Len)!;
        Check.Equal(r0.Id, s.Ranges[0].Id, "区間 開始の早い順に並ぶ");
        Check.That(r2.Id != r.Id && r0.Id != r2.Id, "区間 idは重複しない");

        Check.That(RangeEditor.SetStart(s, r.Id, 95_000) && r.Start.TimeMs == 90_000 - RangeEditor.MinLengthMs, "区間 開始は終了の手前まで");
        Check.That(RangeEditor.SetStart(s, r.Id, -5) && r.Start.TimeMs == 0, "区間 開始は0未満にならない");
        Check.That(!RangeEditor.SetStart(s, r.Id, 0), "区間 同じ位置は変化なし");
        Check.That(RangeEditor.SetEnd(s, r.Id, 10, Len) && r.End.TimeMs == r.Start.TimeMs + RangeEditor.MinLengthMs, "区間 終了は開始の後まで");
        Check.That(RangeEditor.NudgeEnd(s, r.Id, 5_000, Len), "区間 終了を動かせる");
        Check.That(RangeEditor.Rename(s, r.Id, "サビ") && !RangeEditor.Rename(s, r.Id, "サビ"), "区間 名前変更");
        Check.That(RangeEditor.Remove(s, r.Id) && !RangeEditor.Remove(s, r.Id), "区間 削除");

        // 元に戻す用の履歴
        var h = new EditHistory();
        h.PushRanges("k", s.Ranges);
        var before = s.Ranges.Count;
        s.Ranges[0].Start.TimeMs = 1;
        var e = h.Pop()!;
        Check.That(!e.IsFileSwitch && e.RangesBefore!.Count == before && e.RangesBefore[0].Start.TimeMs != 1, "履歴 区間の複製を積む");

        // FFmpegの引数
        var args = CutPlan.BuildCutArgs(@"D:\音 声\a b.mp3", @"E:\out\x.mp3", 61_500, 125_250);
        Check.Equal("61.500", args[args.IndexOf("-ss") + 1], "カット 開始秒");
        Check.Equal("63.750", args[args.IndexOf("-t") + 1], "カット 長さ秒");
        Check.That(args[args.IndexOf("-i") + 1] == @"D:\音 声\a b.mp3" && args[^1] == @"E:\out\x.mp3", "カット パスは分割せず1つの引数");
        Check.That(args.Contains("copy") && !args.Contains("libmp3lame"), "カット 再エンコードしない");
        Check.Equal(".m4a", CutPlan.OutputExtension("x.MP4"), "拡張子 mp4は.m4a");
        Check.Equal(".flac", CutPlan.OutputExtension("x.flac"), "拡張子 音声は元のまま");
        Check.Equal("a_サビ_00h01m05s-00h02m30s", CutPlan.SuggestName("a.mp3", "サビ", 65_900, 150_000), "名前 タイトル・区間名・時刻");
        Check.Equal("a_01h00m00s-01h00m01s", CutPlan.SuggestName("a.mp3", "", 3_600_000, 3_601_999), "名前 区間名が無ければタイトルと時刻だけ");
        Check.Equal("a_ab_00h00m00s-00h00m01s", CutPlan.SuggestName("a.mp3", "a/b:?", 0, 1_000), "名前 使えない文字を除く");
        Check.Equal(Path.Combine("/tmp/o", "x.part.mp3"), CutPlan.TempPathFor(Path.Combine("/tmp/o", "x.mp3")), "一時ファイル名");
    }
}

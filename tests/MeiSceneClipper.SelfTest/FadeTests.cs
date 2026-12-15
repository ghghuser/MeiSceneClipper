using MeiSceneClipper.Core;

namespace MeiSceneClipper.SelfTest;

/// <summary>M3: フェードの範囲計算、コーデック情報の読み取り、FFmpeg引数、保存名の規則。</summary>
internal static class FadeTests
{
    public static void Run()
    {
        Spans();
        Probe();
        Args();
        Naming();
        Settings();
    }

    private static void Spans()
    {
        var inside = FadePlan.Compute(10_000, 25_000, 100_000, "inside", 2, 3);
        Check.Equal(new FadeSpan(10_000, 25_000, 2_000, 3_000), inside, "範囲内: 範囲は変わらずフェード長が付く");

        var tooLong = FadePlan.Compute(0, 4_000, 100_000, "inside", 3, 3);
        Check.Equal(2_000L, tooLong.FadeInMs, "範囲内: 合計が範囲を超えたら比率を保って縮める(イン)");
        Check.Equal(2_000L, tooLong.FadeOutMs, "範囲内: 合計が範囲を超えたら比率を保って縮める(アウト)");

        var outside = FadePlan.Compute(10_000, 25_000, 100_000, "outside", 2, 3);
        Check.Equal(new FadeSpan(8_000, 28_000, 2_000, 3_000), outside, "範囲外: 余白の分だけ長くなる");

        var edge = FadePlan.Compute(1_000, 98_000, 100_000, "outside", 2, 5);
        Check.Equal(new FadeSpan(0, 100_000, 1_000, 2_000), edge, "範囲外: ファイルの端を超える余白は、ある分だけで止める");

        var none = FadePlan.Compute(0, 5_000, 100_000, "outside", 2, 0);
        Check.That(!none.HasFade, "範囲外: 先頭で余白が無く、アウトも0ならフェード無し");

        Check.That(!FadePlan.Compute(1_000, 2_000, 10_000, "inside", 0, 0).HasFade, "0秒ならフェード無し（無劣化カット）");
        var weird = FadePlan.Compute(5_000, 1_000, 10_000, "unknown", double.NaN, -3);
        Check.Equal(new FadeSpan(1_000, 5_000, 0, 0), weird, "開始と終了の逆転・不正な値でも壊れない");
        Check.Equal(0L, FadePlan.Compute(3_000, 3_000, 10_000, "inside", 1, 1).LengthMs, "長さ0の区間でも壊れない");
        Check.Equal(FadePlan.MaxFadeSec, FadePlan.ClampSec(99999), "秒数の上限");
        Check.That(FadePlan.TryParseSec(" １．５ ", out var full) && Math.Abs(full - 1.5) < 1e-9, "秒数の入力: 全角も読める");
        Check.That(FadePlan.TryParseSec("2,5", out var comma) && Math.Abs(comma - 2.5) < 1e-9, "秒数の入力: カンマの小数点");
        Check.That(FadePlan.TryParseSec("", out var empty) && empty == 0, "秒数の入力: 空欄は0");
        Check.That(!FadePlan.TryParseSec("abc", out _) && !FadePlan.TryParseSec("-1", out _), "秒数の入力: 数字以外・負の値は不可");
    }

    private static void Probe()
    {
        var mp3 = AudioProbe.Parse("  Stream #0:0: Audio: mp3, 44100 Hz, stereo, fltp, 128 kb/s");
        Check.Equal(new AudioInfo("mp3", 44100, "fltp", 0, 128), mp3, "probe: MP3");

        var aac = AudioProbe.Parse("  Stream #0:0[0x1](und): Audio: aac (LC) (mp4a / 0x6134706D), 44100 Hz, stereo, fltp, 96 kb/s (default)");
        Check.Equal(new AudioInfo("aac", 44100, "fltp", 0, 96), aac, "probe: AAC（括弧内のカンマ・数字に惑わされない）");

        var flac24 = AudioProbe.Parse("  Stream #0:0: Audio: flac, 44100 Hz, stereo, s32 (24 bit)");
        Check.Equal(new AudioInfo("flac", 44100, "s32", 24, 0), flac24, "probe: FLAC 24bit");

        var wav = AudioProbe.Parse("  Stream #0:0: Audio: pcm_s16le ([1][0][0][0] / 0x0001), 44100 Hz, 2 channels, s16, 1411 kb/s");
        Check.Equal(new AudioInfo("pcm_s16le", 44100, "s16", 0, 1411), wav, "probe: WAV");

        var opus = AudioProbe.Parse("  Stream #0:0: Audio: opus, 48000 Hz, stereo, fltp");
        Check.Equal(0, opus?.BitrateKbps ?? -1, "probe: Opus（ビットレート表示なし）");

        Check.That(AudioProbe.Parse("Input #0, mp4\n  Stream #0:0: Video: h264, 1920x1080") is null, "probe: 音声なしは null");
    }

    private static void Args()
    {
        string Joined(string codec, int kbps, int bits = 0, string fmt = "") =>
            string.Join(" ", FadeSave.EncoderArgs(new AudioInfo(codec, 44100, fmt, bits, kbps)) ?? new List<string> { "null" });

        Check.Equal("-c:a libmp3lame -b:a 128k", Joined("mp3", 128), "エンコーダ: MP3は元のビットレート");
        Check.Equal("-c:a libmp3lame -b:a 192k", Joined("mp3", 0), "エンコーダ: ビットレート不明のMP3は192k");
        Check.Equal("-c:a aac -b:a 96k", Joined("aac", 96), "エンコーダ: AAC");
        Check.Equal("-c:a flac -sample_fmt s32", Joined("flac", 0, 24, "s32"), "エンコーダ: FLAC 24bitを保つ");
        Check.Equal("-c:a flac -sample_fmt s16", Joined("flac", 0, 0, "s16"), "エンコーダ: FLAC 16bit");
        Check.Equal("-c:a alac -sample_fmt s16p", Joined("alac", 1088, 0, "s16p"), "エンコーダ: ALAC");
        Check.Equal("-c:a pcm_s24le", Joined("pcm_s24le", 2116, 24, "s32"), "エンコーダ: PCMは同じ形式");
        Check.Equal("null", Joined("mp2", 0), "エンコーダ: 未対応のコーデックは null");

        var span = new FadeSpan(10_000, 25_000, 2_000, 3_000);
        Check.Equal("afade=t=in:st=0:d=2.000,afade=t=out:st=12.000:d=3.000", FadeSave.Filter(span), "フィルタ: 範囲の先頭が0秒");
        Check.Equal("afade=t=out:st=1.500:d=0.500", FadeSave.Filter(new FadeSpan(0, 2_000, 0, 500)), "フィルタ: アウトのみ");

        var args = FadeSave.BuildArgs("in file.mp3", "out.part", span, new List<string> { "-c:a", "aac" });
        Check.Equal("-ss|10.000|-i|in file.mp3|-t|15.000", string.Join("|", args.Skip(3).Take(6)), "引数: 空白を含むパスも1要素のまま");
        Check.Equal("out.part", args[^1], "引数: 出力は最後");
        Check.That(args.Contains("-map_metadata"), "引数: タグを引き継ぐ");
    }

    private static void Naming()
    {
        var t = SaveNaming.DefaultTemplate;
        Check.Equal("a_サビ_00h01m05s-00h02m30s", SaveNaming.Render(t, "a.mp3", "サビ", 65_000, 150_000, 1), "名前: 既定の規則");
        Check.Equal(CutPlan.SuggestName("a.mp3", "", 65_000, 150_000), SaveNaming.Render(t, "a.mp3", "", 65_000, 150_000, 1), "名前: 区間名が空でも既存の提案名と一致");
        Check.Equal("a_サビ_01", SaveNaming.Render("{title}_{name}_{n}", "a.mp3", "サビ", 0, 1000, 1), "名前: 連番は2桁");
        Check.Equal("audio", SaveNaming.Render("{name}", "a.mp3", "", 0, 1000, 1), "名前: すべて空なら audio");
        Check.That(!SaveNaming.Render("{title}/{name}", "a.mp3", "x:y", 0, 1, 1).Contains('/'), "名前: 使えない文字を除く");
        Check.That(SaveNaming.Render(t, new string('x', 400) + ".mp3", "", 0, 1, 1).Length <= SaveNaming.MaxBaseLength, "名前: 長すぎる名前を切る");

        var taken = new HashSet<string> { Path.Combine("d", "a.mp3"), Path.Combine("d", "a_2.mp3") };
        Check.Equal(Path.Combine("d", "a_3.mp3"), SaveNaming.UniquePath("d", "a", ".mp3", taken.Contains), "名前: 同名があれば連番で避ける");
        Check.Equal(Path.Combine("d", "b.mp3"), SaveNaming.UniquePath("d", "b", ".mp3", taken.Contains), "名前: 空いていればそのまま");
    }

    private static void Settings()
    {
        var s = new AppSettings { AutoSaveDir = @"D:\clips", NameTemplate = "{title}_{n}", DefaultFadeMode = "outside", DefaultFadeInSec = 1.5, DefaultFadeOutSec = 2 };
        var back = AppSettings.FromIni(IniFile.Parse(s.ToIniText()));
        Check.Equal(@"D:\clips", back.AutoSaveDir, "設定: 自動保存フォルダの往復");
        Check.Equal("{title}_{n}", back.NameTemplate, "設定: 名前の規則の往復");
        Check.Equal("outside", back.DefaultFadeMode, "設定: フェード方式の往復");
        Check.Equal(1.5, back.DefaultFadeInSec, "設定: フェード秒数の往復");
        Check.That(!new AppSettings().ToIniText().Contains("fade"), "設定: 初期値は書かない");

        var session = new Session();
        session.Files.Add(new FileRef { Id = 1, Path = "a.mp3" });
        var r = RangeEditor.Add(session, 1, 1000, 9000, 20_000, "", new FadeDefaults("outside", 1, 2));
        Check.Equal("outside", r?.FadeMode ?? "", "区間: 追加時に既定のフェードが付く");
        Check.That(r is not null && RangeEditor.SetFade(session, r.Id, "inside", 0.5, 0.25), "区間: フェードの変更");
        Check.That(r is not null && !RangeEditor.SetFade(session, r.Id, "inside", 0.5, 0.25), "区間: 同じ値なら変化なし");
    }
}

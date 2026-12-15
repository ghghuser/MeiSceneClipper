using MeiSceneClipper.Core;

namespace MeiSceneClipper.SelfTest;

/// <summary>作業の記録: 保存・復元、破損時のバックアップ復元、検証、ファイル識別、設定。</summary>
internal static class SessionTests
{
    public static void Run()
    {
        var dir = Path.Combine(Path.GetTempPath(), "msc-selftest-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(dir);
            RunStore(Path.Combine(dir, "sessions"));
            RunIdentity(Path.Combine(dir, "files"));
            RunSettings(Path.Combine(dir, "settings"));
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    private static void RunStore(string dir)
    {
        var store = new SessionStore(dir);
        Check.Equal(LoadStatus.New, store.Load("k", MarkTests.NewSession).Status, "記録 無ければ新規");

        var s = MarkTests.NewSession();
        MarkEditor.Add(s, 1, 125_000, "名前");
        s.Position.TimeMs = 3_600_000;
        Check.That(store.Save("k", s) is null, "記録 保存できる");

        var r = store.Load("k", MarkTests.NewSession);
        Check.Equal(LoadStatus.Loaded, r.Status, "記録 読み込める");
        Check.Equal(3_600_000L, r.Session.Position.TimeMs, "記録 再生位置の復元");
        Check.Equal("名前", r.Session.Marks[0].Name, "記録 マーク名の復元");
        Check.That(File.ReadAllText(store.PathOf("k")).Contains("\"timeMs\": 125000"), "記録 時刻はミリ秒の整数（camelCase）");
        Check.That(!File.Exists(store.PathOf("k") + ".tmp"), "記録 一時ファイルが残らない");

        // 2回目の保存で、1回目の内容がバックアップに残る
        MarkEditor.Add(s, 1, 200_000);
        store.Save("k", s);
        Check.That(File.Exists(store.PathOf("k") + ".bak"), "記録 1世代前のバックアップができる");

        // 本体を壊すと、バックアップから復元される
        File.WriteAllText(store.PathOf("k"), "{ 壊れた");
        var restored = store.Load("k", MarkTests.NewSession);
        Check.Equal(LoadStatus.RestoredFromBackup, restored.Status, "記録 破損時はバックアップから復元");
        Check.Equal(1, restored.Session.Marks.Count, "記録 バックアップの内容（1世代前）");
        Check.That(Directory.GetFiles(dir, "*.corrupt-*").Length == 1, "記録 壊れた本体は別名で残る");
        Check.Equal(LoadStatus.Loaded, store.Load("k", MarkTests.NewSession).Status, "記録 復元後は本体が正常");

        // 本体もバックアップも壊れていると、空の状態で始まる
        File.WriteAllText(store.PathOf("k"), "null");
        File.WriteAllText(store.PathOf("k") + ".bak", "{}");
        var failed = store.Load("k", MarkTests.NewSession);
        Check.Equal(LoadStatus.Failed, failed.Status, "記録 両方壊れていれば失敗扱い");
        Check.Equal(0, failed.Session.Marks.Count, "記録 失敗時は空の状態");

        // 不正な内容は保存しない（正常な記録を潰さない）
        var bad = MarkTests.NewSession();
        bad.Marks.Add(new Mark { Id = 1, FileId = 99, TimeMs = 1 });
        Check.That(store.Save("k2", bad) is not null && !File.Exists(store.PathOf("k2")), "記録 不正な内容は保存しない");

        Check.That(SessionValidator.Check(MarkTests.NewSession()) is null, "検証 正常");
        var dup = MarkTests.NewSession();
        dup.Marks.Add(new Mark { Id = 1, FileId = 1 });
        dup.Marks.Add(new Mark { Id = 1, FileId = 1 });
        Check.That(SessionValidator.Check(dup) is not null, "検証 mark idの重複");
        var neg = MarkTests.NewSession();
        neg.Position.TimeMs = -1;
        Check.That(SessionValidator.Check(neg) is not null, "検証 負の再生位置");
    }

    private static void RunIdentity(string dir)
    {
        Directory.CreateDirectory(dir);
        var a = Path.Combine(dir, "a.bin");
        var b = Path.Combine(dir, "改名 後.bin"); // 日本語・空白
        var data = new byte[200_000];
        new Random(1).NextBytes(data);
        File.WriteAllBytes(a, data);
        File.Copy(a, b);

        var ia = FileIdentity.Compute(a);
        var ib = FileIdentity.Compute(b);
        Check.Equal(200_000L, ia.Size, "識別 サイズ");
        Check.Equal(64, ia.HeadHash.Length, "識別 ハッシュ長");
        Check.Equal(SessionStore.KeyOf(ia), SessionStore.KeyOf(ib), "識別 改名・移動しても同じキー");

        data[0] ^= 0xFF;
        File.WriteAllBytes(b, data);
        Check.That(SessionStore.KeyOf(ia) != SessionStore.KeyOf(FileIdentity.Compute(b)), "識別 先頭が違えば別のキー");

        // 先頭64KiBより後ろだけが違っても、サイズが同じなら同じキー（先頭部分での照合という仕様どおり）
        data[0] ^= 0xFF;
        data[150_000] ^= 0xFF;
        File.WriteAllBytes(b, data);
        Check.Equal(SessionStore.KeyOf(ia), SessionStore.KeyOf(FileIdentity.Compute(b)), "識別 先頭部分のみで照合");
    }

    private static void RunSettings(string dir)
    {
        var path = Path.Combine(dir, "settings.ini");
        var def = new AppSettings();
        Check.Equal("; 設定。初期値のままの項目は書かない。\n", def.ToIniText(), "設定 初期値は項目を書かない");
        Check.That(AppSettings.Load(path).ResumeOnStartup, "設定 ファイルが無ければ初期値");

        var s = new AppSettings { ResumeOnStartup = false, LastFile = @"D:\new\音声 1.mp3" };
        Check.That(s.Save(path) is null, "設定 保存できる");
        var back = AppSettings.Load(path);
        Check.That(!back.ResumeOnStartup, "設定 再開の無効を復元");
        Check.Equal(@"D:\new\音声 1.mp3", back.LastFile, "設定 パスの \\n が改行にならない");

        var more = new AppSettings { Wheel = WheelMode.SeekPosition, Follow = FollowMode.Lock, WheelSeekSeconds = 10, ShowTrayIcon = false, MinimizeToTray = true, SwapClicks = true };
        more.Save(path);
        var again = AppSettings.Load(path);
        Check.That(again.Wheel == WheelMode.SeekPosition && again.Follow == FollowMode.Lock && again.WheelSeekSeconds == 10, "設定 ホイールの動作と移動量を復元");
        Check.That(!again.ShowTrayIcon && again.MinimizeToTray && again.SwapClicks, "設定 トレイの設定を復元");
        Check.That(again.ResumeOnStartup, "設定 書かなかった項目は初期値");
        File.WriteAllText(path, "wheelSeekSeconds=999\nwheel=でたらめ\nfollow=でたらめ\nshowTrayIcon=はい\n");
        var bad = AppSettings.Load(path);
        Check.That(bad.WheelSeekSeconds == AppSettings.MaxWheelSeconds && bad.Wheel == WheelMode.ScrollView && bad.Follow == FollowMode.Flow && bad.ShowTrayIcon && !bad.SwapClicks,
            "設定 不正な値は範囲に収める、または初期値にする");
    }
}

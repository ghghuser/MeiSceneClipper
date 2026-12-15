using System.Text;

namespace MeiSceneClipper.Core;

/// <summary>時間軸のマウスホイール（Shiftを押すと、もう一方の動作になる）。Ctrl+ホイールは常に拡大縮小。</summary>
public enum WheelMode
{
    /// <summary>再生位置を前後に移動する。</summary>
    SeekPosition,

    /// <summary>表示範囲を左右にスクロールする。</summary>
    ScrollView,
}

/// <summary>全体の設定（data/settings.ini）。初期値のままの項目は書かない。</summary>
public sealed class AppSettings
{
    public const int MinWheelSeconds = 1;
    public const int MaxWheelSeconds = 60;

    /// <summary>起動時に前回のファイルを開き、前回の位置へ戻る。</summary>
    public bool ResumeOnStartup { get; set; } = true;

    /// <summary>前回開いたファイル。</summary>
    public string LastFile { get; set; } = "";

    public WheelMode Wheel { get; set; } = WheelMode.ScrollView;

    /// <summary>時間軸の表示の動き方（ロック・流れる・フリー）。</summary>
    public FollowMode Follow { get; set; } = FollowMode.Flow;

    /// <summary>ホイール1目盛りで移動する秒数（位置を移動する場合）。</summary>
    public int WheelSeekSeconds { get; set; } = 5;

    /// <summary>前回、区間を保存したフォルダ。</summary>
    public string LastSaveDir { get; set; } = "";

    /// <summary>時間軸のクリックの役割。false=クリックで仮置き・ダブルクリックで再生位置の移動、true=その逆。</summary>
    public bool SwapClicks { get; set; }

    /// <summary>自動保存・一括保存の保存先フォルダ。空なら、初回の保存時に選んでもらう。</summary>
    public string AutoSaveDir { get; set; } = "";

    /// <summary>保存するファイル名の規則（{title} {name} {start} {end} {n}）。</summary>
    public string NameTemplate { get; set; } = SaveNaming.DefaultTemplate;

    /// <summary>新しい区間に付けるフェードの既定値。</summary>
    public string DefaultFadeMode { get; set; } = FadeModes.Inside;

    public double DefaultFadeInSec { get; set; }

    public double DefaultFadeOutSec { get; set; }

    public FadeDefaults FadeDefaults => new(DefaultFadeMode, DefaultFadeInSec, DefaultFadeOutSec);

    public bool ShowTrayIcon { get; set; } = true;

    /// <summary>最小化したとき、タスクバーではなくトレイへ格納する（トレイ表示が有効なときだけ働く）。</summary>
    public bool MinimizeToTray { get; set; }

    public static AppSettings FromIni(IniFile ini)
    {
        var s = new AppSettings();
        var v = ini.Values;
        if (v.TryGetValue("resumeOnStartup", out var r) && bool.TryParse(r, out var resume)) s.ResumeOnStartup = resume;
        if (v.TryGetValue("lastFile", out var f)) s.LastFile = f;
        if (v.TryGetValue("wheel", out var w) && Enum.TryParse<WheelMode>(w, true, out var mode)) s.Wheel = mode;
        if (v.TryGetValue("lastSaveDir", out var sd)) s.LastSaveDir = sd;
        if (v.TryGetValue("follow", out var fo) && Enum.TryParse<FollowMode>(fo, true, out var fm)) s.Follow = fm;
        if (v.TryGetValue("wheelSeekSeconds", out var sec) && int.TryParse(sec, out var n))
            s.WheelSeekSeconds = Math.Clamp(n, MinWheelSeconds, MaxWheelSeconds);
        if (v.TryGetValue("swapClicks", out var sw) && bool.TryParse(sw, out var swap)) s.SwapClicks = swap;
        if (v.TryGetValue("showTrayIcon", out var tray) && bool.TryParse(tray, out var show)) s.ShowTrayIcon = show;
        if (v.TryGetValue("minimizeToTray", out var min) && bool.TryParse(min, out var toTray)) s.MinimizeToTray = toTray;
        if (v.TryGetValue("autoSaveDir", out var ad)) s.AutoSaveDir = ad;
        if (v.TryGetValue("nameTemplate", out var nt) && !string.IsNullOrWhiteSpace(nt)) s.NameTemplate = nt;
        if (v.TryGetValue("fadeMode", out var fm2)) s.DefaultFadeMode = FadeModes.Normalize(fm2);
        if (v.TryGetValue("fadeInSec", out var fadeInText) && TryParseSec(fadeInText, out var fadeIn)) s.DefaultFadeInSec = fadeIn;
        if (v.TryGetValue("fadeOutSec", out var fadeOutText) && TryParseSec(fadeOutText, out var fadeOut)) s.DefaultFadeOutSec = fadeOut;
        return s;
    }

    public string ToIniText()
    {
        var d = new AppSettings();
        var sb = new StringBuilder("; 設定。初期値のままの項目は書かない。\n");
        if (ResumeOnStartup != d.ResumeOnStartup) sb.Append("resumeOnStartup=").Append(ResumeOnStartup ? "true" : "false").Append('\n');
        if (LastFile.Length > 0) sb.Append("lastFile=").Append(IniFile.Escape(LastFile)).Append('\n');
        if (Wheel != d.Wheel) sb.Append("wheel=").Append(Wheel).Append('\n');
        if (LastSaveDir.Length > 0) sb.Append("lastSaveDir=").Append(IniFile.Escape(LastSaveDir)).Append('\n');
        if (Follow != d.Follow) sb.Append("follow=").Append(Follow).Append('\n');
        if (WheelSeekSeconds != d.WheelSeekSeconds) sb.Append("wheelSeekSeconds=").Append(WheelSeekSeconds).Append('\n');
        if (SwapClicks != d.SwapClicks) sb.Append("swapClicks=").Append(SwapClicks ? "true" : "false").Append('\n');
        if (ShowTrayIcon != d.ShowTrayIcon) sb.Append("showTrayIcon=").Append(ShowTrayIcon ? "true" : "false").Append('\n');
        if (MinimizeToTray != d.MinimizeToTray) sb.Append("minimizeToTray=").Append(MinimizeToTray ? "true" : "false").Append('\n');
        if (AutoSaveDir.Length > 0) sb.Append("autoSaveDir=").Append(IniFile.Escape(AutoSaveDir)).Append('\n');
        if (NameTemplate != d.NameTemplate) sb.Append("nameTemplate=").Append(IniFile.Escape(NameTemplate)).Append('\n');
        if (DefaultFadeMode != d.DefaultFadeMode) sb.Append("fadeMode=").Append(DefaultFadeMode).Append('\n');
        if (Math.Abs(DefaultFadeInSec - d.DefaultFadeInSec) > 1e-9) sb.Append("fadeInSec=").Append(FormatSec(DefaultFadeInSec)).Append('\n');
        if (Math.Abs(DefaultFadeOutSec - d.DefaultFadeOutSec) > 1e-9) sb.Append("fadeOutSec=").Append(FormatSec(DefaultFadeOutSec)).Append('\n');
        return sb.ToString();
    }

    private static bool TryParseSec(string text, out double sec)
    {
        var ok = double.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v);
        sec = ok ? FadePlan.ClampSec(v) : 0;
        return ok;
    }

    private static string FormatSec(double sec) => sec.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>ファイルが無い・読めない場合は初期値。</summary>
    public static AppSettings Load(string path)
    {
        try
        {
            return File.Exists(path) ? FromIni(IniFile.Load(path)) : new AppSettings();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new AppSettings();
        }
    }

    /// <summary>保存。失敗しても例外は投げず、原因を返す（成功は null）。</summary>
    public string? Save(string path)
    {
        try
        {
            AtomicFile.WriteAllText(path, ToIniText());
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ex.Message;
        }
    }
}

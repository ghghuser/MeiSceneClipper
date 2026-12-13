using System.Text;

namespace MeiSceneClipper.Core;

/// <summary>全体の設定（data/settings.ini）。初期値のままの項目は書かない。</summary>
public sealed class AppSettings
{
    /// <summary>起動時に前回のファイルを開き、前回の位置へ戻る。</summary>
    public bool ResumeOnStartup { get; set; } = true;

    /// <summary>前回開いたファイル。</summary>
    public string LastFile { get; set; } = "";

    public static AppSettings FromIni(IniFile ini)
    {
        var s = new AppSettings();
        if (ini.Values.TryGetValue("resumeOnStartup", out var r) && bool.TryParse(r, out var b)) s.ResumeOnStartup = b;
        if (ini.Values.TryGetValue("lastFile", out var f)) s.LastFile = f;
        return s;
    }

    public string ToIniText()
    {
        var sb = new StringBuilder("; 設定。初期値のままの項目は書かない。\n");
        if (!ResumeOnStartup) sb.Append("resumeOnStartup=false\n");
        if (LastFile.Length > 0) sb.Append("lastFile=").Append(IniFile.Escape(LastFile)).Append('\n');
        return sb.ToString();
    }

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

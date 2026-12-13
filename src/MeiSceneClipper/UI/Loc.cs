using MeiSceneClipper.Core;

namespace MeiSceneClipper.UI;

/// <summary>画面文言の取得。キーが無い場合はキー自体を返し、ログへ残す。</summary>
public static class Loc
{
    private static Dictionary<string, string> _texts = new();

    public static void Load(string iniPath)
    {
        _texts = File.Exists(iniPath) ? IniFile.Load(iniPath).Values : new();
        if (_texts.Count == 0)
            CrashLog.Write("MeiSceneClipper.log", $"文言ファイルを読めない: {iniPath}");
    }

    public static string Get(string key) => _texts.TryGetValue(key, out var v) ? v : key;

    public static string Format(string key, params object[] args) => string.Format(Get(key), args);
}

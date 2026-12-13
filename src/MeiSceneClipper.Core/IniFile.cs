namespace MeiSceneClipper.Core;

/// <summary>「キー=値」形式の単純なiniを読む。行頭が ; または # の行はコメント。</summary>
public sealed class IniFile
{
    public Dictionary<string, string> Values { get; } = new(StringComparer.Ordinal);

    /// <summary>重複していたキー（後の値で上書きせず、先の値を残す）。</summary>
    public List<string> DuplicateKeys { get; } = new();

    public static IniFile Parse(string text)
    {
        var ini = new IniFile();
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            if (line.Length == 0 || line[0] == ';' || line[0] == '#') continue;
            var eq = line.IndexOf('=');
            if (eq <= 0) continue;
            var key = line[..eq].Trim();
            var value = line[(eq + 1)..].TrimStart().Replace("\\n", "\n");
            if (!ini.Values.TryAdd(key, value)) ini.DuplicateKeys.Add(key);
        }
        return ini;
    }

    public static IniFile Load(string path) => Parse(File.ReadAllText(path));
}

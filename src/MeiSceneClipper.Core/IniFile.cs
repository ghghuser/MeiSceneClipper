using System.Text;

namespace MeiSceneClipper.Core;

/// <summary>「キー=値」形式の単純なiniを読む。行頭が ; または # の行はコメント。値の \n は改行、\\ は \ を表す。</summary>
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
            var value = Unescape(line[(eq + 1)..].TrimStart());
            if (!ini.Values.TryAdd(key, value)) ini.DuplicateKeys.Add(key);
        }
        return ini;
    }

    public static IniFile Load(string path) => Parse(File.ReadAllText(path));

    /// <summary>値を1行に収める。Windowsのパス（D:\new\a.mp3）の \n が改行にならないよう、\ も退避する。</summary>
    public static string Escape(string value) =>
        value.Replace("\\", "\\\\").Replace("\r\n", "\\n").Replace("\n", "\\n");

    public static string Unescape(string value)
    {
        if (value.IndexOf('\\') < 0) return value;
        var sb = new StringBuilder(value.Length);
        for (var i = 0; i < value.Length; i++)
        {
            if (value[i] == '\\' && i + 1 < value.Length)
            {
                if (value[i + 1] == 'n') { sb.Append('\n'); i++; continue; }
                if (value[i + 1] == '\\') { sb.Append('\\'); i++; continue; }
            }
            sb.Append(value[i]);
        }
        return sb.ToString();
    }
}

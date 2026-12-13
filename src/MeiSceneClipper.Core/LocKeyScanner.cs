using System.Text.RegularExpressions;

namespace MeiSceneClipper.Core;

/// <summary>XAML（{ui:T キー}）とコード（Loc.Get("キー")）が使う文言キーを集める。</summary>
public static partial class LocKeyScanner
{
    [GeneratedRegex(@"\{ui:T\s+([A-Za-z0-9_.]+)\s*\}")]
    private static partial Regex XamlKey();

    [GeneratedRegex(@"Loc\.(?:Get|Format)\(\s*""([A-Za-z0-9_.]+)""")]
    private static partial Regex CodeKey();

    public static IEnumerable<string> FromXaml(string text) =>
        XamlKey().Matches(text).Select(m => m.Groups[1].Value);

    public static IEnumerable<string> FromCode(string text) =>
        CodeKey().Matches(text).Select(m => m.Groups[1].Value);

    /// <summary>フォルダ以下のXAML・C#から使用キーを集める（bin/objは除く）。</summary>
    public static HashSet<string> ScanFolder(string srcRoot)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(srcRoot, "*.*", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") ||
                file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")) continue;
            if (file.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase))
                keys.UnionWith(FromXaml(File.ReadAllText(file)));
            else if (file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                keys.UnionWith(FromCode(File.ReadAllText(file)));
        }
        return keys;
    }
}

using System.Text.RegularExpressions;

namespace MeiSceneClipper.Core;

/// <summary>テーマごとのリソース辞書が、同じキーを持つことを検査する。</summary>
public static partial class ThemeKeyChecker
{
    [GeneratedRegex(@"x:Key=""([^""]+)""")]
    private static partial Regex KeyRegex();

    public static HashSet<string> KeysOf(string xaml) =>
        KeyRegex().Matches(xaml).Select(m => m.Groups[1].Value).ToHashSet(StringComparer.Ordinal);

    /// <summary>基準テーマに対し、不足または余分なキーを「テーマ名: キー」で返す。空なら一致。</summary>
    public static List<string> Diff(IReadOnlyDictionary<string, string> themeXamlByName)
    {
        var problems = new List<string>();
        if (themeXamlByName.Count < 2) return problems;
        var all = themeXamlByName.ToDictionary(p => p.Key, p => KeysOf(p.Value));
        var union = all.Values.SelectMany(k => k).ToHashSet(StringComparer.Ordinal);
        foreach (var (name, keys) in all)
            foreach (var missing in union.Where(k => !keys.Contains(k)).OrderBy(k => k, StringComparer.Ordinal))
                problems.Add($"{name}: {missing}");
        return problems;
    }
}

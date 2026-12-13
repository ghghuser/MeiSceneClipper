using MeiSceneClipper.Core;

namespace MeiSceneClipper.SelfTest;

/// <summary>テーマ辞書（Themes/*.xaml、Common.xamlを除く）が同じキーを持つこと。</summary>
internal static class ThemeTests
{
    public static void Run(string root)
    {
        var dir = Path.Combine(root, "src", "MeiSceneClipper", "Themes");
        var themes = Directory.GetFiles(dir, "*.xaml")
            .Where(f => Path.GetFileName(f) != "Common.xaml")
            .ToDictionary(f => Path.GetFileNameWithoutExtension(f), File.ReadAllText);
        Check.That(themes.ContainsKey("Dark"), "Dark テーマが存在する");
        var diff = ThemeKeyChecker.Diff(themes);
        Check.That(diff.Count == 0, "全テーマが同じキーを持つ", string.Join(" / ", diff));
    }
}

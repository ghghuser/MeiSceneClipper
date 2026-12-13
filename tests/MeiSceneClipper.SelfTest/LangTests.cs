using MeiSceneClipper.Core;

namespace MeiSceneClipper.SelfTest;

/// <summary>文言の検査: 使用キーがiniにあること、キーの重複がないこと。</summary>
internal static class LangTests
{
    public static void Run(string root)
    {
        var langDir = Path.Combine(root, "src", "MeiSceneClipper", "Lang");
        var files = Directory.GetFiles(langDir, "*.ini");
        Check.That(files.Length > 0, "Lang/*.ini が存在する");

        var used = LocKeyScanner.ScanFolder(Path.Combine(root, "src"));
        foreach (var file in files)
        {
            var name = Path.GetFileName(file);
            var ini = IniFile.Load(file);
            Check.That(ini.DuplicateKeys.Count == 0, $"{name} キー重複なし", string.Join(",", ini.DuplicateKeys));
            var missing = used.Where(k => !ini.Values.ContainsKey(k)).OrderBy(k => k).ToList();
            Check.That(missing.Count == 0, $"{name} 使用キーがすべて存在", string.Join(",", missing));
        }

        // 他言語は ja を基準にキーが一致すること
        var ja = IniFile.Load(Path.Combine(langDir, "ja.ini"));
        foreach (var file in files.Where(f => Path.GetFileName(f) != "ja.ini"))
        {
            var other = IniFile.Load(file);
            var lack = ja.Values.Keys.Where(k => !other.Values.ContainsKey(k)).ToList();
            Check.That(lack.Count == 0, $"{Path.GetFileName(file)} がjaと同じキーを持つ", string.Join(",", lack));
        }
    }
}

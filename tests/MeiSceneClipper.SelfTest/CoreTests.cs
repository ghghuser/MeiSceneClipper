using MeiSceneClipper.Core;

namespace MeiSceneClipper.SelfTest;

internal static class CoreTests
{
    public static void Run()
    {
        // 仕様書「バージョンの付け方」の表
        Check.Equal("1.0.1.25", AppVersion.FromBuild(1, 125), "version #125");
        Check.Equal("1.0.10.0", AppVersion.FromBuild(1, 1000), "version #1000");
        Check.Equal("1.0.10.1", AppVersion.FromBuild(1, 1001), "version #1001");
        Check.Equal("1.0.10.10", AppVersion.FromBuild(1, 1010), "version #1010");
        Check.Equal("2.0.0.7", AppVersion.FromBuild(2, 7), "version prefix 2");

        var ini = IniFile.Parse("; c\r\na=1\r\nb = x\\ny\r\na=2\r\n");
        Check.Equal("1", ini.Values["a"], "ini 先の値を残す");
        Check.Equal("x\ny", ini.Values["b"], "ini 改行の復元");
        Check.Equal(1, ini.DuplicateKeys.Count, "ini 重複の検出");
        var esc = IniFile.Parse("p=" + IniFile.Escape("D:\\new\\a.mp3\nB"));
        Check.Equal("D:\\new\\a.mp3\nB", esc.Values["p"], "ini エスケープの往復（パスの \\n を壊さない）");

        var xamlKeys = LocKeyScanner.FromXaml("<T Text=\"{ui:T a.b}\" Title=\"{ui:T c}\"/>").ToList();
        Check.Equal("a.b,c", string.Join(",", xamlKeys), "XAMLのキー抽出");
        var codeKeys = LocKeyScanner.FromCode("Loc.Get(\"x.y\"); Loc.Format(\"z\", 1);").ToList();
        Check.Equal("x.y,z", string.Join(",", codeKeys), "コードのキー抽出");

        var themeProblems = ThemeKeyChecker.Diff(new Dictionary<string, string>
        {
            ["A"] = "<R x:Key=\"k1\"/><R x:Key=\"k2\"/>",
            ["B"] = "<R x:Key=\"k1\"/>",
        });
        Check.Equal("B: k2", string.Join(",", themeProblems), "テーマのキー不足を検出");

        var a = InstanceKey.ForFolder(@"D:\Apps\MSC");
        Check.Equal(a, InstanceKey.ForFolder(@"d:/apps/msc/"), "InstanceKey 大文字小文字・区切りを無視");
        Check.That(a != InstanceKey.ForFolder(@"D:\Apps\Other"), "InstanceKey フォルダ違いは別");
    }
}

using MeiSceneClipper.Core;
using MeiSceneClipper.SelfTest;

// 実行: リポジトリ直下で dotnet run --project tests/MeiSceneClipper.SelfTest
var root = RepoRoot.Find();
if (root is null)
{
    Console.WriteLine("error: リポジトリ直下（PROJECT.mdのある場所）が見つかりません");
    return 1;
}

CoreTests.Run();
MarkTests.Run();
SessionTests.Run();
TimelineTests.Run();
RangeTests.Run();
FadeTests.Run();
LangTests.Run(root);
ThemeTests.Run(root);
return Check.Finish();

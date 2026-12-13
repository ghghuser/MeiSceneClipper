namespace MeiSceneClipper.SelfTest;

internal static class RepoRoot
{
    public static string? Find()
    {
        foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            var dir = new DirectoryInfo(start);
            while (dir is not null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "PROJECT.md"))) return dir.FullName;
                dir = dir.Parent;
            }
        }
        return null;
    }
}

namespace MeiSceneClipper;

/// <summary>exeと同じ場所を起点に、設定・記録・ログなどを data フォルダへ集約する。</summary>
internal static class AppPaths
{
    public static string ExeDir { get; } =
        Path.GetDirectoryName(Environment.ProcessPath) ?? AppContext.BaseDirectory;

    public static string DataDir => Path.Combine(ExeDir, "data");
    public static string LogDir => Path.Combine(DataDir, "_logs");
    public static string LangDir => Path.Combine(ExeDir, "Lang");
}

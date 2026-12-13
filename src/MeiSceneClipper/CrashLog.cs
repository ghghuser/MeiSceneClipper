namespace MeiSceneClipper;

internal static class CrashLog
{
    /// <summary>data/_logs へ追記する。ログ書き込みの失敗は握りつぶさず呼び出し側へ伝えない代わりに false を返す。</summary>
    public static bool Write(string fileName, string message)
    {
        try
        {
            Directory.CreateDirectory(AppPaths.LogDir);
            var line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}";
            File.AppendAllText(Path.Combine(AppPaths.LogDir, fileName), line);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public static bool Crash(Exception ex) => Write("MeiSceneClipper-crash.log", ex.ToString());
}

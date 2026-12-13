using System.Runtime.InteropServices;

namespace MeiSceneClipper.UI;

/// <summary>ショートカット（.lnk）が指す元のファイルを調べる。Windows専用のため、UI側に置く。</summary>
internal static class ShortcutResolver
{
    public static bool IsShortcut(string path) => path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase);

    /// <summary>リンク先のパス。調べられない場合は null。</summary>
    public static string? Resolve(string shortcutPath)
    {
        object? shell = null;
        object? link = null;
        try
        {
            var type = Type.GetTypeFromProgID("WScript.Shell");
            if (type is null) return null;
            shell = Activator.CreateInstance(type);
            dynamic wsh = shell!;
            link = wsh.CreateShortcut(shortcutPath);
            dynamic lnk = link!;
            string target = lnk.TargetPath;
            return string.IsNullOrWhiteSpace(target) ? null : target;
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
        {
            CrashLog.Write("MeiSceneClipper.log", $"ショートカットを解決できない: {shortcutPath}\n{ex.Message}");
            return null;
        }
        finally
        {
            if (link is not null) Marshal.ReleaseComObject(link);
            if (shell is not null) Marshal.ReleaseComObject(shell);
        }
    }
}

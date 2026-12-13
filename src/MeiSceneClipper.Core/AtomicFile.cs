using System.Text;

namespace MeiSceneClipper.Core;

/// <summary>一時ファイルに書いてから置き換える。途中で落ちても、元のファイルは壊れない。</summary>
public static class AtomicFile
{
    /// <param name="beforeReplace">一時ファイルを書き終えた後、置き換える直前に呼ぶ（バックアップ用）。</param>
    public static void WriteAllText(string path, string text, Action? beforeReplace = null)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        var tmp = path + ".tmp";
        using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            var bytes = new UTF8Encoding(false).GetBytes(text);
            fs.Write(bytes, 0, bytes.Length);
            fs.Flush(true); // OSのキャッシュではなくディスクまで書く
        }

        beforeReplace?.Invoke();
        File.Move(tmp, path, overwrite: true);
    }
}

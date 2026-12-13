using System.Globalization;
using System.Security.Cryptography;

namespace MeiSceneClipper.Core;

/// <summary>ファイルの識別情報（パス、サイズ、更新日時、先頭部分のハッシュ）を作る。</summary>
public static class FileIdentity
{
    public const int HeadBytes = 64 * 1024;

    public static FileRef Compute(string path, int id = 1)
    {
        var full = Path.GetFullPath(path);
        // 再生中や他のソフトが開いているファイルも読めるよう、共有を許可する
        using var fs = new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var buf = new byte[HeadBytes];
        var n = 0;
        while (n < buf.Length)
        {
            var read = fs.Read(buf, n, buf.Length - n);
            if (read == 0) break;
            n += read;
        }

        return new FileRef
        {
            Id = id,
            Path = full,
            Size = fs.Length,
            Modified = File.GetLastWriteTime(full).ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture),
            HeadHash = Convert.ToHexString(SHA256.HashData(buf.AsSpan(0, n))).ToLowerInvariant(),
        };
    }
}

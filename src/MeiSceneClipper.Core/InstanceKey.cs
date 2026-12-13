using System.Security.Cryptography;
using System.Text;

namespace MeiSceneClipper.Core;

/// <summary>多重起動の判定名。同じフォルダのexeだけを同一とみなす。</summary>
public static class InstanceKey
{
    public static string ForFolder(string folder)
    {
        var normalized = folder.Replace('/', '\\').TrimEnd('\\').ToLowerInvariant();
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(normalized));
        return "MeiSceneClipper_" + Convert.ToHexString(hash, 0, 8);
    }
}

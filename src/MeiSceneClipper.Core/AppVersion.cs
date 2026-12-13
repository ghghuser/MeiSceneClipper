namespace MeiSceneClipper.Core;

/// <summary>ビルド番号Nから「先頭.0.(N÷100の商).(N÷100の余り)」を作る。</summary>
public static class AppVersion
{
    public const int DefaultPrefix = 1;

    public static string FromBuild(int prefix, int buildNumber)
    {
        if (prefix < 0) throw new ArgumentOutOfRangeException(nameof(prefix));
        if (buildNumber < 0) throw new ArgumentOutOfRangeException(nameof(buildNumber));
        return $"{prefix}.0.{buildNumber / 100}.{buildNumber % 100}";
    }
}

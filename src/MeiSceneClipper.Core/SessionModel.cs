namespace MeiSceneClipper.Core;

// 作業の記録。最初から「複数ファイル」「区間」「除外区間」を持てる形にしておく（仕様書のデータ仕様）。
// M1で使うのは Files・Position・Marks。Ranges・Excludes はM2以降で使い、M1では空のまま保存・復元する。

public sealed class FileRef
{
    public int Id { get; set; }
    public string Path { get; set; } = "";
    public long Size { get; set; }
    public string Modified { get; set; } = "";
    public string HeadHash { get; set; } = "";
}

/// <summary>ファイル内の位置。複数ファイルでは fileId とそのファイル内の時刻で指す。</summary>
public sealed class TimePoint
{
    public int FileId { get; set; }
    public long TimeMs { get; set; }
}

/// <summary>ジャンプ用マーク。</summary>
public sealed class Mark
{
    public int Id { get; set; }
    public int FileId { get; set; }
    public long TimeMs { get; set; }
    public string Name { get; set; } = "";
}

/// <summary>切り出し用の区間マーク（M2以降）。</summary>
public sealed class RangeMark
{
    public int Id { get; set; }
    public TimePoint Start { get; set; } = new();
    public TimePoint End { get; set; } = new();
    public string Name { get; set; } = "";
    public string FadeMode { get; set; } = "inside";
    public double FadeInSec { get; set; }
    public double FadeOutSec { get; set; }
    public bool JoinCrossfade { get; set; }
}

/// <summary>除外区間（M4以降）。</summary>
public sealed class ExcludeMark
{
    public int Id { get; set; }
    public TimePoint Start { get; set; } = new();
    public TimePoint End { get; set; } = new();
}

public sealed class Session
{
    public int Version { get; set; } = 1;
    public List<FileRef> Files { get; set; } = new();
    public TimePoint Position { get; set; } = new();
    public List<Mark> Marks { get; set; } = new();
    public List<RangeMark> Ranges { get; set; } = new();
    public List<ExcludeMark> Excludes { get; set; } = new();
}

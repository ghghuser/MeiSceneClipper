using System.Globalization;
using System.Text.RegularExpressions;

namespace MeiSceneClipper.Core;

/// <summary>
/// 保存するファイル名の規則。使える項目: {title}=元のファイル名、{name}=区間名、{start}・{end}=開始・終了の時刻（00h01m05s 形式）、
/// {n}=連番（2桁）。空の項目で「__」にならないよう、連続する _ は1つにまとめる。
/// </summary>
public static partial class SaveNaming
{
    public const string DefaultTemplate = "{title}_{name}_{start}-{end}";
    public const int MaxBaseLength = 150;

    [GeneratedRegex(@"\{(title|name|start|end|n)\}")]
    private static partial Regex Token();

    [GeneratedRegex("_{2,}")]
    private static partial Regex Underscores();

    /// <summary>拡張子を除いたファイル名。ファイル名に使えない文字は除き、空なら audio。</summary>
    public static string Render(string template, string sourceFileName, string rangeName, long startMs, long endMs, int number)
    {
        var title = CutPlan.Sanitize(Path.GetFileNameWithoutExtension(sourceFileName));
        if (title.Length == 0) title = "audio";
        var name = CutPlan.Sanitize(rangeName);
        var source = string.IsNullOrWhiteSpace(template) ? DefaultTemplate : template;

        var text = Token().Replace(source, m => m.Groups[1].Value switch
        {
            "title" => title,
            "name" => name,
            "start" => CutPlan.TimeToken(startMs),
            "end" => CutPlan.TimeToken(endMs),
            _ => number.ToString("00", CultureInfo.InvariantCulture),
        });
        text = Underscores().Replace(text, "_");
        var cleaned = CutPlan.Sanitize(text).Trim('_', ' ');
        if (cleaned.Length > MaxBaseLength) cleaned = cleaned[..MaxBaseLength].TrimEnd('_', ' ', '.');
        return cleaned.Length == 0 ? "audio" : cleaned;
    }

    /// <summary>
    /// 同じ名前のファイルがあれば _2, _3 … を付けて、上書きを避けたパスを返す（自動保存・一括保存用）。
    /// 書き込み途中の別名（.part）が残っている場合も避ける。
    /// </summary>
    public static string UniquePath(string folder, string baseName, string extension, Func<string, bool> exists)
    {
        var path = Path.Combine(folder, baseName + extension);
        for (var i = 2; i < 10_000 && (exists(path) || exists(CutPlan.TempPathFor(path))); i++)
            path = Path.Combine(folder, $"{baseName}_{i}{extension}");
        return path;
    }
}

namespace MeiSceneClipper.SelfTest;

/// <summary>最小の自己テスト用ハーネス。失敗が1件でもあれば終了コード1。</summary>
internal static class Check
{
    private static int _failed;
    private static int _total;

    public static void That(bool condition, string name, string detail = "")
    {
        _total++;
        if (condition) { Console.WriteLine($"OK   {name}"); return; }
        _failed++;
        Console.WriteLine($"error: NG   {name} {detail}");
    }

    public static void Equal<T>(T expected, T actual, string name) =>
        That(EqualityComparer<T>.Default.Equals(expected, actual), name, $"(期待={expected} 実際={actual})");

    public static int Finish()
    {
        Console.WriteLine($"{_total - _failed}/{_total} 件OK");
        return _failed == 0 ? 0 : 1;
    }
}

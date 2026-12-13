using System.Text.Json;

namespace MeiSceneClipper.Core;

public enum LoadStatus
{
    /// <summary>記録が無かったので新規。</summary>
    New,
    Loaded,
    /// <summary>本体が壊れていたので、1世代前のバックアップから復元した。</summary>
    RestoredFromBackup,
    /// <summary>本体もバックアップも壊れていた。空の状態で始め、壊れたファイルは別名で残した。</summary>
    Failed,
}

public sealed record LoadResult(Session Session, LoadStatus Status, string? Detail);

/// <summary>
/// 作業の記録（JSON）の保存と読み込み。作業単位1つにつき1ファイル（data/sessions/s_キー.json）。
/// 保存は一時ファイル→置き換え。置き換える直前に、正常な本体を .bak へ1世代だけ残す。
/// </summary>
public sealed class SessionStore
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    private readonly string _dir;

    public SessionStore(string dir) => _dir = dir;

    /// <summary>ファイルの識別から記録のキーを作る。サイズと先頭部分のハッシュが同じなら、移動・改名しても同じ記録になる。</summary>
    public static string KeyOf(FileRef file)
    {
        var hash = file.HeadHash.Length >= 16 ? file.HeadHash[..16] : file.HeadHash;
        return $"{file.Size:x}-{hash}";
    }

    public string PathOf(string key) => Path.Combine(_dir, $"s_{key}.json");

    /// <summary>保存。失敗しても例外は投げず、原因を返す（成功は null）。</summary>
    public string? Save(string key, Session session)
    {
        var problem = SessionValidator.Check(session);
        if (problem is not null) return $"保存せず（内容が不正: {problem}）";
        try
        {
            var main = PathOf(key);
            var text = JsonSerializer.Serialize(session, Json);
            AtomicFile.WriteAllText(main, text, () =>
            {
                // 正常な本体だけを退避する。壊れた本体で、正常なバックアップを潰さない
                if (File.Exists(main) && TryRead(main, out _, out _)) File.Copy(main, main + ".bak", overwrite: true);
            });
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ex.Message;
        }
    }

    public LoadResult Load(string key, Func<Session> createNew)
    {
        var main = PathOf(key);
        var bak = main + ".bak";

        if (!File.Exists(main) && !File.Exists(bak)) return new(createNew(), LoadStatus.New, null);
        if (TryRead(main, out var session, out var error)) return new(session!, LoadStatus.Loaded, null);

        var detail = File.Exists(main) ? error : "本体が無い";
        KeepCorrupt(main);

        if (TryRead(bak, out var restored, out _))
        {
            Save(key, restored!); // 本体を復元しておく
            return new(restored!, LoadStatus.RestoredFromBackup, detail);
        }
        return new(createNew(), LoadStatus.Failed, detail);
    }

    private static bool TryRead(string path, out Session? session, out string? error)
    {
        session = null;
        try
        {
            if (!File.Exists(path)) { error = "ファイルが無い"; return false; }
            session = JsonSerializer.Deserialize<Session>(File.ReadAllText(path), Json);
            error = SessionValidator.Check(session);
            if (error is null) return true;
            session = null;
            return false;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            error = ex.Message;
            return false;
        }
    }

    /// <summary>壊れた本体を、別名で残す（上書きして失わない）。</summary>
    private static void KeepCorrupt(string main)
    {
        if (!File.Exists(main)) return;
        try
        {
            File.Move(main, $"{main}.corrupt-{DateTime.Now:yyyyMMddHHmmss}", overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 退避できない場合も、後の保存で本体は置き換わる。壊れた中身が残らないだけで、記録の読み込みは続けられる
        }
    }
}

namespace MeiSceneClipper.Core;

/// <summary>再生・シーク・位置取得の共通の窓口。再生エンジン（NAudio、将来はlibmpv）を差し替えられるようにする。</summary>
public interface IAudioPlayer : IDisposable
{
    bool IsOpen { get; }
    long LengthMs { get; }

    /// <summary>実際に鳴っている位置（出力バッファの先読み分を含まない）。</summary>
    long PositionMs { get; }

    bool IsPlaying { get; }

    /// <summary>開けなかった場合は例外を投げ、直前に開いていたファイルはそのまま残す。</summary>
    void Open(string path);

    void Play();
    void Pause();
    void Seek(long ms);

    /// <summary>末尾に達した、または再生が異常終了した。引数は異常時の原因（正常終了は null）。UIスレッドで呼ばれる。</summary>
    event Action<string?>? Ended;
}

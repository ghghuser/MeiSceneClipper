using System.Windows.Threading;
using MeiSceneClipper.Core;
using NAudio.Wave;

namespace MeiSceneClipper.Audio;

/// <summary>
/// NAudio（Media Foundation）による再生。位置は「出力バッファへ先読みした分」ではなく、
/// 実際に鳴らした分から求める。シークのたびに出力を作り直し、古いバッファの音が残らないようにする。
/// </summary>
internal sealed class NAudioPlayer : IAudioPlayer
{
    private const int BufferMs = 80;
    private const int BufferCount = 3;

    private readonly Dispatcher _dispatcher;
    private MediaFoundationReader? _reader;
    private IWavePlayer? _out;
    private long _baseMs;      // 現在の出力を作った時点の位置
    private bool _playing;

    public NAudioPlayer(Dispatcher dispatcher) => _dispatcher = dispatcher;

    public event Action<string?>? Ended;

    public bool IsOpen => _reader is not null;
    public bool IsPlaying => _playing;
    public long LengthMs => _reader is null ? 0 : (long)_reader.TotalTime.TotalMilliseconds;

    public long PositionMs
    {
        get
        {
            if (_reader is null) return 0;
            if (_out is null) return _baseMs;
            if (_out is IWavePosition wp)
            {
                var played = wp.GetPosition() * 1000 / Math.Max(1, _reader.WaveFormat.AverageBytesPerSecond);
                return Math.Min(LengthMs, _baseMs + played);
            }
            // 出力が実際の再生位置を返せない場合: 先読み分を引いた概算
            var ahead = (long)_reader.CurrentTime.TotalMilliseconds - BufferMs * BufferCount;
            return Math.Clamp(ahead, _baseMs, LengthMs);
        }
    }

    public void Open(string path)
    {
        var reader = new MediaFoundationReader(path); // 失敗した場合は、開いていたファイルをそのまま残す
        Close();
        _reader = reader;
        _baseMs = 0;
    }

    public void Play()
    {
        if (_reader is null) return;
        if (_out is null && _baseMs >= LengthMs) return; // 末尾では再生しない（戻る/シークで位置を変える）
        if (_out is null)
        {
            var output = new WaveOut { BufferMilliseconds = BufferMs, NumberOfBuffers = BufferCount };
            output.Init(_reader);
            output.PlaybackStopped += OnStopped;
            _baseMs = (long)_reader.CurrentTime.TotalMilliseconds;
            _out = output;
        }
        _out.Play();
        _playing = true;
    }

    public void Pause()
    {
        _out?.Pause();
        _playing = false;
    }

    public void Seek(long ms)
    {
        if (_reader is null) return;
        var wasPlaying = _playing;
        ReleaseOutput();
        _reader.CurrentTime = TimeSpan.FromMilliseconds(Math.Clamp(ms, 0, LengthMs));
        _baseMs = (long)_reader.CurrentTime.TotalMilliseconds;
        if (wasPlaying) Play();
    }

    private void OnStopped(object? sender, StoppedEventArgs e)
    {
        // 出力のスレッドから呼ばれる場合があるため、UIスレッドへ移して処理する
        _dispatcher.InvokeAsync(() =>
        {
            if (!ReferenceEquals(sender, _out)) return; // シークで作り直した前の出力の通知は無視
            var position = PositionMs;
            ReleaseOutput();
            _baseMs = position;
            Ended?.Invoke(e.Exception?.Message);
        });
    }

    /// <summary>出力を止めて捨てる（バッファの音も捨てる）。リーダーは残す。</summary>
    private void ReleaseOutput()
    {
        var output = _out;
        _out = null;
        _playing = false;
        if (output is null) return;
        output.PlaybackStopped -= OnStopped;
        output.Dispose();
    }

    private void Close()
    {
        ReleaseOutput();
        _reader?.Dispose();
        _reader = null;
    }

    public void Dispose() => Close();
}

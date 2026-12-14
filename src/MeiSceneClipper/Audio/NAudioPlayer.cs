using System.Windows.Threading;
using MeiSceneClipper.Core;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace MeiSceneClipper.Audio;

/// <summary>
/// NAudio（Media Foundation）による再生。位置は「出力バッファへ先読みした分」ではなく、実際に鳴らした分から求める。
/// 出力は再生を始めるときに作り、一時停止・移動では作り直さない（音の切れ目のノイズを避けるため。SeekFadeSource を参照）。
/// </summary>
internal sealed class NAudioPlayer : IAudioPlayer
{
    private const int BufferMs = 30;
    private const int BufferCount = 3;

    private readonly Dispatcher _dispatcher;
    private MediaFoundationReader? _reader;
    private IWavePlayer? _out;
    private SeekFadeSource? _source;
    private int _frameBytes = 4;
    private long _baseMs;      // 出力が無いときの位置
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
            if (_out is not IWavePosition wp || _source is null) return _baseMs;
            return Math.Min(LengthMs, _source.PositionMs(wp.GetPosition() / _frameBytes));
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
        if (_out is null)
        {
            if (_baseMs >= LengthMs) return; // 末尾では再生しない（戻る/シークで位置を変える）
            var source = new SeekFadeSource(_reader, _baseMs);
            var output = new WaveOut { BufferMilliseconds = BufferMs, NumberOfBuffers = BufferCount };
            output.Init(new SampleToWaveProvider16(source));
            output.PlaybackStopped += OnStopped;
            _frameBytes = 2 * source.WaveFormat.Channels;
            _source = source;
            _out = output;
            output.Play();
        }
        else
        {
            _source!.SetPlay(true);
        }
        _playing = true;
    }

    public void Pause()
    {
        _source?.SetPlay(false);
        _playing = false;
    }

    public void Seek(long ms)
    {
        if (_reader is null) return;
        ms = Math.Clamp(ms, 0, LengthMs);
        if (_out is not null && _source is not null)
        {
            _source.RequestSeek(ms);
            return;
        }
        _reader.CurrentTime = TimeSpan.FromMilliseconds(ms);
        _baseMs = (long)_reader.CurrentTime.TotalMilliseconds;
    }

    private void OnStopped(object? sender, StoppedEventArgs e)
    {
        // 出力のスレッドから呼ばれる場合があるため、UIスレッドへ移して処理する
        _dispatcher.InvokeAsync(() =>
        {
            if (!ReferenceEquals(sender, _out)) return;
            var position = PositionMs;
            ReleaseOutput();
            _baseMs = position;
            Ended?.Invoke(e.Exception?.Message);
        });
    }

    /// <summary>出力を止めて捨てる。リーダーは残す。</summary>
    private void ReleaseOutput()
    {
        var output = _out;
        _out = null;
        _source = null;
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

using NAudio.Wave;

namespace MeiSceneClipper.Audio;

/// <summary>
/// 再生・一時停止・移動のたびに、音の切れ目で「ブツッ」と鳴らないようにする音源。
/// 出力は作り直さず、この音源が短いフェードアウト→移動→フェードインを行う（途切れのない波形になる）。
/// 移動・一時停止の要求は UI スレッドから受け取り、実際の処理は出力側のスレッド（Read）で行う。
/// </summary>
internal sealed class SeekFadeSource : ISampleProvider
{
    private const int FadeMs = 10;
    private const int MaxChunkFrames = 1024;

    private sealed record Seg(long StartFrame, long BaseMs, bool Moving, bool ShowAhead);

    private readonly MediaFoundationReader _reader;
    private readonly ISampleProvider _src;
    private readonly int _channels;
    private readonly int _rate;
    private readonly float _step;
    private readonly object _lock = new();

    private volatile bool _wantPlay;
    private long _seekMs = -1;
    private float _gain;
    private long _produced;     // これまでに出力へ渡したフレーム数
    private bool _moving;
    private bool _afterSeek;
    private Seg _prev;
    private Seg _cur;

    public SeekFadeSource(MediaFoundationReader reader, long startMs)
    {
        _reader = reader;
        _src = reader.ToSampleProvider();
        _channels = _src.WaveFormat.Channels;
        _rate = _src.WaveFormat.SampleRate;
        _step = 1f / Math.Max(1, _rate * FadeMs / 1000);
        _prev = _cur = new Seg(0, startMs, false, true);
        _wantPlay = true;
    }

    public WaveFormat WaveFormat => _src.WaveFormat;

    public void SetPlay(bool play) => _wantPlay = play;

    public void RequestSeek(long ms) => Interlocked.Exchange(ref _seekMs, Math.Max(0, ms));

    /// <summary>実際に鳴らし終えたフレーム数から、いまの再生位置(ms)を求める。移動直後は、移動先をすぐ返す。</summary>
    public long PositionMs(long playedFrames)
    {
        var pending = Interlocked.Read(ref _seekMs);
        if (pending >= 0) return pending;
        Seg s;
        lock (_lock) s = _cur.ShowAhead || playedFrames >= _cur.StartFrame ? _cur : _prev;
        return s.Moving ? s.BaseMs + Math.Max(0, playedFrames - s.StartFrame) * 1000 / _rate : s.BaseMs;
    }

    public int Read(float[] buffer, int offset, int count)
    {
        var frames = count / _channels;
        var done = 0;
        while (done < frames)
        {
            var seekMs = Interlocked.Read(ref _seekMs);
            var silence = !_wantPlay || seekMs >= 0;
            if (silence && _gain <= 0f)
            {
                if (seekMs >= 0) { DoSeek(seekMs, done); continue; }
                if (_moving) Mark(done, false, ReaderMs(), false);
                Array.Clear(buffer, offset + done * _channels, (frames - done) * _channels);
                done = frames;
                break;
            }
            if (!silence && !_moving) Mark(done, true, ReaderMs(), _afterSeek);

            var n = Math.Min(frames - done, MaxChunkFrames);
            if (silence) n = Math.Min(n, (int)Math.Ceiling(_gain / _step)); // 音量が0になるところまで
            var at = offset + done * _channels;
            var got = _src.Read(buffer, at, n * _channels) / _channels;
            if (got == 0)
            {
                if (!silence) break; // 末尾。ここで終える
                _gain = 0f;
                continue;
            }
            for (var i = 0; i < got; i++)
            {
                _gain = silence ? Math.Max(0f, _gain - _step) : Math.Min(1f, _gain + _step);
                for (var c = 0; c < _channels; c++) buffer[at++] *= _gain;
            }
            done += got;
        }
        _produced += done;
        return done * _channels;
    }

    private long ReaderMs() => (long)_reader.CurrentTime.TotalMilliseconds;

    private void DoSeek(long ms, int doneFrames)
    {
        _reader.CurrentTime = TimeSpan.FromMilliseconds(Math.Clamp(ms, 0, (long)_reader.TotalTime.TotalMilliseconds));
        Interlocked.CompareExchange(ref _seekMs, -1, ms); // 途中で新しい要求が来ていたら残す
        Mark(doneFrames, false, ReaderMs(), true);
        _afterSeek = true;
    }

    private void Mark(int doneFrames, bool moving, long baseMs, bool showAhead)
    {
        lock (_lock)
        {
            _prev = _cur;
            _cur = new Seg(_produced + doneFrames, baseMs, moving, showAhead);
        }
        _moving = moving;
        if (moving) _afterSeek = false;
    }
}

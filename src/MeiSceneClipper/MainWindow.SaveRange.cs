using MeiSceneClipper.Core;
using MeiSceneClipper.Tools;
using MeiSceneClipper.UI;

namespace MeiSceneClipper;

// 1つの区間をファイルへ書き出す処理（無劣化コピー、またはフェード付きの再エンコード）。
public partial class MainWindow
{
    // ---- 1つの区間を書き出す ----

    /// <summary>
    /// 区間を output へ書き出す。成功は null、失敗は原因。書き込み中は別名（.part）にし、完了してから本来の名前へ移す。
    /// フェードなしは無劣化コピー、ありは元と同じ形式で再エンコード。
    /// </summary>
    private async Task<string?> SaveRangeToAsync(RangeMark range, string source, long lengthMs, string output, CancellationToken cancel)
    {
        var temp = CutPlan.TempPathFor(output);
        var span = FadePlan.Compute(range.Start.TimeMs, range.End.TimeMs, lengthMs, range.FadeMode, range.FadeInSec, range.FadeOutSec);
        List<string> args;
        if (!span.HasFade)
        {
            args = CutPlan.BuildCutArgs(source, temp, span.StartMs, span.EndMs);
        }
        else
        {
            var info = await GetAudioInfoAsync(source, cancel);
            if (info is null) return Loc.Get("main.save.noInfo");
            var encoder = FadeSave.EncoderArgs(info);
            if (encoder is null) return Loc.Format("main.save.unsupported", info.Codec);
            args = FadeSave.BuildArgs(source, temp, span, encoder);
        }

        var error = await FfmpegRunner.RunAsync(args, cancel);
        if (error is null)
        {
            try
            {
                File.Move(temp, output, overwrite: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                error = ex.Message;
            }
        }
        if (error is not null) TryDelete(temp);
        return error;
    }

    private async Task<AudioInfo?> GetAudioInfoAsync(string source, CancellationToken cancel)
    {
        if (_audioInfo is not null && string.Equals(_audioInfoPath, source, StringComparison.OrdinalIgnoreCase)) return _audioInfo;
        var info = await FfmpegProbe.ProbeAsync(source, cancel);
        if (info is null) return null;
        _audioInfo = info;
        _audioInfoPath = source;
        return info;
    }
}

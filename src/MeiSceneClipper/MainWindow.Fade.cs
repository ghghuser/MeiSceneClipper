using System.Globalization;
using System.Windows.Input;
using MeiSceneClipper.Core;
using MeiSceneClipper.UI;

namespace MeiSceneClipper;

// フェード欄: 選んでいる区間（複数選択なら、選んだすべて）のフェード方式と秒数を編集する。
public partial class MainWindow
{
    private bool _updatingFade;

    private List<RangeMark> SelectedRanges() =>
        RangeList.SelectedItems.OfType<RangeRow>().Select(r => r.Range).ToList();

    /// <summary>フェード欄を、選んでいる区間の値に合わせる。選んでいなければ使えなくする。</summary>
    private void UpdateFadePanel()
    {
        var range = SelectedRange();
        _updatingFade = true;
        FadePanel.IsEnabled = range is not null;
        FadeInBox.Text = range is null ? "" : FormatFadeSec(range.FadeInSec);
        FadeOutBox.Text = range is null ? "" : FormatFadeSec(range.FadeOutSec);
        var outside = range is not null && FadeModes.Normalize(range.FadeMode) == FadeModes.Outside;
        FadeInsideButton.Tag = range is not null && !outside ? "on" : null;
        FadeOutsideButton.Tag = outside ? "on" : null;
        FadeNote.Text = range is null ? "" : FadeNoteText(range);
        _updatingFade = false;
    }

    private static string FormatFadeSec(double sec) =>
        FadePlan.ClampSec(sec).ToString("0.###", CultureInfo.InvariantCulture);

    /// <summary>実際に出力される長さと、保存の方式（無劣化コピーか、再エンコードか）。</summary>
    private string FadeNoteText(RangeMark range)
    {
        var span = FadePlan.Compute(range.Start.TimeMs, range.End.TimeMs, _player.LengthMs,
            range.FadeMode, range.FadeInSec, range.FadeOutSec);
        var length = TimeFormat.Format(span.LengthMs, tenths: true);
        return span.HasFade ? Loc.Format("main.fade.note.reencode", length) : Loc.Format("main.fade.note.copy", length);
    }

    private void FadeInside_Click(object sender, System.Windows.RoutedEventArgs e) => ApplyFade(FadeModes.Inside);

    private void FadeOutside_Click(object sender, System.Windows.RoutedEventArgs e) => ApplyFade(FadeModes.Outside);

    private void FadeBox_LostFocus(object sender, System.Windows.RoutedEventArgs e) => ApplyFade(null);

    private void FadeBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        ApplyFade(null);
        Keyboard.ClearFocus();
        e.Handled = true;
    }

    /// <summary>mode が null なら方式は変えず、秒数だけを入力欄から反映する。</summary>
    private void ApplyFade(string? mode)
    {
        if (_updatingFade || _session is null) return;
        var ranges = SelectedRanges();
        if (ranges.Count == 0) return;
        if (!FadePlan.TryParseSec(FadeInBox.Text, out var fadeIn) || !FadePlan.TryParseSec(FadeOutBox.Text, out var fadeOut))
        {
            ShowMessage(Loc.Get("main.fade.invalid"));
            UpdateFadePanel();
            return;
        }

        _history.PushRanges(_sessionKey, _session.Ranges);
        var changed = false;
        foreach (var range in ranges)
            changed |= RangeEditor.SetFade(_session, range.Id, mode ?? range.FadeMode, fadeIn, fadeOut);
        if (!changed)
        {
            _history.DropLast();
            UpdateFadePanel();
            return;
        }
        ClearMessage();
        // 欄のフォーカスが外れた拍に、一覧の選択が変わる場合があるため、反映は選択が落ち着いてから行う
        Dispatcher.InvokeAsync(() => OnRangesChanged(SelectedRange()?.Id, SelectedRanges().Select(r => r.Id).ToList()));
    }
}

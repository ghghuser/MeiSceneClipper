using System.Windows.Controls;
using MeiSceneClipper.Core;
using MeiSceneClipper.UI;

namespace MeiSceneClipper;

// 仮置き: 時間軸のクリックで置く目印。マーク・区間の開始/終了をつける前の位置決めに使い、
// M・[・] やボタン、右クリックメニューが仮置きの位置を使う（無ければ現在の再生位置）。
public partial class MainWindow
{
    private long? _provisionalMs;

    private void SetProvisional(long? ms)
    {
        _provisionalMs = ms;
        Timeline.ProvisionalMs = ms;
        Overview.ProvisionalMs = ms;
        ProvisionalText.Text = ms is long m ? Loc.Format("main.provisional", TimeFormat.Format(m, tenths: true)) : "";
    }

    /// <summary>操作に使う位置を返し、仮置きがあれば解除する。仮置きが無ければ現在の再生位置。</summary>
    private long TakeActionPosition()
    {
        var ms = _provisionalMs ?? _player.PositionMs;
        SetProvisional(null);
        return ms;
    }

    private void ApplyClickMode()
    {
        Timeline.SwapClicks = _settings.SwapClicks;
        Overview.SwapClicks = _settings.SwapClicks;
    }

    private void OnTimelinePlace(long ms)
    {
        if (_player.IsOpen) SetProvisional(ms);
    }

    /// <summary>時間軸・全体バーの右クリック。クリックした位置を仮置きにして、その位置への操作を並べる。</summary>
    private void ShowTimelineMenu(TimelineView view, long ms)
    {
        if (_session is null || !_player.IsOpen) return;
        SetProvisional(ms);
        var menu = new ContextMenu { PlacementTarget = view };
        menu.Items.Add(MenuEntry(Loc.Get("main.tl.seek"), () => { SetProvisional(null); SeekTo(ms); }));
        menu.Items.Add(MenuEntry(Loc.Get("main.tl.mark"), () => { SetProvisional(null); AddMarkAt(ms); }));
        menu.Items.Add(MenuEntry(Loc.Get("main.tl.rangeStart"), () => { SetProvisional(null); RangeStartAt(ms); }));
        menu.Items.Add(MenuEntry(Loc.Get("main.tl.rangeEnd"), () => { SetProvisional(null); RangeEndAt(ms); }));

        var hasRange = SelectedRange() is not null;
        var setStart = MenuEntry(Loc.Get("main.tl.selStart"), () =>
        {
            SetProvisional(null);
            EditSelectedRange((s, id) => RangeEditor.SetStart(s, id, ms), seekToStart: true);
        });
        var setEnd = MenuEntry(Loc.Get("main.tl.selEnd"), () =>
        {
            SetProvisional(null);
            EditSelectedRange((s, id) => RangeEditor.SetEnd(s, id, ms, _player.LengthMs));
        });
        setStart.IsEnabled = setEnd.IsEnabled = hasRange;
        menu.Items.Add(setStart);
        menu.Items.Add(setEnd);
        menu.Items.Add(MenuEntry(Loc.Get("main.tl.clear"), () => SetProvisional(null)));
        menu.IsOpen = true;
    }
}

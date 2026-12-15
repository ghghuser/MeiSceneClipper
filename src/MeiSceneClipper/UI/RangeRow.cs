using System.ComponentModel;
using System.Runtime.CompilerServices;
using MeiSceneClipper.Core;

namespace MeiSceneClipper.UI;

/// <summary>名前をその場で編集できる一覧の行（マーク・区間マーク共通）。</summary>
public interface INameEditRow
{
    string Name { get; }
    bool IsEditing { get; set; }
    string EditText { get; set; }
}

/// <summary>区間マーク一覧の1行。</summary>
public sealed class RangeRow : INotifyPropertyChanged, INameEditRow
{
    private bool _isEditing;
    private string _editText = "";

    public RangeRow(RangeMark range)
    {
        Range = range;
        TimeText = $"{TimeFormat.Format(range.Start.TimeMs)} – {TimeFormat.Format(range.End.TimeMs)}";
        LengthText = TimeFormat.Format(range.End.TimeMs - range.Start.TimeMs);
        FadeText = FadeLabel(range);
    }

    /// <summary>フェードがあるときだけ表示する短い印（例: ↗2s ↘3s）。</summary>
    public string FadeText { get; }

    private static string FadeLabel(RangeMark range)
    {
        var fadeIn = FadePlan.ClampSec(range.FadeInSec);
        var fadeOut = FadePlan.ClampSec(range.FadeOutSec);
        if (fadeIn <= 0 && fadeOut <= 0) return "";
        var parts = new List<string>();
        if (fadeIn > 0) parts.Add("↗" + fadeIn.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "s");
        if (fadeOut > 0) parts.Add("↘" + fadeOut.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "s");
        return string.Join(" ", parts);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public RangeMark Range { get; }
    public string TimeText { get; }
    public string LengthText { get; }
    public string Name => Range.Name;

    public bool IsEditing
    {
        get => _isEditing;
        set
        {
            if (_isEditing == value) return;
            _isEditing = value;
            Raise();
        }
    }

    public string EditText
    {
        get => _editText;
        set
        {
            _editText = value;
            Raise();
        }
    }

    private void Raise([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

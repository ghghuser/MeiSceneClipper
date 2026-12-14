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

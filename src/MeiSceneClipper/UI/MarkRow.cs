using System.ComponentModel;
using System.Runtime.CompilerServices;
using MeiSceneClipper.Core;

namespace MeiSceneClipper.UI;

/// <summary>マーク一覧の1行。名前の変更は、その場の入力欄（IsEditing）で行う。</summary>
public sealed class MarkRow : INotifyPropertyChanged, INameEditRow
{
    private bool _isEditing;
    private string _editText = "";

    public MarkRow(Mark mark)
    {
        Mark = mark;
        TimeText = TimeFormat.Format(mark.TimeMs, tenths: true);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public Mark Mark { get; }
    public string TimeText { get; }
    public string Name => Mark.Name;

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

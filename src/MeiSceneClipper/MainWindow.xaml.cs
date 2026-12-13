using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using MeiSceneClipper.Audio;
using MeiSceneClipper.Core;
using MeiSceneClipper.UI;

namespace MeiSceneClipper;

// 画面の本体。機能別に MainWindow.File.cs（開く・記録・再開）、MainWindow.Play.cs（再生・キー）、
// MainWindow.Marks.cs（マーク一覧）へ分けている。
public partial class MainWindow : Window
{
    private readonly IAudioPlayer _player;
    private readonly SessionStore _store = new(Path.Combine(AppPaths.DataDir, "sessions"));
    private readonly string _settingsPath = Path.Combine(AppPaths.DataDir, "settings.ini");
    private readonly AppSettings _settings;
    private readonly DispatcherTimer _uiTimer = new() { Interval = TimeSpan.FromMilliseconds(100) };
    private readonly DispatcherTimer _saveTimer = new() { Interval = TimeSpan.FromSeconds(5) };

    private Session? _session;
    private string _sessionKey = "";
    private long _lastSavedPositionMs = -1;
    private bool _saveFailed;

    public MainWindow()
    {
        InitializeComponent();
        var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "?";
        VersionText.Text = Loc.Format("main.version", Loc.Get("app.name"), version);

        _settings = AppSettings.Load(_settingsPath);
        _player = new NAudioPlayer(Dispatcher);
        _player.Ended += OnPlayerEnded;

        BuildMoveButtons();
        SeekBar.PreviewMouseLeftButtonDown += (_, _) => _seekDragging = true;
        SeekBar.AddHandler(PreviewMouseLeftButtonUpEvent, new MouseButtonEventHandler(SeekBar_MouseUp), true);
        SeekBar.ValueChanged += (_, _) => { if (_seekDragging) ShowTime(); };
        PreviewKeyDown += OnPreviewKeyDown;

        _uiTimer.Tick += (_, _) => RefreshPlayback();
        _uiTimer.Start();
        _saveTimer.Tick += (_, _) => SavePositionIfChanged();
        _saveTimer.Start();

        Loaded += (_, _) => TryResume();
        Closing += (_, _) =>
        {
            SaveSession();
            _player.Dispose();
        };
    }

    /// <summary>移動ボタン（5秒〜1分）と、マークの位置の微調整ボタンを作る。文言は {0} を埋めるため、コードで作る。</summary>
    private void BuildMoveButtons()
    {
        var back = new (string Key, int Value, long Ms)[]
        {
            ("main.seek.back.min", 1, -60_000), ("main.seek.back.sec", 30, -30_000),
            ("main.seek.back.sec", 10, -10_000), ("main.seek.back.sec", 5, -5_000),
        };
        var fwd = new (string Key, int Value, long Ms)[]
        {
            ("main.seek.fwd.sec", 5, 5_000), ("main.seek.fwd.sec", 10, 10_000),
            ("main.seek.fwd.sec", 30, 30_000), ("main.seek.fwd.min", 1, 60_000),
        };
        var play = PlayButton;
        SeekPanel.Children.Clear();
        foreach (var b in back) SeekPanel.Children.Add(MoveButton(Loc.Format(b.Key, b.Value), b.Ms));
        SeekPanel.Children.Add(play);
        foreach (var b in fwd) SeekPanel.Children.Add(MoveButton(Loc.Format(b.Key, b.Value), b.Ms));

        NudgePanel.Children.Add(NudgeButton(Loc.Format("main.nudge.minus", "1"), -1_000));
        NudgePanel.Children.Add(NudgeButton(Loc.Format("main.nudge.minus", "0.1"), -100));
        NudgePanel.Children.Add(NudgeButton(Loc.Format("main.nudge.plus", "0.1"), 100));
        NudgePanel.Children.Add(NudgeButton(Loc.Format("main.nudge.plus", "1"), 1_000));
    }

    private Button MoveButton(string text, long ms)
    {
        var button = new Button { Content = text, MinWidth = 52 };
        button.Click += (_, _) => SeekBy(ms);
        return button;
    }

    private Button NudgeButton(string text, long ms)
    {
        var button = new Button { Content = text, Padding = new Thickness(6, 5, 6, 5) };
        button.Click += (_, _) => NudgeSelectedMark(ms);
        return button;
    }

    /// <summary>原因の近くに赤字（または黄字）で出す。ポップアップは出さない。</summary>
    private void ShowMessage(string text, bool warning = false)
    {
        MessageText.Text = text;
        MessageText.Foreground = (Brush)FindResource(warning ? "Brush.Warn" : "Brush.Error");
        MessageText.Visibility = Visibility.Visible;
    }

    private void ClearMessage()
    {
        MessageText.Text = "";
        MessageText.Visibility = Visibility.Collapsed;
    }
}

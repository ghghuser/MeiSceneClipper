using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using MeiSceneClipper.Audio;
using MeiSceneClipper.Core;
using MeiSceneClipper.UI;

namespace MeiSceneClipper;

// 画面の本体。機能別に MainWindow.File.cs（開く・ドロップ・記録・再開）、MainWindow.Play.cs（再生・時間軸・キー）、
// MainWindow.Marks.cs（マーク一覧）、MainWindow.MarkMenu.cs（右クリックメニュー・名前変更・元に戻す）へ分けている。
public partial class MainWindow : Window
{
    private readonly IAudioPlayer _player;
    private readonly SessionStore _store = new(Path.Combine(AppPaths.DataDir, "sessions"));
    private readonly string _settingsPath = Path.Combine(AppPaths.DataDir, "settings.ini");
    private readonly AppSettings _settings;
    private readonly DispatcherTimer _uiTimer = new() { Interval = TimeSpan.FromMilliseconds(100) };
    private readonly DispatcherTimer _saveTimer = new() { Interval = TimeSpan.FromSeconds(5) };

    private TrayIcon? _tray;
    private Session? _session;
    private string _sessionKey = "";
    private long _lastSavedPositionMs = -1;
    private bool _saveFailed;

    public MainWindow()
    {
        InitializeComponent();

        _settings = AppSettings.Load(_settingsPath);
        _player = new NAudioPlayer(Dispatcher);
        _player.Ended += OnPlayerEnded;

        BuildMoveButtons();
        BuildMarkMenu();
        BuildRangeMenu();
        Overview.WindowSource = Timeline.Viewport;
        Timeline.SeekRequested += SeekTo;
        Overview.SeekRequested += SeekTo;
        Timeline.ViewChanged += OnTimelineViewChanged;
        Timeline.UserScrolled += OnUserScrolled;
        Timeline.PlaceRequested += OnTimelinePlace;
        Overview.PlaceRequested += OnTimelinePlace;
        Timeline.ContextRequested += ms => ShowTimelineMenu(Timeline, ms);
        Overview.ContextRequested += ms => ShowTimelineMenu(Overview, ms);
        ApplyClickMode();
        Timeline.WheelMoved += OnTimelineWheel;
        Overview.WheelMoved += OnTimelineWheel;
        PreviewKeyDown += OnPreviewKeyDown;
        StateChanged += OnStateChanged;
        ApplyTray();
        UpdateFollowButtons();
        SourceInitialized += (_, _) =>
            (System.Windows.PresentationSource.FromVisual(this) as System.Windows.Interop.HwndSource)?.AddHook(OnWndProc);

        _uiTimer.Tick += (_, _) => RefreshPlayback();
        _uiTimer.Start();
        _saveTimer.Tick += (_, _) => SavePositionIfChanged();
        _saveTimer.Start();

        Loaded += (_, _) => TryResume();
        Closing += (_, _) =>
        {
            SaveSession();
            _player.Dispose();
            _tray?.Dispose();
        };
    }

    /// <summary>移動ボタン（5秒〜1分）を作る。文言は {0} を埋めるため、コードで作る。</summary>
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
        SeekPanel.Children.Clear(); // 再生ボタンを一度外してから、並べ直す
        foreach (var b in back) SeekPanel.Children.Add(MoveButton(Loc.Format(b.Key, b.Value), b.Ms));
        SeekPanel.Children.Add(play);
        foreach (var b in fwd) SeekPanel.Children.Add(MoveButton(Loc.Format(b.Key, b.Value), b.Ms));
    }

    private Button MoveButton(string text, long ms)
    {
        var button = new Button { Content = text, MinWidth = 52 };
        button.Click += (_, _) => SeekBy(ms);
        return button;
    }

    /// <summary>原因の近くに赤字（または黄字）で出す。ポップアップは出さない。</summary>
    private void ShowMessage(string text, bool warning = false)
    {
        MessageText.ContextMenu = null;
        MessageText.Text = text;
        MessageText.Foreground = (Brush)FindResource(warning ? "Brush.Warn" : "Brush.Error");
        MessageText.Visibility = Visibility.Visible;
    }

    private void ClearMessage()
    {
        MessageText.ContextMenu = null;
        MessageText.Text = "";
        MessageText.Visibility = Visibility.Collapsed;
    }

    // ---- 設定の反映・タスクトレイ ----

    private void SettingsButton_Click(object sender, RoutedEventArgs e) =>
        new SettingsWindow(_settings, ApplySettings) { Owner = this }.ShowDialog();

    /// <summary>設定ウィンドウでの変更のたびに呼ぶ。保存し、トレイの表示を合わせる。</summary>
    private void ApplySettings()
    {
        var error = _settings.Save(_settingsPath);
        if (error is not null) ShowMessage(Loc.Format("main.err.save", error));
        ApplyTray();
        ApplyClickMode();
    }

    private void ApplyTray()
    {
        if (_settings.ShowTrayIcon)
        {
            _tray ??= new TrayIcon(RestoreWindow, TogglePlay, () => Application.Current.Shutdown());
            _tray.Visible = true;
        }
        else if (_tray is not null)
        {
            _tray.Visible = false;
        }
    }

    private void RestoreWindow()
    {
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
    }

    private void OnStateChanged(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Minimized && _settings is { MinimizeToTray: true, ShowTrayIcon: true }) Hide();
    }
}

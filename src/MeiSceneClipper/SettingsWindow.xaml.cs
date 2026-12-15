using System.Globalization;
using System.Windows;
using System.Windows.Input;
using MeiSceneClipper.Core;
using MeiSceneClipper.UI;

namespace MeiSceneClipper;

/// <summary>設定ウィンドウ。変更のたびに onChanged を呼び、呼び出し側が反映と保存を行う。</summary>
public partial class SettingsWindow : Window
{
    private readonly AppSettings _settings;
    private readonly Action _onChanged;

    public SettingsWindow(AppSettings settings, Action onChanged)
    {
        _settings = settings;
        _onChanged = onChanged;
        InitializeComponent();

        ResumeCheck.IsChecked = settings.ResumeOnStartup;
        WheelSeekRadio.IsChecked = settings.Wheel == WheelMode.SeekPosition;
        WheelScrollRadio.IsChecked = settings.Wheel == WheelMode.ScrollView;
        WheelSecondsBox.Text = settings.WheelSeekSeconds.ToString(CultureInfo.InvariantCulture);
        ClickPlaceRadio.IsChecked = !settings.SwapClicks;
        ClickSeekRadio.IsChecked = settings.SwapClicks;
        TrayCheck.IsChecked = settings.ShowTrayIcon;
        MinimizeCheck.IsChecked = settings.MinimizeToTray;
        InitSaveTab();
        VersionText.Text = Loc.Format("settings.version", Loc.Get("app.name"),
            System.Reflection.Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "?");
        LicenseBox.Text = ReadResource("LICENSE.txt") + "\n\n" + ReadResource("ThirdPartyNotices.txt");
        UpdateEnabled();
    }

    private static string ReadResource(string name)
    {
        using var stream = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
        if (stream is null) return "";
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private void Changed()
    {
        UpdateEnabled();
        _onChanged();
    }

    /// <summary>トレイを出さない場合、「トレイへ格納」は働かないため、選べないようにする。秒数は位置の移動のときだけ使う。</summary>
    private void UpdateEnabled()
    {
        MinimizeCheck.IsEnabled = _settings.ShowTrayIcon;
        WheelSecondsBox.IsEnabled = _settings.Wheel == WheelMode.SeekPosition;
    }

    private void ResumeCheck_Click(object sender, RoutedEventArgs e)
    {
        _settings.ResumeOnStartup = ResumeCheck.IsChecked == true;
        Changed();
    }

    private void WheelRadio_Click(object sender, RoutedEventArgs e)
    {
        _settings.Wheel = WheelScrollRadio.IsChecked == true ? WheelMode.ScrollView : WheelMode.SeekPosition;
        Changed();
    }

    private void ClickRadio_Click(object sender, RoutedEventArgs e)
    {
        _settings.SwapClicks = ClickSeekRadio.IsChecked == true;
        Changed();
    }

    private void TrayCheck_Click(object sender, RoutedEventArgs e)
    {
        _settings.ShowTrayIcon = TrayCheck.IsChecked == true;
        Changed();
    }

    private void MinimizeCheck_Click(object sender, RoutedEventArgs e)
    {
        _settings.MinimizeToTray = MinimizeCheck.IsChecked == true;
        Changed();
    }

    private void WheelSecondsBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        CommitSeconds();
        e.Handled = true;
    }

    private void WheelSecondsBox_LostFocus(object sender, RoutedEventArgs e) => CommitSeconds();

    /// <summary>範囲外・数字以外は、原因の近くに赤字で示し、設定は変えない。</summary>
    private void CommitSeconds()
    {
        var valid = int.TryParse(WheelSecondsBox.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
                    && seconds is >= AppSettings.MinWheelSeconds and <= AppSettings.MaxWheelSeconds;
        WheelSecondsError.Visibility = valid ? Visibility.Collapsed : Visibility.Visible;
        if (!valid || seconds == _settings.WheelSeekSeconds) return;
        _settings.WheelSeekSeconds = seconds;
        Changed();
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        CommitSeconds(); // 入力中の値も、閉じる前に確定する
        Close();
    }
}

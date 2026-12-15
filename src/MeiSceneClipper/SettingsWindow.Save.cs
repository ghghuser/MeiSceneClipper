using System.Windows;
using System.Windows.Input;
using Microsoft.Win32;
using MeiSceneClipper.Core;
using MeiSceneClipper.UI;

namespace MeiSceneClipper;

// 設定の「保存」タブ: 自動保存・一括保存の保存先、ファイル名の規則、フェードの既定値。
public partial class SettingsWindow
{
    private void InitSaveTab()
    {
        AutoSaveDirBox.Text = _settings.AutoSaveDir;
        NameTemplateBox.Text = _settings.NameTemplate;
        UpdateNamePreview();
        var inside = FadeModes.Normalize(_settings.DefaultFadeMode) == FadeModes.Inside;
        FadeInsideRadio.IsChecked = inside;
        FadeOutsideRadio.IsChecked = !inside;
        FadeInDefaultBox.Text = _settings.DefaultFadeInSec.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
        FadeOutDefaultBox.Text = _settings.DefaultFadeOutSec.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
    }

    private void BrowseFolder_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = Loc.Get("main.save.pickFolder") };
        if (Directory.Exists(_settings.AutoSaveDir)) dialog.InitialDirectory = _settings.AutoSaveDir;
        if (dialog.ShowDialog(this) != true || string.IsNullOrEmpty(dialog.FolderName)) return;
        _settings.AutoSaveDir = dialog.FolderName;
        AutoSaveDirBox.Text = dialog.FolderName;
        Changed();
    }

    private void NameTemplateBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        CommitNameTemplate();
        e.Handled = true;
    }

    private void NameTemplateBox_LostFocus(object sender, RoutedEventArgs e) => CommitNameTemplate();

    /// <summary>空にしたときは、既定の規則へ戻す。</summary>
    private void CommitNameTemplate()
    {
        var text = NameTemplateBox.Text.Trim();
        if (text.Length == 0)
        {
            text = SaveNaming.DefaultTemplate;
            NameTemplateBox.Text = text;
        }
        UpdateNamePreview();
        if (text == _settings.NameTemplate) return;
        _settings.NameTemplate = text;
        Changed();
    }

    private void UpdateNamePreview()
    {
        var text = NameTemplateBox.Text.Trim();
        var sample = SaveNaming.Render(text, "sample.mp3", Loc.Get("settings.name.sampleRange"), 65_000, 150_000, 1);
        NamePreview.Text = Loc.Format("settings.name.preview", sample + ".mp3");
    }

    private void FadeRadio_Click(object sender, RoutedEventArgs e)
    {
        _settings.DefaultFadeMode = FadeOutsideRadio.IsChecked == true ? FadeModes.Outside : FadeModes.Inside;
        Changed();
    }

    private void FadeDefaultBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        CommitFadeDefaults();
        e.Handled = true;
    }

    private void FadeDefaultBox_LostFocus(object sender, RoutedEventArgs e) => CommitFadeDefaults();

    /// <summary>数字でない値は、原因の近くに赤字で示し、設定は変えない。</summary>
    private void CommitFadeDefaults()
    {
        var inOk = FadePlan.TryParseSec(FadeInDefaultBox.Text, out var fadeIn);
        var outOk = FadePlan.TryParseSec(FadeOutDefaultBox.Text, out var fadeOut);
        FadeDefaultError.Visibility = inOk && outOk ? Visibility.Collapsed : Visibility.Visible;
        if (!inOk || !outOk) return;
        if (Math.Abs(fadeIn - _settings.DefaultFadeInSec) < 1e-9 && Math.Abs(fadeOut - _settings.DefaultFadeOutSec) < 1e-9) return;
        _settings.DefaultFadeInSec = fadeIn;
        _settings.DefaultFadeOutSec = fadeOut;
        Changed();
    }
}

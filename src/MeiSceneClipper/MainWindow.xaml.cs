using System.Reflection;
using System.Windows;
using System.Windows.Media.Imaging;
using MeiSceneClipper.UI;

namespace MeiSceneClipper;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "?";
        VersionText.Text = Loc.Format("main.version", Loc.Get("app.name"), version);
        TryLoadCustomIcon();
    }

    /// <summary>data/MeiSceneClipper.ico があればウィンドウアイコンを差し替える。</summary>
    private void TryLoadCustomIcon()
    {
        if (!File.Exists(AppPaths.CustomIcon)) return;
        try
        {
            Icon = BitmapFrame.Create(new Uri(AppPaths.CustomIcon, UriKind.Absolute));
        }
        catch (Exception ex)
        {
            CrashLog.Write("MeiSceneClipper.log", $"アイコンを読めない: {ex.Message}");
        }
    }
}

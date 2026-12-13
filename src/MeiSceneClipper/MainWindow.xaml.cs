using System.Reflection;
using System.Windows;
using MeiSceneClipper.UI;

namespace MeiSceneClipper;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "?";
        VersionText.Text = Loc.Format("main.version", Loc.Get("app.name"), version);
    }
}

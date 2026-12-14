using Drawing = System.Drawing;
using WinForms = System.Windows.Forms;

namespace MeiSceneClipper.UI;

/// <summary>タスクトレイのアイコン。Windows専用のため、UI側に置く。アイコンはexeのアイコンと同じ。</summary>
internal sealed class TrayIcon : IDisposable
{
    private readonly WinForms.NotifyIcon _icon;

    public TrayIcon(Action showWindow, Action togglePlay, Action exit)
    {
        var menu = new WinForms.ContextMenuStrip();
        menu.Items.Add(Loc.Get("main.tray.show"), null, (_, _) => showWindow());
        menu.Items.Add(Loc.Get("main.tray.play"), null, (_, _) => togglePlay());
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add(Loc.Get("main.tray.exit"), null, (_, _) => exit());

        _icon = new WinForms.NotifyIcon
        {
            Text = Loc.Get("app.name"),
            ContextMenuStrip = menu,
            Icon = LoadIcon(),
        };
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == WinForms.MouseButtons.Left) showWindow();
        };
    }

    public bool Visible
    {
        get => _icon.Visible;
        set => _icon.Visible = value;
    }

    private static Drawing.Icon LoadIcon()
    {
        try
        {
            var path = Environment.ProcessPath;
            if (path is not null && Drawing.Icon.ExtractAssociatedIcon(path) is { } icon) return icon;
        }
        catch (Exception ex) when (ex is ArgumentException or IOException)
        {
            CrashLog.Write("MeiSceneClipper.log", $"トレイのアイコンを読めない: {ex.Message}");
        }
        return Drawing.SystemIcons.Application;
    }

    public void Dispose()
    {
        _icon.Visible = false; // 終了後にアイコンだけが残らないようにする
        _icon.Dispose();
    }
}

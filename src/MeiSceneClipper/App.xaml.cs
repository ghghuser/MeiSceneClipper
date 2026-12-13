using System.Threading;
using System.Windows;
using MeiSceneClipper.Core;
using MeiSceneClipper.UI;

namespace MeiSceneClipper;

public partial class App : Application
{
    private Mutex? _mutex;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        try
        {
            // 同じフォルダのexeだけを多重起動とみなす。2つ目は何も書き込まず終了
            _mutex = new Mutex(true, InstanceKey.ForFolder(AppPaths.ExeDir), out var isFirst);
            if (!isFirst)
            {
                Shutdown();
                return;
            }

            DispatcherUnhandledException += (_, args) =>
            {
                CrashLog.Write("MeiSceneClipper.log", args.Exception.ToString());
            };

            Loc.Load(Path.Combine(AppPaths.LangDir, "ja.ini"));
            new MainWindow().Show();
        }
        catch (Exception ex)
        {
            // 起動失敗: ログへ書いて、プロセスを残さず終了
            CrashLog.Crash(ex);
            Environment.Exit(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _mutex?.Dispose();
        base.OnExit(e);
    }
}

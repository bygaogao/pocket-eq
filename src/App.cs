using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace PocketEQ
{
    internal static class App
    {
        [STAThread]
        static int Main(string[] args)
        {
            Lang.English=Lang.UseEnglishByDefault;
            bool login = args.Any(a => string.Equals(a,"--tray",StringComparison.OrdinalIgnoreCase));
            bool first;
            using (var signal = new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\ToneDeck.bygaogao.DX1II.Show",out first))
            {
                if (!first)
                {
                    if (!login) signal.Set();
                    return 0;
                }
                // Hold the legacy name too so a second copy of the old control cannot race this one.
                bool compatible;
                using (var legacy = new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\PocketEQ.bygaogao.DX1II.Show",out compatible))
                {
                    if (!compatible)
                    {
                        if (!login) MessageBox.Show(Lang.T("请先从托盘退出旧版 Pocket EQ，再打开音色盘。"),"音色盘",MessageBoxButton.OK,MessageBoxImage.Information);
                        return 0;
                    }
                    try { return Run(signal,legacy,login); }
                    catch (Exception ex)
                    {
                        if (!login) MessageBox.Show(Lang.T("无法启动音色盘。请完整解压后重试。\n")+ex.Message,Product.Name,MessageBoxButton.OK,MessageBoxImage.Warning);
                        return 1;
                    }
                }
            }
        }

        static int Run(EventWaitHandle signal,EventWaitHandle legacy,bool login)
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),Product.User);
            var prefs = Prefs.LoadProduct(root);
            Lang.English=prefs.English;
            if (login && prefs.LaunchAtLogin == false) return 0;
            var startup = new Startup(new WindowsStartupStore(),prefs,Assembly.GetExecutingAssembly().Location);
            using (var desktop = new WindowsDesktop(prefs.PresetFolder))
            {
                var tray = new NotificationIcon();
                var client = new Presenter(prefs,new Controller(new UsbBus()),desktop,startup,tray);
                app.MainWindow = client.Main.Panel.View;
                using (var shell = new WindowsShell(client,view => desktop.Owner = view,tray))
                {
                    WaitOrTimerCallback restore = (s,t) => {
                        if (!app.Dispatcher.HasShutdownStarted)
                            app.Dispatcher.BeginInvoke(new Action(() => { if (!client.Stopped) { client.Show(); shell.ActivateCurrent(); } }));
                    };
                    var incoming = ThreadPool.RegisterWaitForSingleObject(signal,restore,null,-1,false);
                    var previous = ThreadPool.RegisterWaitForSingleObject(legacy,restore,null,-1,false);
                    client.ExitRequested += () => { shell.Dispose(); app.Shutdown(); };
                    app.SessionEnding += (s,e) => client.Shutdown();
                    app.Startup += (s,e) =>
                    {
                        startup.Refresh();
                        client.Start(login && prefs.Quiet);
                    };
                    try { return app.Run(); }
                    finally { incoming.Unregister(null); previous.Unregister(null); }
                }
            }
        }
    }
}

using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Threading;
using System.Reflection;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace PocketEQ
{
    internal static class App
    {
        [STAThread]
        static int Main(string[] args)
        {
            bool quiet = args.Any(a => string.Equals(a, "--tray", StringComparison.OrdinalIgnoreCase));
            bool first;
            using (var sig = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\PocketEQ.bygaogao.DX1II.Show", out first))
            {
                if (!first)
                {
                    if (!quiet)
                        sig.Set();
                    return 0;
                }

                try
                {
                    return Run(sig, quiet);
                }
                catch (Exception ex)
                {
                    if (!quiet)
                        MessageBox.Show("启动失败，请完整解压后重试。\n" + ex.Message, "Pocket EQ", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return 1;
                }
            }
        }

        static int Run(EventWaitHandle signal, bool quiet)
        {
            var app = new Application
            {
                ShutdownMode = ShutdownMode.OnExplicitShutdown
            };
            var prefs = new Prefs(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Product.User, "PocketEQ"));
            if (quiet && prefs.LaunchAtLogin == false)
                return 0;
            string executable = Assembly.GetExecutingAssembly().Location;
            var startup = new Startup(new WindowsStartupStore(), prefs, executable);
            var host = new WindowsDesktop();
            var presenter = new Presenter(prefs, new Controller(new UsbBus()), host, startup);
            host.Owner = presenter.W;
            app.MainWindow = presenter.W;
            presenter.W.ShowInTaskbar = prefs.Taskbar;
            presenter.Restore();
            var popup = new TrayPanel(presenter);
            var dispatcher = app.Dispatcher;
            Action<Action> onUI = action =>
            {
                if (!dispatcher.HasShutdownStarted)
                    dispatcher.BeginInvoke(action);
            };
            var incoming = ThreadPool.RegisterWaitForSingleObject(signal, (s, t) => onUI(presenter.Show), null, -1, false);
            UserPreferenceChangedEventHandler theme = (s, e) => onUI(presenter.SystemChanged);
            EventHandler screen = (s, e) => onUI(presenter.Clamp);
            SystemEvents.UserPreferenceChanged += theme;
            SystemEvents.DisplaySettingsChanged += screen;
            using (var tray = new Forms.NotifyIcon())
            using (var icon = System.Drawing.Icon.ExtractAssociatedIcon(executable))
            {
                tray.Icon = icon;
                tray.Text = Product.Title;
                presenter.StateUpdated += () =>
                {
                    if (!presenter.W.IsVisible && !popup.View.IsVisible)
                    {
                        tray.Text = Product.Title;
                        return;
                    }

                    var s = presenter.DeviceState;
                    string detail = s.Connected ? (s.Active == 0 ? "PEQ 关" : s.Active <= 3 ? "EQ" + s.Active : "其他") : "未连接";
                    string next = Product.Title + " · " + detail;
                    if (next != tray.Text)
                        tray.Text = next;
                };
                tray.MouseClick += (s, e) =>
                {
                    if (e.Button == Forms.MouseButtons.Left)
                        onUI(() =>
                        {
                            popup.Dismiss();
                            presenter.Show();
                        });
                    else if (e.Button == Forms.MouseButtons.Right)
                        onUI(() => TrayPlacement.Display(popup));
                };
                presenter.ExitRequested += () =>
                {
                    tray.Visible = false;
                    app.Shutdown();
                };
                presenter.W.Loaded += (s, e) => presenter.Clamp();
                presenter.W.Closing += (s, e) =>
                {
                    if (tray.Visible && !dispatcher.HasShutdownStarted)
                    {
                        e.Cancel = true;
                        onUI(presenter.Hide);
                    }
                };
                app.SessionEnding += (s, e) =>
                {
                    tray.Visible = false;
                    prefs.Save();
                };
                presenter.W.StateChanged += (s, e) =>
                {
                    if (presenter.W.WindowState == WindowState.Minimized)
                        presenter.Hide();
                };
                presenter.W.IsVisibleChanged += (s, e) =>
                {
                    if (!presenter.W.IsVisible)
                    {
                        tray.Text = Product.Title;
                        prefs.Save();
                    }
                };
                popup.View.IsVisibleChanged += (s, e) =>
                {
                    if (!presenter.W.IsVisible && !popup.View.IsVisible)
                        tray.Text = Product.Title;
                };
                try
                {
                    tray.Visible = true;
                    // Start after the dispatcher has installed a UI synchronization context.
                    app.Startup += (s, e) =>
                    {
                        startup.Initialize(quiet);
                        presenter.Start(!quiet);
                        if (!quiet)
                            presenter.W.Show();
                    };
                    return app.Run();
                }
                finally
                {
                    tray.Visible = false;
                    incoming.Unregister(null);
                    SystemEvents.UserPreferenceChanged -= theme;
                    SystemEvents.DisplaySettingsChanged -= screen;
                }
            }
        }
    }

    // Work in device pixels for the notification area, including monitors to the left of the primary display.
    internal static class TrayPlacement
    {
        [DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")]
        static extern bool SetForegroundWindow(IntPtr hwnd);
        static System.Drawing.Point origin;
        internal static void Display(TrayPanel panel)
        {
            origin = Forms.Control.MousePosition;
            var view = panel.View;
            bool first = PresentationSource.FromVisual(view) == null;
            if (first)
            {
                view.SizeChanged += (s, e) =>
                {
                    if (view.IsVisible)
                        Place(view);
                };
                view.DpiChanged += (s, e) => view.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => Place(view)));
            }

            view.Opacity = 0;
            panel.Show();
            Place(view);
            SetForegroundWindow(new WindowInteropHelper(view).Handle);
            view.Opacity = 1;
        }

        static void Place(Window view)
        {
            if (!view.IsVisible)
                return;
            var src = PresentationSource.FromVisual(view);
            if (src == null)
                return;
            var m = src.CompositionTarget.TransformToDevice;
            var area = Forms.Screen.FromPoint(origin).WorkingArea;
            int width = (int)Math.Ceiling(view.Width * m.M11), height = (int)Math.Ceiling(view.Height * m.M22);
            int x = Math.Max(area.Left, Math.Min(area.Right - width, origin.X - width + 30));
            int y = origin.Y < area.Top + area.Height / 2 ? origin.Y + 2 : origin.Y - height - 2;
            y = Math.Max(area.Top, Math.Min(area.Bottom - height, y));
            SetWindowPos(new WindowInteropHelper(view).Handle, IntPtr.Zero, x, y, 0, 0, 0x15);
        }
    }
}

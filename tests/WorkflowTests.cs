using System;
using System.Threading;
using System.IO;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Controls;

namespace PocketEQ
{
    internal static partial class Tests
    {
        static void DrainUntil(Func<bool> done)
        {
            if (done())
                return;
            var end = DateTime.UtcNow.AddSeconds(6);
            var frame = new DispatcherFrame();
            var interval = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(5)
            };
            interval.Tick += (s, e) =>
            {
                if (done() || DateTime.UtcNow > end)
                    frame.Continue = false;
            };
            interval.Start();
            Dispatcher.PushFrame(frame);
            interval.Stop();
            if (!done())
                throw new TimeoutException("Dispatcher test did not complete");
        }

        static void IntegrationTests()
        {
            var old = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
            try
            {
                var prefs = new Prefs(Path.Combine(temp, "member"))
                {
                    Theme = "Light",
                    LaunchAtLogin = null
                };
                var store = new VirtualStartup();
                var startup = new Startup(store, prefs, TestExe);
                var host = new VirtualDesktop();
                var bus = new Fake();
                var shell = new Presenter(prefs, new Controller(bus), host, startup);
                var tray = new TrayPanel(shell);
                startup.Initialize(false);
                bus.All.Add(A);
                shell.Start(false);
                Assert(!shell.W.IsVisible && !tray.View.IsVisible && !shell.DeviceState.Connected && bus.Writes == 0, "no visible window or write on logon");
                shell.Refresh();
                DrainUntil(() => shell.DeviceState.Connected);
                Assert(bus.Writes == 0 && shell.DeviceState.Active == 1, "tray-only connection is read-only");
                tray.Update();
                var items = (Panel)((Border)tray.View.Content).Child;
                Hit(Action(items, "EQ2 Live"));
                DrainUntil(() => shell.DeviceState.Active == 2);
                Assert(bus.Writes == 1 && bus.Current == 2, "background tray EQ2 action");
                Hit(Action(items, "EQ2 Live"));
                Assert(bus.Writes == 1, "tray current EQ re-click");
                shell.QuickSwitch(3, B.Key);
                Assert(bus.Writes == 1, "outdated tray selection rejected");
                bus.Current = 3;
                shell.Refresh();
                DrainUntil(() => shell.DeviceState.Active == 3);
                Assert(bus.Writes == 1, "follow external EQ changes without writing");
                shell.Go(Page.Receive);
                host.Text = CodeExample;
                Hit(Action(shell.ui.Rows, "粘贴"));
                DrainUntil(() => Action(shell.ui.Rows, "复制分享码并打开官网").IsEnabled);
                Assert(host.Opened == null && bus.Writes == 1, "clipboard preview has no external action");
                Hit(Action(shell.ui.Rows, "复制分享码并打开官网"));
                Assert(host.Opened == Product.Home, "user-controlled handoff");
                shell.Go(Page.Home);
                Hit(shell.ui.Btn("Enabled"));
                Assert(shell.CurrentPage == Page.Bypass && bus.Writes == 1, "no action before confirm");
                bus.All.Clear();
                shell.Refresh();
                DrainUntil(() => !shell.DeviceState.Connected);
                Assert(shell.CurrentPage == Page.Home && shell.Pending == null, "disconnect cancelled confirmation");
                bus.All.Add(B);
                shell.Refresh();
                DrainUntil(() => shell.DeviceState.Connected);
                Assert(shell.DeviceState.Key == B.Key && bus.Writes == 1, "fresh connection does not inherit previous request");
                bus.All.Add(A);
                shell.Refresh();
                DrainUntil(() => shell.DeviceState.Found.Count == 2);
                Assert(shell.DeviceState.Key == B.Key, "additional unit keeps known selection");
                bus.All.Remove(B);
                shell.Refresh();
                DrainUntil(() => shell.DeviceState.Choose);
                Assert(!shell.CanSwitch && bus.Writes == 1, "replacement requires user selection");
                shell.Go(Page.Devices);
                Hit(Action(shell.ui.Rows, "DX1 II   ·   " + A.ShortID));
                DrainUntil(() => shell.DeviceState.Connected);
                Assert(shell.DeviceState.Unit == A && bus.Writes == 1, "choose surviving device");
                Hit(shell.ui.Btn("Enabled"));
                var actions = shell.ui.Rows.Children.OfType<Panel>().Single();
                Hit(Action(actions, "确认关闭"));
                DrainUntil(() => shell.DeviceState.Active == 0);
                Assert(bus.Writes == 2 && bus.Last == A.Key, "confirm on selected unit");
                Hit(shell.ui.Btn("Enabled"));
                DrainUntil(() => shell.DeviceState.Active == 3);
                Assert(bus.Writes == 3 && bus.Current == 3, "enable remembered selection");
                shell.Quit();
                Assert(!shell.CanSwitch, "stopped controller");
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(old);
            }
        }

        static void JpegTests()
        {
            foreach (string kind in new[]
            {
                "Code",
                "Curve",
                "Link",
                "Txt"
            }

            )
            {
                string original = Path.Combine(Asset.Root, "Sample-Light-" + kind + ".png");
                var bmp = BitmapFrame.Create(new Uri(original), BitmapCreateOptions.IgnoreImageCache, BitmapCacheOption.OnLoad);
                foreach (int target in new[]
                {
                    960,
                    720,
                    600
                }

                )
                {
                    string path = Path.Combine(Asset.Root, "Repost-" + kind + "-" + target + ".jpg");
                    double scale = target / (double)bmp.PixelWidth;
                    var small = new TransformedBitmap(bmp, new ScaleTransform(scale, scale));
                    var enc = new JpegBitmapEncoder
                    {
                        QualityLevel = 75
                    };
                    enc.Frames.Add(BitmapFrame.Create(small));
                    using (var stream = File.Create(path))
                        enc.Save(stream);
                    string content = ShareImage.ReadFile(path);
                    Assert(content == ShareImage.ReadFile(original), "QR survives JPEG 75 " + target + "px " + kind);
                }
            }
        }
    }
}

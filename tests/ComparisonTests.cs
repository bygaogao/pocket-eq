using System.IO;
using System.Linq;
using System.Windows.Controls;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PocketEQ
{
    internal static partial class Tests
    {
        static void ComparisonTests()
        {
            SelectionLayout();
            ComparisonLifetime();
            TrayArtwork();
            var bus = new TestDevices();
            bus.Plug(A, 1);
            var prefs = new Prefs(Path.Combine(temp, "comparisons"));
            prefs.ReducedMotion = true;
            prefs.Recall(A.Key, 3);
            var app = Make(bus, null, prefs);
            var home = app.Main.Panel;
            app.Start(false, false);
            Wait(app);
            Capture(home, "26-First-run");
            Assert(Words(home).Contains("EQ1") && !Words(home).Contains("档位 1") && !Words(home).Contains(A.ShortID),
                "one device and unnamed slots have no duplicate or cryptic identifiers");
            Hit(home,"devices");
            Assert(Words(home).Contains(A.ShortID), "device identity remains available on demand");
            Hit(home,"devices-close");
            prefs.Name(A.Key,1,"人声");
            prefs.Name(A.Key,2,"现场");
            prefs.Name(A.Key,3,"暖声");
            app.Redraw();
            Capture(home, "27-Paper");
            Assert(!Exists(home, "compare") || !Find<Button>(home, "compare").IsEnabled,
                "a previous launch cannot supply a comparison slot");
            Hit(home, "eq2");
            Wait(app);
            Assert(Find<Button>(home, "compare").ToolTip.ToString().Contains("EQ1"),
                "previous slot is identified before comparing");
            Capture(home, "25-Compare");
            string full = "夜晚十二个汉字档位名称长";
            prefs.Name(A.Key,2,full);
            app.Redraw();
            Capture(home,"28-Long-active");
            var title = Ui.Descendants(Find<RadioButton>(home,"eq2")).OfType<TextBlock>().Single(t=>t.Text==full);
            Assert(title.ActualWidth >= title.FontSize * 12 - 1, "active row fits twelve Chinese characters at standard width");
            prefs.Name(A.Key,2,"现场");
            app.Redraw();
            Hit(home, "compare");
            Wait(app);
            Hit(home, "compare");
            Wait(app);
            Assert(bus.Writes.SequenceEqual(new[] { A.Key + ":2", A.Key + ":1", A.Key + ":2" }),
                "compare alternates the two most recently confirmed slots");
            var obsolete = Find<Button>(home, "compare");
            Hit(home, "eq3");
            Assert(!app.Session.CanCompare, "comparison waits for device confirmation");
            Wait(app);
            app.Poll(); Wait(app);
            obsolete.RaiseEvent(new System.Windows.RoutedEventArgs(Button.ClickEvent));
            Wait(app);
            Assert(app.Session.PreviousSlot == 2 && bus.Writes.Count == 4,
                "same readback retains the pair and an obsolete target cannot switch again");
            Hit(home, "compare"); Wait(app);
            Assert(app.Text.Mode == 2 && bus.Writes.Count == 5, "third slot replaces the oldest in the pair");
            bus.LostReply = true;
            Hit(home, "compare"); Wait(app);
            bus.LostReply = false;
            Assert(!app.Session.CanCompare && !Exists(home,"compare") && bus.Writes.Count == 6,
                "no comparison while the result is unknown");
            Hit(home,"retry"); Wait(app);
            Assert(!app.Session.CanCompare && bus.Writes.Count == 6, "recovery reads without rebuilding old comparisons");
            Hit(home,"eq2"); Wait(app);
            bus.Online.Clear();
            app.Poll(); Wait(app);
            bus.Plug(A,1);
            app.Poll(); Wait(app);
            Assert(!app.Session.CanCompare && bus.Writes.Count == 7, "a reconnect to the same interface needs a new pair");
            Hit(home, "eq2"); Wait(app);
            bus.Plug(B,3);
            app.Poll(); Wait(app);
            Hit(home,"devices"); Hit(home,"control-"+B.Key); Wait(app);
            Assert(!Exists(home,"compare") && bus.Writes.Count == 8, "an explicit unit change drops the pair");
            app.Shutdown();
            BypassChoice();
            CompactTargets();
        }

        static void CompactTargets()
        {
            var bus = new TestDevices();
            var app = Make(bus);
            var bar = app.Mini.Bar;
            var menu = app.Tray.Menu;
            app.Start(false,false); Wait(app);
            app.OpenMenu(); Wait(app);
            Assert(!Exists(menu,"tray1") && !Exists(menu,"tray-power") && Exists(menu,"open"),
                "offline tray offers the panel without a wall of unusable slots");
            Capture(menu,"30-Tray-offline");
            Assert(Exists(menu,"tray-tune") && Exists(menu,"tray-share"),"both offline tools accessible from the tray");
            Hit(menu,"tray-tune");
            Assert(app.Tuner.Open && !app.MenuOpen && !app.PanelOpen,"offline tray opens just the requested editor");
            Hit(app.Tuner.Workspace,"tune-close");
            app.OpenMenu(); Wait(app);
            Hit(menu,"tray-share");
            Assert(app.Share.Open && !app.PanelOpen && !app.MenuOpen && bus.Writes.Count==0,
                "opening the share center offline has no device side effects");
            Hit(app.Share.Sheet,"share-close");
            for(int i=1; i<=3; i++) app.Preferences.Name(A.Key,i,"录音室现场长名称"+i);
            bus.Plug(A,2);
            app.Poll(); Wait(app);
            app.OpenMenu(); Wait(app);
            Assert(Exists(menu,"tray-tune") && Exists(menu,"tray-share") && Exists(menu,"tray2"),
                "the local tools stay in the tray when a device connects");
            Hit(menu,"tray-tune");
            Assert(app.Tuner.Open && !app.MenuOpen && !app.PanelOpen && bus.Writes.Count==0,
                "direct editor action needs no panel or slot command");
            Hit(app.Tuner.Workspace,"tune-close");
            app.OpenMenu(); Wait(app);
            Hit(menu,"tray-share");
            Assert(app.Share.Open && !app.MenuOpen && !app.PanelOpen && bus.Writes.Count==0,
                "direct card action leaves confirmed slot untouched");
            Hit(app.Share.Sheet,"share-close");
            bar.WidthLimit=320;
            app.Mini.Draw();
            for(int i=1; i<=3; i++)
            {
                var pill=Find<Button>(bar,"mini"+i);
                var primary=Ui.Descendants(pill).OfType<TextBlock>().First();
                Assert(primary.Text.StartsWith(i.ToString()) || primary.Text.StartsWith("EQ"+i),
                    "visually distinguish common cropped prefixes, slot "+i);
                Assert(pill.ToolTip.ToString().Contains("录音室现场长名称"+i),
                    "keep the full mini label on hover "+i);
            }
            Capture(bar,"31-Mini-long");
            app.Preferences.Name(A.Key,1,"甲");
            app.Preferences.Name(A.Key,2,"甲");
            app.Preferences.Name(A.Key,3,"乙");
            app.Redraw();
            Capture(bar,"32-Mini-duplicate");
            Assert(Words(bar).Contains("1") && Words(bar).Contains("2") && Words(bar).Contains("乙") && bus.Writes.Count==0,
                "duplicate labels cannot make two quick targets identical");
            app.Shutdown();
        }

        static void BypassChoice()
        {
            var bus = new TestDevices();
            bus.Plug(A,3);
            var app = Make(bus);
            var panel = app.Main.Panel;
            var dialog = app.Dialogs.Dialog;
            app.Start(false,false); Wait(app);
            Hit(panel,"power"); Hit(dialog,"off-confirm"); Wait(app);
            Capture(panel, "29-Return");
            Assert(!Exists(panel,"eq1") && Exists(panel,"enable") && !Exists(panel,"compare") &&
                panel.View.Height < 420 && Words(panel).Contains("调低耳放音量"),
                "bypass hides unavailable rows but keeps the level warning and explicit recovery action");
            Hit(panel,"enable-other");
            Assert(Exists(dialog,"enable2") && bus.Writes.SequenceEqual(new[]{A.Key+":0"}),
                "choosing another slot in bypass only opens the picker");
            Hit(dialog,"cancel");
            Assert(bus.Writes.Count == 1 && app.Text.Mode == 0, "cancel remains in bypass");
            Hit(panel,"enable-other"); Hit(dialog,"enable1"); Wait(app);
            Assert(bus.Writes.SequenceEqual(new[]{A.Key+":0",A.Key+":1"}) && !app.Session.CanCompare,
                "enable the requested slot, never the old one on the way");
            app.Shutdown();
        }

        static void TrayArtwork()
        {
            var states = new[] { "normal", "eq1", "eq2", "eq3", "bypass", "pending", "unknown", "offline" };
            var sheet = new DrawingVisual();
            using (var dc = sheet.RenderOpen())
            for (int row=0; row<2; row++)
            {
                string scheme = row == 0 ? "light" : "dark";
                int top = row * 194;
                dc.DrawRectangle(Ui.Solid(row==0?"#F4F4F6":"#1E1E20"),null,new Rect(0,top,768,194));
                for (int i=0; i<states.Length; i++)
                {
                    string name = scheme + "-" + states[i] + ".ico";
                    using (var stream=Asset.Get(name))
                    {
                        var frames = new IconBitmapDecoder(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad).Frames;
                        Assert(new[]{16,20,24,32,40,48,64}.All(n=>frames.Any(f=>f.PixelWidth==n && f.PixelHeight==n)),
                            name+" has all native tray sizes");
                        int y = top+12;
                        foreach(int n in new[]{16,20,24,64})
                        {
                            var frame = frames.First(f=>f.PixelWidth==n);
                            dc.DrawImage(frame,new Rect(96*i+48-n/2,y,n,n));
                            y+=n+14;
                        }
                    }
                }
            }
            var bitmap = new RenderTargetBitmap(768,388,96,96,PixelFormats.Pbgra32);
            bitmap.Render(sheet);
            File.WriteAllBytes(Path.Combine(Asset.Root,"24-Tray-icons.png"),Poster.Encode(bitmap));
        }

        static void ComparisonLifetime()
        {
            var bus = new TestDevices();
            bus.Plug(A,1);
            var session = new DeviceSession(new Controller(bus));
            session.Refresh(); DrainUntil(() => !session.Running);
            int[] observed = { 2, 0, 3, 2, 4, 1, 3 };
            int[] expectedPrevious = { 1, 0, 0, 3, 0, 0, 1 };
            for (int i=0; i<observed.Length; i++)
            {
                bus.Slots[A.Key] = observed[i];
                session.Poll(); DrainUntil(() => !session.Running);
                Assert(session.PreviousSlot == expectedPrevious[i] && session.CanCompare == (expectedPrevious[i] != 0),
                    "a comparison requires consecutive local slots, step " + (i+1));
            }
            session.Stop();
            bus.Slots[A.Key] = 2;
            session.Resume(); DrainUntil(() => !session.Running);
            Assert(!session.CanCompare && bus.Writes.Count == 0,
                "reopening from goodbye cannot compare with the old session");
            session.Stop();
        }
    }
}

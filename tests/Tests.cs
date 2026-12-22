using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Automation;
using System.IO;
using System.Linq;
using System.Text;

namespace PocketEQ
{
    // Tests have a separate entry point. No test accepts a physical USB transport.
    internal sealed class Fake : IDeviceBus
    {
        internal List<Unit> All = new List<Unit>();
        internal string Last;
        internal bool Timeout, Refuse;
        internal int Writes, Current = 1;
        public List<Unit> Enumerate()
        {
            return new List<Unit>(All);
        }

        public int ReadOrSelect(Unit u, Request req)
        {
            if (Timeout)
                throw new TimeoutException();
            if (req != null)
            {
                Writes++;
                Last = u.Key;
                if (!Refuse)
                    Current = req.Destination;
            }

            return Current;
        }
    }

    // Split USB frame tests from presentation tests. Simulate unrelated events and delayed acknowledgements.
    internal sealed class FakeTransport : IEqTransport
    {
        internal Queue<byte[]> Replies = new Queue<byte[]>();
        internal int Active = 1, Writes;
        internal bool NoReply, IgnoreWrite;
        internal int? BadStatus;
        public void Send(byte[] report)
        {
            if (report[3] == 0x20)
            {
                Writes++;
                if (!IgnoreWrite)
                    Active = report[11] == 255 ? 0 : report[11] + 1;
                return;
            }

            if (NoReply)
                return;
            var data = (byte[])report.Clone();
            int value = data[7] == 4 ? (BadStatus ?? (Active == 0 ? 5 : 7)) : Active - 1;
            for (int i = 11; i >= 8; i--)
            {
                data[i] = (byte)value;
                value >>= 8;
            }

            Replies.Enqueue(data);
        }

        public int Receive(byte[] buffer, int timeoutMs)
        {
            if (Replies.Count == 0)
                throw new TimeoutException();
            byte[] next = Replies.Dequeue();
            Array.Copy(next, buffer, next.Length);
            return next.Length;
        }
    }

    internal static partial class Tests
    {
        static int passed;
        static readonly Unit A = new Unit("simulated-A");
        static readonly Unit B = new Unit("simulated-B");
        static string temp;
        static readonly List<string> evidence = new List<string>();
        static void Assert(bool ok, string label)
        {
            if (!ok)
                throw new Exception("FAIL " + label);
            evidence.Add("OK  " + label);
            passed++;
        }

        static void Throws<T>(Action action, string name)
            where T : Exception
        {
            bool caught = false;
            try
            {
                action();
            }
            catch (T)
            {
                caught = true;
            }

            Assert(caught, name);
        }

        static Snapshot At(Unit unit, int i)
        {
            return new Snapshot
            {
                Unit = unit,
                Active = i,
                Found = new List<Unit>
                {
                    unit
                }
            };
        }

        static void Identity()
        {
            Assert(DxIdentity.Supported("DX1 II", 1, 0, 17, 17), "product name");
            Assert(DxIdentity.Supported("TOPPING DX1II", 1, 0, 17, 17), "vendor-prefixed name");
            Assert(!DxIdentity.Supported("DX5 II", 1, 0, 17, 17), "reject DX5 II");
            Assert(!DxIdentity.Supported("E50 II", 1, 0, 17, 17), "reject E50 II");
            Assert(!DxIdentity.Supported("DX1", 1, 0, 17, 17), "reject DX1 first generation");
            Assert(!DxIdentity.Supported("DX1 II", 12, 1, 17, 17), "reject consumer controls");
            Assert(!DxIdentity.Supported("DX1 II", 1, 0, 16, 17), "reject unrecognized input length");
            Assert(!DxIdentity.Supported("DX1 II", 1, 0, 17, 16), "reject unrecognized output length");
            Assert(A.Key == new Unit("SIMULATED-A").Key && A.Key != B.Key, "unit isolation");
            var bus = new Fake();
            var controller = new Controller(bus);
            Assert(!controller.Inspect(null).Connected && bus.Writes == 0, "offline");
            bus.All.Add(A);
            var seen = controller.Inspect(null);
            Assert(seen.Active == 1 && bus.Writes == 0, "no writes on discovery");
            bus.All.Add(B);
            Assert(controller.Inspect(null, new Request(seen, 2)).Choose && bus.Writes == 0, "multiple units require choice");
            var chooseB = controller.Inspect(B.Key);
            Assert(chooseB.Unit == B && bus.Writes == 0, "explicit selection is read-only");
            Assert(controller.Inspect(B.Key, new Request(chooseB, 2)).Active == 2 && bus.Last == B.Key, "command follows selection");
            bus.All.Remove(B);
            Assert(controller.Inspect(B.Key, new Request(chooseB, 1)).Choose && bus.Writes == 1, "do not fall over to a second unit");
            Assert(!controller.Inspect(A.Key, new Request(chooseB, 1)).Connected && bus.Writes == 1, "stale button cancelled");
            Throws<ArgumentOutOfRangeException>(() => new Request(seen, 4), "invalid slot");
            Throws<ArgumentOutOfRangeException>(() => new Request(new Snapshot(), 2), "offline request");
            bus.Timeout = true;
            Assert(!controller.Inspect(null).Connected, "timeout");
            bus.Timeout = false;
            Assert(controller.Inspect(null).Active == 2, "reconnect");
            bus.Refuse = true;
            var stale = controller.Inspect(A.Key, new Request(seen, 1));
            Assert(stale.Active == 2 && stale.Error.Length > 0, "hardware result wins on mismatch");
        }

        static void Protocol()
        {
            Assert(BitConverter.ToString(EqProtocol.Packet(-1)) == "00-22-33-10-01-01-12-04-00-00-00-00-00-00-66-77-00", "enabled query");
            Assert(BitConverter.ToString(EqProtocol.Packet(-2)) == "00-22-33-10-01-01-12-06-00-00-00-00-00-00-66-77-00", "active slot query");
            var reports = new[]
            {
                "FF-FF-FF-FF",
                "00-00-00-00",
                "00-00-00-01",
                "00-00-00-02"
            };
            for (int i = 0; i <= 3; i++)
            {
                var frame = BitConverter.ToString(EqProtocol.Packet(i));
                Assert(frame == "00-22-33-20-01-01-11-0E-" + reports[i] + "-00-00-66-77-00", "select report " + i);
            }

            Throws<ArgumentOutOfRangeException>(() => EqProtocol.Packet(4), "frame upper bound");
            Throws<ArgumentOutOfRangeException>(() => EqProtocol.Packet(-3), "frame lower bound");
            var usb = new FakeTransport();
            usb.Replies.Enqueue(new byte[17]);
            usb.Replies.Enqueue(new byte[11]);
            usb.Replies.Enqueue(EqProtocol.Packet(-2));
            usb.Replies.Enqueue(EqProtocol.Packet(1));
            Assert(EqProtocol.Exchange(usb, null) == 1 && usb.Writes == 0, "ignore other HID frames");
            Assert(EqProtocol.Exchange(usb, new Request(At(A, 1), 1)) == 1 && usb.Writes == 0, "ignore active slot");
            Assert(EqProtocol.Exchange(usb, new Request(At(A, 1), 2)) == 2 && usb.Writes == 1, "EQ2 verified");
            Assert(EqProtocol.Exchange(usb, new Request(At(A, 1), 0)) == 2 && usb.Writes == 1, "cancel stale bypass");
            Assert(EqProtocol.Exchange(usb, new Request(At(A, 2), 0)) == 0 && usb.Writes == 2, "confirmed bypass");
            Assert(EqProtocol.Exchange(usb, new Request(At(A, 0), 3)) == 3 && usb.Writes == 3, "enable and switch");
            usb.IgnoreWrite = true;
            Assert(EqProtocol.Exchange(usb, new Request(At(A, 3), 1)) == 3 && usb.Writes == 4, "only reads retried after missed ack");
            usb.Active = 9;
            Assert(EqProtocol.Exchange(usb, null) == 4, "out of range slot is not a local selection");
            usb.BadStatus = 256;
            Throws<IOException>(() => EqProtocol.Exchange(usb, null), "reject invalid enable field");
            usb.NoReply = true;
            Throws<TimeoutException>(() => EqProtocol.Exchange(usb, new Request(At(A, 1), 2)), "no starting state");
            Assert(usb.Writes == 4, "no blind writes");
        }

        static void Files()
        {
            string light = Asset.Text("Light.skin");
            Throws<FormatException>(() => Skin.Parse("bad", light.Replace("#257BFF", "invalid")), "malformed color");
            Throws<FormatException>(() => Skin.Parse("bad", light.Replace("#257BFF", "#FFFFFF")), "unreadable accent");
            Throws<FormatException>(() => Skin.Parse("bad", light.Replace("Version=1", "Version=3")), "unknown version");
            Throws<FormatException>(() => Skin.Parse("bad", light.Replace("RowHeight=45", "RowHeight=8")), "bad height");
            Throws<FormatException>(() => Skin.Parse("bad", light.Replace("Microsoft YaHei UI", "https://example.invalid")), "no external fonts");
            string path = Path.Combine(temp, "skins");
            Directory.CreateDirectory(path);
            File.WriteAllText(Path.Combine(path, "wrong.skin"), "bad");
            File.WriteAllText(Path.Combine(path, "large.skin"), new string ('x', 8193));
            File.WriteAllText(Path.Combine(path, "custom.skin"), light.Replace("浅色模式", "自定义"));
            int bad;
            var skins = Skin.Load(path, out bad);
            Assert(skins.Count == 3 && bad == 2 && skins[2].Name == "自定义", "invalid skins isolated");
            var prefs = new Prefs(temp);
            Assert(prefs.Name(A.Key, 1) == "" && prefs.Theme == "Light" && !prefs.Mini, "new user defaults");
            prefs.Name(A.Key, 1, "  人声  ");
            prefs.Mini = true;
            prefs.Recall(A.Key, 2);
            Assert(prefs.Save(), "preferences first save");
            var p2 = new Prefs(temp);
            Assert(p2.Name(A.Key, 1) == "人声" && p2.Name(B.Key, 1) == "" && p2.Recall(A.Key) == 2 && p2.Recall(B.Key) == 1 && p2.Mini, "preferences per unit");
            p2.Name(A.Key, 1, "");
            p2.Mini = false;
            Assert(p2.Save() && new Prefs(temp).Name(A.Key, 1) == "", "remove alias");
            var saved = Path.Combine(temp, "preferences.v1");
            Assert(!File.ReadAllText(saved).Contains(A.Path), "raw interface is not stored");
            File.WriteAllText(saved, "theme=custom/gone.skin\nleft=NaN\ntop=Infinity\nx");
            var broken = new Prefs(temp);
            Assert(double.IsNaN(broken.X) && double.IsNaN(broken.Y), "invalid coordinates ignored");
            var view = NewPresenter(broken, new Controller(new Fake()));
            Assert(broken.Theme == "Light", "missing theme fallback");
        }

        static void Shot(Presenter p, string name, double scale = 1)
        {
            var w = p.W;
            var root = (FrameworkElement)w.Content;
            var size = new Size(w.Width, w.Height);
            root.Measure(size);
            root.Arrange(new Rect(size));
            root.UpdateLayout();
            var image = new RenderTargetBitmap((int)Math.Ceiling(w.Width * scale), (int)Math.Ceiling(w.Height * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
            image.Render(root);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(image));
            using (var file = File.Create(Path.Combine(Asset.Root, name + ".png")))
                png.Save(file);
            var list = p.ui.Find<ScrollViewer>("List");
            if (p.ui.Find<Border>("Card").Visibility == Visibility.Visible)
                Assert(list.ScrollableHeight < 1, "fits " + name + " " + list.ScrollableHeight);
            Assert(p.ui.Btn("Hide").ActualWidth > 20 && p.ui.Btn("Device").ActualWidth > 140, "header " + name);
        }

        static void Hit(Button b)
        {
            if (!b.IsEnabled)
                throw new Exception("disabled " + AutomationProperties.GetName(b));
            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }

        static Button GetAction(Panel panel, string name)
        {
            return panel.Children.OfType<Button>().Single(b => AutomationProperties.GetName(b) == name);
        }

        static string Title(Presenter p)
        {
            return p.ui.Find<TextBlock>("Section").Text;
        }

        static void Interface()
        {
            var model = new Controller(new Fake());
            var prefs = new Prefs(Path.Combine(temp, "member"));
            var p = NewPresenter(prefs, model);
            var one = At(A, 1);
            p.Preview(one);
            Shot(p, "FirstRun");
            Assert(AutomationProperties.GetName((Button)p.ui.Rows.Children[0]) == "EQ1 预设 1", "generic names by default");
            Hit(p.ui.Btn("Menu"));
            Hit(GetAction(p.ui.Rows, "档位名称"));
            var editors = p.ui.Rows.Children.OfType<Panel>().SelectMany(x => x.Children.OfType<TextBox>()).ToList();
            Assert(editors.Count == 3, "three name inputs");
            editors[0].Text = "Vocal";
            editors[1].Text = "Live";
            editors[2].Text = "Warm";
            Shot(p, "Names");
            p.Preview(At(B, 2));
            Assert(!GetAction(p.ui.Rows, "保存").IsEnabled, "prevent writing labels to a new unit");
            p.Preview(one);
            Hit(GetAction(p.ui.Rows, "保存"));
            Assert(prefs.Name(A.Key, 1) == "Vocal" && prefs.Name(B.Key, 1) == "", "label UI device isolation");
            Shot(p, "Light");
            p.Preview(At(A, 2));
            Shot(p, "Live");
            p.Preview(At(A, 3));
            Shot(p, "Warm");
            p.Preview(one);
            Shot(p, "Large", 1.5);
            Assert(AutomationProperties.GetItemStatus((Button)p.ui.Rows.Children[0]) == "已选", "selection");
            Assert(p.ui.Find<TextBlock>("Active").Text == "EQ1", "badge");
            Hit(p.ui.Btn("Theme"));
            Hit(GetAction(p.ui.Rows, "深色模式"));
            Shot(p, "Dark");
            Hit(p.ui.Btn("Theme"));
            Hit(GetAction(p.ui.Rows, "鸢尾紫"));
            Shot(p, "Iris");
            Hit(p.ui.Btn("Theme"));
            Hit(GetAction(p.ui.Rows, "浅色模式"));
            Hit(p.ui.Btn("Menu"));
            Hit(GetAction(p.ui.Rows, "迷你模式"));
            Shot(p, "Mini");
            p.Preview(At(A, 2));
            Shot(p, "Mini-Live");
            p.Preview(At(A, 3));
            Shot(p, "Mini-Warm");
            p.Preview(one);
            Assert(p.ui.Compact.Children.Count == 3 && p.ui.Rows.Children.Count == 0 && !p.ui.Btn("Enabled").IsEnabled, "only three compact controls");
            p.Preview(new Snapshot { Error = "请用 USB 数据线连接 DX1 II" });
            Shot(p, "MiniOffline");
            Assert(p.ui.Find<TextBlock>("MiniHint").Visibility == Visibility.Visible, "offline message in mini");
            Hit(p.ui.Btn("Menu"));
            Hit(GetAction(p.ui.Rows, "标准模式"));
            Shot(p, "Offline");
            Assert(!p.ui.Btn("Enabled").IsEnabled && !p.ui.Rows.Children[0].IsEnabled, "offline controls disabled");
            p.Preview(new Snapshot { Found = new List<Unit> { A, B }, Error = "请在上方选择设备" });
            p.Go(Page.Devices);
            Shot(p, "Multiple");
            p.Preview(one);
            Shot(p, "Devices");
            p.Go(Page.Home);
            Hit(p.ui.Btn("Menu"));
            Shot(p, "Menu");
            Hit(GetAction(p.ui.Rows, "关于"));
            Shot(p, "About");
            Hit(p.ui.Btn("Menu"));
            Assert(Title(p) == "菜单", "parent navigation");
            Hit(GetAction(p.ui.Rows, "外观与皮肤"));
            Shot(p, "Skins");
            p.Go(Page.Home);
            Hit(p.ui.Btn("Enabled"));
            Assert(Title(p) == "关闭 PEQ？" && p.Pending == null, "no bypass on first click");
            Shot(p, "Guard");
            p.Preview(At(A, 2));
            Assert(Title(p) == "本地 PEQ（硬件）" && p.Pending == null, "remote cancels bypass");
            Hit(p.ui.Btn("Enabled"));
            var actions = p.ui.Rows.Children.OfType<Panel>().Single();
            Hit(GetAction(actions, "取消"));
            Assert(p.Pending == null, "cancel bypass");
            Hit(p.ui.Btn("Enabled"));
            actions = p.ui.Rows.Children.OfType<Panel>().Single();
            Hit(GetAction(actions, "确认关闭"));
            Assert(p.Pending != null && p.Pending.Destination == 0 && p.Pending.From == 2, "only explicit bypass");
            var remember = NewPresenter(prefs, model);
            remember.Preview(At(A, 0));
            Shot(remember, "Off");
            Hit(remember.ui.Btn("Enabled"));
            Assert(remember.Pending.Destination == 2, "restore last active slot");
            var other = NewPresenter(prefs, model);
            other.Preview(At(A, 4));
            Shot(other, "External");
            Assert(other.ui.Rows.Children.OfType<Button>().All(x => AutomationProperties.GetItemStatus(x) != "已选"), "foreign preset never shown as local");
            prefs.Name(A.Key, 2, "超长中文档位名称测试用例备用听感对比现场版备用");
            p.Preview(At(A, 2));
            Shot(p, "LongName");
            var nameBox = ((DockPanel)((Button)p.ui.Rows.Children[1]).Content).Children.OfType<TextBlock>().Last();
            Assert(nameBox.TextTrimming == TextTrimming.CharacterEllipsis, "long names ellipsize");
        }

        [STAThread]
        public static int Main()
        {
            try
            {
                temp = Path.Combine(Asset.Root, "PocketEQ-Tests-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(temp);
                var app = new Application();
                Identity();
                Protocol();
                Files();
                Interface();
                StartupTests();
                SharingTests();
                CardTests();
                TrayAndShareUI();
                IntegrationTests();
                JpegTests();
                string summary = "PASS " + passed + " checks, no physical USB, Windows startup, clipboard, or browser access";
                evidence.Add(summary);
                File.WriteAllLines(Path.Combine(Asset.Root, "checks.txt"), evidence);
                Console.WriteLine(summary);
                GC.KeepAlive(app);
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                return 1;
            }
            finally
            {
                if (temp != null && Path.GetFileName(temp).StartsWith("PocketEQ-Tests-", StringComparison.Ordinal) && Directory.Exists(temp))
                {
                    foreach (var item in new[]
                    {
                        "skins/wrong.skin",
                        "skins/large.skin",
                        "skins/custom.skin",
                        "preferences.v1",
                        "member/preferences.v1"
                    }

                    )
                    {
                        var file = Path.Combine(temp, item);
                        if (File.Exists(file))
                            File.Delete(file);
                    }

                    foreach (var part in new[]
                    {
                        "skins",
                        "member",
                        ""
                    }

                    )
                    {
                        string dir = Path.Combine(temp, part);
                        if (Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any())
                            Directory.Delete(dir);
                    }
                }
            }
        }
    }
}

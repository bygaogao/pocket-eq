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
            var sleep=new Request(At(A,1),2);
            sleep.Withdraw();
            Assert(EqProtocol.Exchange(usb,sleep)==1 && usb.Writes==0,
                "a gesture withdrawn while the adapter was opening is never sent");
            Assert(EqProtocol.Exchange(usb, new Request(At(A, 1), 2)) == 2 && usb.Writes == 1, "EQ2 verified");
            Assert(EqProtocol.Exchange(usb, new Request(At(A, 1), 0)) == 2 && usb.Writes == 1, "cancel stale bypass");
            Assert(EqProtocol.Exchange(usb, new Request(At(A, 2), 0)) == 0 && usb.Writes == 2, "confirmed bypass");
            Assert(EqProtocol.Exchange(usb, new Request(At(A, 0), 3)) == 3 && usb.Writes == 3, "enable and switch");
            usb.Active = 1;
            Assert(EqProtocol.Exchange(usb, new Request(At(A, 3), 2)) == 1 && usb.Writes == 3, "manual EQ change before a write cancels a stale selection");
            usb.Active = 3;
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
            Assert(prefs.Name(A.Key, 1) == "" && prefs.Theme == "Auto" && !prefs.Mini && prefs.Quiet, "new user defaults");
            Throws<ArgumentOutOfRangeException>(() => prefs.Name(A.Key, 1, new string('长', 13)), "new aliases limited to 12 text elements");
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
            var style = new Theme(broken);
            Assert(broken.Theme == "Sleeve" && style.Name == "Sleeve", "missing theme falls back to light");
            var legacy = Path.Combine(temp,"member");
            var imported = new Prefs(legacy,temp);
            imported.Name(A.Key,1,"安静");
            imported.Quiet = false;
            imported.ReducedMotion = true;
            Assert(imported.Save() && new Prefs(legacy).Name(A.Key,1) == "安静" && new Prefs(temp).Name(A.Key,1) == "",
                "new settings do not overwrite earlier client data");
            Assert(!new Prefs(legacy).Quiet && new Prefs(legacy).ReducedMotion, "startup and motion preferences survive reopen");
        }

        static void Migration()
        {
            string older = Path.Combine(temp,"PocketEQ"), preview = Path.Combine(temp,"BSide");
            var first = new Prefs(older){Theme="Dark",LaunchAtLogin=false,Mini=true,Quiet=false, X=-74, Y=500};
            first.Name(A.Key,1,"原版");
            first.Recall(A.Key,3);
            Assert(first.Save(),"create isolated migration fixture");
            var imported = Prefs.LoadProduct(temp);
            var appearance = new Theme(imported);
            Assert(appearance.Night && imported.Mini && !imported.Quiet && imported.LaunchAtLogin==false && imported.Name(A.Key,1)=="原版" && imported.Recall(A.Key)==3 && double.IsNaN(imported.X),
                "reuse existing preferences without copying obsolete position");
            var beta = new Prefs(preview){Theme="Radio"};
            beta.Name(A.Key,1,"预览版");
            Assert(beta.Save() && Prefs.LoadProduct(temp).Name(A.Key,1)=="预览版","preview takes precedence on first migration");
            imported.Name(A.Key,1,"新版");
            Assert(imported.Save() && Prefs.LoadProduct(temp).Name(A.Key,1)=="新版" &&
                new Prefs(older).Name(A.Key,1)=="原版" && new Prefs(preview).Name(A.Key,1)=="预览版","new settings take precedence without changing older ones");
        }

        [STAThread]
        public static int Main(string[] arguments)
        {
            try
            {
                temp = Path.Combine(Asset.Root, "PocketEQ-Tests-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(temp);
                if (arguments.Length==2 && arguments[0]=="--isolated") return WindowTests(arguments[1]);
                var app = new Application();
                if (arguments.Length==2 && (arguments[0]=="--soak" || arguments[0]=="--idle"))
                    return Soak(int.Parse(arguments[1],System.Globalization.CultureInfo.InvariantCulture),arguments[0]=="--idle");
                if (arguments.Length==2 && arguments[0]=="--verify-export") return CheckPlayerExport(arguments[1]);
                if (arguments.Length==1 && arguments[0]=="--missing-qr") return RunWithoutQr();
                string suite = arguments.Length==2 && arguments[0]=="--suite" ? arguments[1].ToLowerInvariant() : "all";
                if (suite != "all")
                {
                    switch (suite)
                    {
                        case "switch": ShortcutTests(); ComparisonTests(); SessionTests(); break;
                        case "recovery": RecoveryTests(); break;
                        case "layout": LayoutTests(); break;
                        case "share": SharingTests(); ShareWorkflow(); break;
                        case "tuning": TuningTests(); break;
                        case "plot": PlotEditing(); break;
                        case "library": LibraryTests(); break;
                        case "contrast": ContrastTests(); break;
                        case "site": SiteAssets(); break;
                        case "listening": ListeningTests(); break;
                        case "paste": PasteTests(); break;
                        case "viewport": ViewportTests(); break;
                        case "lifetime": LifetimeTests(); break;
                        case "cards": DenseCards(); break;
                        case "language": LanguageTests(); break;
                        case "startup": StartupTests(); break;
                        default: throw new ArgumentException("Unknown suite " + suite);
                    }
                    Console.WriteLine("PASS " + passed + " " + suite + " checks");
                    File.WriteAllLines(Path.Combine(Asset.Root, "checks-" + suite + ".txt"), evidence);
                    return 0;
                }
                foreach (string skin in new[]{ "Base", "Sleeve", "Night", "Radio" })
                {
                    using (var stream = Asset.Get("Theme." + skin + ".xaml"))
                    {
                        var tokens = (ResourceDictionary)System.Windows.Markup.XamlReader.Load(stream);
                        foreach (var key in tokens.Keys) if (tokens[key] == null) throw new Exception("Missing " + key);
                        Assert(tokens.Contains(skin == "Base" ? "Geometry.MarkUpper" : "Brush.SurfaceActive"), "materialize WPF dictionaries " + skin);
                    }
                }
                LocalTypefaces();
                Identity();
                Protocol();
                RecoveryTests();
                SessionTests();
                ComparisonTests();
                ShortcutTests();
                Files();
                Migration();
                LayoutTests();
                StartupTests();
                SharingTests();
                TuningTests();
                LibraryTests();
                ListeningTests();
                CardTests();
                DenseCards();
                ShareWorkflow();
                PasteTests();
                ClientWorkflow();
                EdgeCases();
                SettingsFailures();
                JpegTests();
                ViewportTests(false);
                LanguageTests();
                ContrastTests();
                string summary = "PASS " + passed + " checks, no physical USB, Windows startup, clipboard, or browser access";
                evidence.Add(summary);
                File.WriteAllLines(Path.Combine(Asset.Root, "checks.txt"), evidence);
                Console.WriteLine(summary);
                GC.KeepAlive(app);
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("After " + passed + " assertions: " + (evidence.Count == 0 ? "" : evidence.Last()));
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
                        "PocketEQ/preferences.v1", "BSide/preferences.v1", "ToneDeck/preferences.v1",
                        "member/preferences.v1", "comparisons/preferences.v1", "keys/preferences.v1", "language/preferences.v1",
                        "library/preferences.v1", "selection-layout/preferences.v1",
                        "Personal example/Private filename.txt", "Personal example/Private QR.png", "Personal example/broken.txt",
                        "save-output/preferences.v1", "save-output/preferences.v1.tmp"
                    }

                    )
                    {
                        var file = Path.Combine(temp, item);
                        if (File.Exists(file))
                            File.Delete(file);
                    }

                    foreach (var part in new[]
                    {
                        "skins", "selection-layout", "Personal example", "save-output",
                        "PocketEQ", "BSide", "ToneDeck",
                        "member", "comparisons", "keys", "language", "library",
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

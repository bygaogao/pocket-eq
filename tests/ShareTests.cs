using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PocketEQ
{
    internal sealed class VirtualStartup : IStartupStore
    {
        internal string Value;
        internal int Updates;
        internal bool Deny;
        public string Read()
        {
            return Value;
        }

        public void Write(string cmd)
        {
            if (Deny)
                throw new UnauthorizedAccessException();
            Updates++;
            Value = cmd;
        }

        public void Remove()
        {
            if (Deny)
                throw new UnauthorizedAccessException();
            Updates++;
            Value = null;
        }
    }

    internal sealed class VirtualDesktop : IDesktop
    {
        internal string Opened, Text, SavedExtension;
        internal byte[] SavedFile;
        internal BitmapSource Graphic;
        public void Open(string target)
        {
            Opened = target;
        }

        public Func<PresetSource> Paste()
        {
            return () => new PresetSource("", Text);
        }

        public void Copy(string text)
        {
            Text = text;
        }

        public void CopyPicture(BitmapSource picture)
        {
            Graphic = picture;
        }

        public string Browse()
        {
            return null;
        }

        public bool SaveFile(string name, string extension, byte[] bytes)
        {
            SavedFile = bytes;
            SavedExtension = extension;
            return true;
        }
    }

    internal static partial class Tests
    {
        const string TestExe = @"C:\示例路径\Pocket EQ\PocketEQ.exe";
        const string NameExample = "人声 · Live 03";
        const string CodeExample = "DEMO8X27";
        const string LinkExample = "https://home.toppingaudio.com/peqs/example";
        const string Parameters = "Preamp: -4.0 dB\r\nFilter 1: ON LSC Fc 85 Hz Gain 2.5 dB Q 0.7\r\nFilter 2: ON PK Fc 320 Hz Gain -1.7 dB Q 1\r\nFilter 3: ON PK Fc 2200 Hz Gain 2.4 dB Q 0.9\r\nFilter 4: ON HSC Fc 8800 Hz Gain 1.5 dB Q 0.7\r\n";
        static Presenter NewPresenter(Prefs prefs, Controller model)
        {
            var startup = new Startup(new VirtualStartup(), prefs, TestExe);
            startup.Initialize(false);
            return new Presenter(prefs, model, new VirtualDesktop(), startup);
        }

        static void StartupTests()
        {
            var prefs = new Prefs(temp)
            {
                LaunchAtLogin = null
            };
            var store = new VirtualStartup();
            var startup = new Startup(store, prefs, TestExe);
            startup.Initialize(false);
            Assert(startup.Enabled && store.Value == "\"" + TestExe + "\" --tray", "default register quoted path and quiet switch");
            startup.Initialize(true);
            Assert(store.Updates == 1, "no extra registry writes on sign-in");
            startup.Set(false);
            Assert(store.Value == null && !startup.Enabled && new Prefs(temp).LaunchAtLogin == false, "opt-out persistent");
            new Startup(store, new Prefs(temp), TestExe).Initialize(false);
            Assert(store.Updates == 2, "opt-out respected on restart");
            startup.Set(true);
            var moved = new Startup(store, new Prefs(temp), @"D:\Music Tools\PocketEQ.exe");
            moved.Initialize(false);
            Assert(store.Value == "\"D:\\Music Tools\\PocketEQ.exe\" --tray", "path migration");
            store.Value = null;
            var removed = new Startup(store, new Prefs(temp), TestExe);
            removed.Initialize(false);
            Assert(store.Value == null && !removed.Enabled, "external removal respected");
            store.Value = "\"D:\\Different.exe\" --tray";
            int before = store.Updates;
            moved.Set(false);
            Assert(store.Updates == before && moved.Error != "", "unrelated startup value untouched");
            store.Value = null;
            store.Deny = true;
            moved.Set(true);
            Assert(store.Value == null && moved.Error != "", "failed write is reported");
            Throws<PathTooLongException>(() => Startup.Command(@"D:\" + new string ('a', 255) + @"\PocketEQ.exe"), "Windows Run length");
            Throws<InvalidDataException>(() => Startup.Command("relative.exe"), "invalid executable path");
        }

        static void SharingTests()
        {
            Assert(OfficialShare.Parse(" demo8x27 ").Code == CodeExample, "normalise pasted code");
            Assert(OfficialShare.Parse("HD 示例 分享码： " + CodeExample + "。").Code == CodeExample, "code in surrounding Chinese");
            Assert(OfficialShare.Parse("分享码 " + CodeExample + "\n" + Product.Home).Code == CodeExample, "message round trip");
            Assert(OfficialShare.Parse("Share code: " + CodeExample).Code == CodeExample, "English code label");
            Assert(OfficialShare.Parse(LinkExample).Link == LinkExample, "public link");
            Assert(OfficialShare.Parse(LinkExample + "?shareCode=" + CodeExample).Code == CodeExample, "code on official link");
            foreach (string wrong in new[]
            {
                "",
                "BAD",
                "DEMO8X27 A2C4E6G8",
                "http://home.toppingaudio.com/peqs/a",
                "https://example.org/peqs/a",
                "https://home.toppingaudio.com/profile",
                "https://home.toppingaudio.com/peqs/a?private=1",
                Product.Shares
            }

            )
                Assert(!OfficialShare.Parse(wrong).Valid, "reject unrecognised share format " + wrong);
            var p = PeqFile.Parse(Parameters);
            Assert(p.Preamp == -4 && p.Count == 4 && p.Filters[0].Kind == "LSC", "TOPPING TXT");
            Assert(p.ToText() == PeqFile.Parse(p.ToText()).ToText(), "PEQ lossless canonical roundtrip");
            var curve = p.Curve(800);
            Assert(curve.All(x => !double.IsNaN(x) && !double.IsInfinity(x)), "valid filter response");
            Assert(curve[0] > -2 && curve[0] < -1 && curve[799] > -3.1 && curve[799] < -2 && curve.Max() < 0, "shelf levels and headroom");
            var flat = PeqFile.Parse("Preamp: -2 dB\nFilter 1: ON PK Fc 800 Hz Gain 0 dB Q 0.7");
            Assert(flat.Curve(300).All(x => Math.Abs(x + 2) < 0.00001), "flat curve reference");
            foreach (string invalid in new[]
            {
                "",
                Parameters + Parameters,
                Parameters.Replace("85 Hz", "1 Hz"),
                Parameters.Replace("2.5 dB", "32 dB"),
                Parameters.Replace("0.7", "0.0"),
                Parameters.Replace("ON", "OFF"),
                Parameters.Replace("LSC", "Unknown"),
                Parameters.Replace("4: ON", "11: ON")
            }

            )
                Throws<FormatException>(() => PeqFile.Parse(invalid), "bad PEQ file rejected");
            var draft = new ShareDraft();
            draft.Set(new PresetSource("样例", Parameters));
            Assert(draft.Ready && draft.Name == "样例" && draft.CopyText() == p.ToText(), "direct file-only sharing");
            draft.Set(new PresetSource("", CodeExample));
            Assert(draft.Ready && draft.Peq.Count == 4 && draft.CopyText().Contains(CodeExample), "optional response with code");
            Assert(!FileName.Safe("歌单/现场:01").Contains("/"), "output name");
        }

        static void CardTests()
        {
            var preset = PeqFile.Parse(Parameters);
            foreach (string style in new[]
            {
                "Light",
                "Dark",
                "Iris"
            }

            )
            {
                var skin = style == "Iris" ? Skin.Parse(style, File.ReadAllText(Path.Combine(Asset.Root, "Skins", "Iris.skin"))) : Skin.Parse(style, Asset.Text(style + ".skin"));
                foreach (string action in new[]
                {
                    "Code",
                    "Link",
                    "Curve",
                    "Txt"
                }

                )
                {
                    var entry = OfficialShare.Parse(action == "Link" ? LinkExample : action == "Txt" ? "" : CodeExample);
                    var data = action == "Txt" || action == "Curve" ? preset : null;
                    var pic = new Poster(skin).Render(NameExample, entry, data);
                    string filename = Path.Combine(Asset.Root, "Sample-" + style + "-" + action + ".png");
                    File.WriteAllBytes(filename, Poster.Encode(pic));
                    Assert(pic.PixelWidth == 1200 && (pic.PixelHeight == 672 || pic.PixelHeight == 820), "card size " + action);
                    string raw = ShareImage.ReadFile(filename);
                    Assert(raw == (action == "Link" ? LinkExample : action == "Txt" ? preset.ToText(true) : CodeExample), "QR full roundtrip " + style + " " + action);
                }
            }
        }

        static IEnumerable<Button> Children(Panel panel)
        {
            foreach (UIElement child in panel.Children)
            {
                if (child is Button)
                    yield return (Button)child;
                if (child is Panel)
                    foreach (var b in Children((Panel)child))
                        yield return b;
            }
        }

        static Button Action(Panel panel, string name)
        {
            return Children(panel).Single(b => AutomationProperties.GetName(b) == name);
        }

        static void TrayShot(TrayPanel tray, string name)
        {
            tray.Update();
            var w = tray.View;
            var root = (FrameworkElement)w.Content;
            var size = new Size(w.Width, w.Height);
            root.Measure(size);
            root.Arrange(new Rect(size));
            root.UpdateLayout();
            var bmp = new RenderTargetBitmap((int)w.Width, (int)w.Height, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(root);
            File.WriteAllBytes(Path.Combine(Asset.Root, name + ".png"), Poster.Encode(bmp));
            var items = (Panel)((Border)root).Child;
            Assert(items.DesiredSize.Height <= w.Height - 34, "tray fits " + name);
        }

        static void TrayAndShareUI()
        {
            var prefs = new Prefs(Path.Combine(temp, "member"))
            {
                LaunchAtLogin = null,
                Mini = false,
                Theme = "Light"
            };
            var bus = new Fake();
            var host = new VirtualDesktop();
            var store = new VirtualStartup();
            var boot = new Startup(store, prefs, TestExe);
            boot.Initialize(false);
            var shell = new Presenter(prefs, new Controller(bus), host, boot);
            shell.Preview(At(A, 2));
            var tray = new TrayPanel(shell);
            TrayShot(tray, "Tray");
            shell.Preview(At(A, 1));
            TrayShot(tray, "Tray-Vocal");
            shell.Preview(At(A, 3));
            TrayShot(tray, "Tray-Warm");
            shell.Preview(At(A, 2));
            tray.Update();
            var rows = (Panel)((Border)tray.View.Content).Child;
            Hit(Action(rows, "开机启动"));
            Assert(!boot.Enabled && store.Value == null, "turn off at tray");
            Hit(Action(rows, "开机启动"));
            Assert(boot.Enabled, "turn on at tray");
            Hit(Action(rows, "EQ1 Vocal"));
            Assert(shell.Pending != null && shell.Pending.Destination == 1 && shell.Pending.Key == A.Key, "tray action bound to unit");
            shell.Preview(new Snapshot { Error = "请用 USB 数据线连接 DX1 II" });
            TrayShot(tray, "TrayOffline");
            Assert(!Action(rows, "EQ1 预设 1").IsEnabled, "tray offline");
            shell.Preview(At(B, 3));
            shell.Go(Page.Skins);
            Hit(Action(shell.ui.Rows, "深色模式"));
            TrayShot(tray, "TrayDark");
            shell.Go(Page.Skins);
            Hit(Action(shell.ui.Rows, "浅色模式"));
            var p = new Presenter(prefs, new Controller(bus), host, boot);
            p.Preview(At(A, 1));
            p.ShowStartupPreview();
            Shot(p, "Welcome");
            Hit(Action(p.ui.Rows, "开机启动"));
            Assert(!boot.Enabled, "first launch opt-out");
            Hit(Action(p.ui.Rows, "开机启动"));
            Assert(boot.Enabled, "first launch opt-in");
            Hit(Action(p.ui.Rows, "分享 EQ"));
            Shot(p, "Share");
            Hit(Action(p.ui.Rows, "在 TOPPING Home 发布"));
            Assert(host.Opened == Product.Home, "official publish destination");
            Hit(p.ui.Btn("ContextAction"));
            Assert(host.Opened == Product.Shares, "official personal share list");
            p.ApplyInput(new PresetSource("", CodeExample));
            Shot(p, "ShareCode");
            Hit(Action(p.ui.Rows, "生成分享卡片"));
            Shot(p, "Card");
            Hit(Action(p.ui.Rows, "复制分享文案"));
            Assert(OfficialShare.Parse(host.Text).Code == CodeExample, "clipboard sharing text");
            Hit(Action(p.ui.Rows, "复制图片"));
            Assert(ShareImage.Read(host.Graphic) == CodeExample, "clipboard sharing bitmap");
            Hit(Action(p.ui.Rows, "保存图片"));
            Assert(host.SavedExtension == "png" && host.SavedFile.Length > 1000, "save graphic");
            Hit(p.ui.Btn("Menu"));
            Hit(Action(p.ui.Rows, "清空"));
            p.ApplyInput(new PresetSource(NameExample, Parameters));
            Shot(p, "ShareFile");
            Hit(Action(p.ui.Rows, "生成分享卡片"));
            Shot(p, "ParamCard");
            Hit(Action(p.ui.Rows, "另存 TXT"));
            Assert(host.SavedExtension == "txt" && PeqFile.Parse(Encoding.ASCII.GetString(host.SavedFile)).Count == 4, "file export");
            p.Go(Page.Home);
            Hit(Action(p.ui.Rows, "导入分享"));
            Shot(p, "Receive");
            p.ApplyInput(new PresetSource("", CodeExample));
            Shot(p, "ReceiveCode");
            Hit(Action(p.ui.Rows, "复制分享码并打开官网"));
            Assert(host.Opened == Product.Home && host.Text == CodeExample, "copy code to official import");
            p.ApplyInput(new PresetSource("", LinkExample));
            Hit(Action(p.ui.Rows, "打开官方分享"));
            Assert(host.Opened == LinkExample, "direct official link");
            p.ApplyInput(PresetSource.Load(Path.Combine(Asset.Root, "Sample-Light-Txt.png")));
            Hit(Action(p.ui.Rows, "预览 EQ 参数"));
            Hit(Action(p.ui.Rows, "复制参数"));
            Assert(PeqFile.Parse(host.Text).Count == 4, "receive QR into file");
            Assert(bus.Writes == 0 && p.Pending == null, "share actions cannot initiate USB write");
        }
    }
}

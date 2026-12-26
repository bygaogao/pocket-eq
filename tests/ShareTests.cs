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
        internal string Opened, Text, SavedExtension, ChosenFile;
        internal string[] ChosenFiles;
        internal bool DenySave;
        internal byte[] Player;
        internal bool DenyPlayer;
        public void Listen(ListeningPage page)
        {
            if (DenyPlayer) throw new IOException();
            Player=page.Render();
        }
        internal byte[] SavedFile;
        internal bool DenyOpen, DenyPaste, CancelSave;
        internal BitmapSource Graphic;
        public void Open(string target)
        {
            if (DenyOpen) throw new IOException();
            Opened = target;
        }

        public Func<PresetSource> Paste()
        {
            if (DenyPaste) throw new IOException("Clipboard unavailable");
            string snapshot = Text;
            return () => new PresetSource("", snapshot);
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
            return ChosenFile;
        }

        public string[] BrowseSet() { return ChosenFiles; }

        public bool SaveFile(string name, string extension, byte[] bytes)
        {
            if (DenySave) throw new IOException();
            if (CancelSave) return false;
            SavedFile = bytes;
            SavedExtension = extension;
            return true;
        }
    }

    internal static partial class Tests
    {
        const string TestExe = @"C:\示例路径\音色盘\ToneDeck.exe";
        const string NameExample = "人声 · Live 03";
        const string CodeExample = "DEMO8X27";
        const string LinkExample = "https://home.toppingaudio.com/peqs/example";
        const string Parameters = "Preamp: -4.0 dB\r\nFilter 1: ON LSC Fc 85 Hz Gain 2.5 dB Q 0.7\r\nFilter 2: ON PK Fc 320 Hz Gain -1.7 dB Q 1\r\nFilter 3: ON PK Fc 2200 Hz Gain 2.4 dB Q 0.9\r\nFilter 4: ON HSC Fc 8800 Hz Gain 1.5 dB Q 0.7\r\n";
        static void StartupTests()
        {
            Assert(Product.Name == "音色盘 · ToneDeck" && Product.Title.StartsWith(Product.Name),"new product metadata and window title");
            var oldLogin = new VirtualStartup { Value = "\"C:\\Apps\\PocketEQ.exe\" --tray" };
            var previous = new Prefs(temp) { LaunchAtLogin = true };
            var migrated = new Startup(oldLogin, previous, TestExe);
            migrated.Refresh();
            Assert(migrated.Enabled && oldLogin.Updates==0 && oldLogin.Value.Contains("PocketEQ.exe"),
                "checking an existing installation must not redirect its login entry");
            var buttons=new Presenter(previous,new Controller(new TestDevices()),new VirtualDesktop(),migrated);
            buttons.Start(false,false); Wait(buttons);
            Hit(buttons.Main.Panel,"settings");
            Assert(Exists(buttons.Main.Panel,"startup-here") && !Exists(buttons.Main.Panel,"quiet") && oldLogin.Updates==0,
                "settings distinguish another startup target before editing");
            Capture(buttons.Main.Panel,"76-Choose-startup");
            Hit(buttons.Main.Panel,"startup-here");
            Assert(oldLogin.Value==Startup.Command(TestExe) && oldLogin.Updates==1,
                "explicitly move an owned login registration instead of starting twice");
            Assert(!Exists(buttons.Main.Panel,"startup-here") && Exists(buttons.Main.Panel,"quiet"),
                "a verified migration enables the quiet sign-in preference");
            buttons.Shutdown();
            var prefs = new Prefs(temp)
            {
                LaunchAtLogin = null
            };
            var store = new VirtualStartup();
            var startup = new Startup(store, prefs, TestExe);
            startup.Refresh();
            Assert(!startup.Enabled && store.Updates==0 && store.Value==null, "first launch performs no startup writes");
            startup.Set(true);
            Assert(startup.Enabled && store.Value == "\"" + TestExe + "\" --tray", "opt in registers a quoted path and quiet switch");
            startup.Refresh();
            Assert(store.Updates == 1, "no extra registry writes on sign-in");
            startup.Set(false);
            Assert(store.Value == null && !startup.Enabled && new Prefs(temp).LaunchAtLogin == false, "opt-out persistent");
            new Startup(store, new Prefs(temp), TestExe).Refresh();
            Assert(store.Updates == 2, "opt-out respected on restart");
            startup.Set(true);
            var moved = new Startup(store, new Prefs(temp), @"D:\Music Tools\ToneDeck.exe");
            moved.Refresh();
            Assert(store.Value==Startup.Command(TestExe),"a trial copy leaves another active ToneDeck path alone");
            moved.Set(true);
            Assert(store.Value == "\"D:\\Music Tools\\ToneDeck.exe\" --tray", "path migration");
            store.Value = null;
            var removed = new Startup(store, new Prefs(temp), TestExe);
            removed.Refresh();
            Assert(store.Value == null && !removed.Enabled, "external removal respected");
            store.Value = "\"D:\\Different.exe\" --tray";
            int before = store.Updates;
            moved.Set(false);
            Assert(store.Updates == before && moved.Error != "", "unrelated startup value untouched");
            store.Value = null;
            store.Deny = true;
            moved.Set(true);
            Assert(store.Value == null && moved.Error != "" && !moved.Enabled, "failed write reflects current registration");
            Throws<PathTooLongException>(() => Startup.Command(@"D:\" + new string ('a', 255) + @"\ToneDeck.exe"), "Windows Run length");
            Throws<InvalidDataException>(() => Startup.Command("relative.exe"), "invalid executable path");
        }

        static void SharingTests()
        {
            Assert(OfficialShare.Parse(" 7k3m-9qxa ").Code == "7K3M9QXA", "illustrated hyphenated code");
            Assert(OfficialShare.Parse("分享码：7K3M-9QXA。").Code == "7K3M9QXA", "hyphenated code in a message");
            Assert(!OfficialShare.Parse("分享码：7K3M9QXA 另一个 DEMO-1234").Valid, "reject ambiguous codes across formats");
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
            var draft = new ShareData(new PresetSource("样例", Parameters));
            Assert(draft.IsPreset && draft.Name == "样例" && draft.Raw == p.ToText(), "direct file-only sharing");
            var official = new ShareData(new PresetSource("",CodeExample));
            Assert(!official.IsPreset && official.Raw == CodeExample, "official shares never infer filters");
            Throws<FormatException>(() => new ShareData(new PresetSource("误选",CodeExample), true), "a TXT file cannot silently become an official code");
            Assert(FileName.Safe("现场") == "音色盘-现场" && !FileName.Safe("歌单/现场:01").Contains("/"), "output name");
            foreach (string prefix in new[] { "音色盘-", "B面-", "Pocket EQ - " })
                Assert(new ShareData(new PresetSource(prefix+"现场-卡片",Parameters)).Name=="现场","brand-safe re-import "+prefix);
            Assert(new ShareData(new PresetSource("收藏 Pocket EQ - 现场",Parameters)).Name=="收藏 Pocket EQ - 现场","keep brand-like text inside a title");
            Assert(PeqFile.Parse("\uFEFF\r\n"+Parameters+"\r\n").ToText()==p.ToText(),"BOM and CRLF import");
            string full="Preamp: -4.0 dB\n";
            for (int i=1;i<=10;i++) full+="Filter "+i+": "+(i==2?"OFF":"ON")+" PK Fc "+(i*130)+" Hz Gain -1.0 dB Q 0.8001\n";
            var ten=PeqFile.Parse(full);
            Assert(ten.Filters.Count==10 && ten.Count==9 && ten.ToText()==PeqFile.Parse(ten.ToText(true)).ToText(),"ten bands include non-default disabled filters");
        }

        static void CardTests()
        {
            var style = new Theme(new Prefs(temp));
            foreach (string kind in new[]{"Code","Link","Txt","Long"})
            {
                var entry=OfficialShare.Parse(kind=="Code"?CodeExample:kind=="Link"?LinkExample:"");
                var active=entry.Valid ? null : PeqFile.Parse(Parameters);
                string expected = kind=="Link" ? LinkExample : kind=="Code" ? CodeExample : active.ToText(true);
                byte[] first=null;
                foreach (string theme in new[]{"Sleeve","Night","Radio"})
                {
                    style.Apply(new Prefs(temp){ Theme=theme });
                    var graphic = new Poster(style.Common).Render(kind=="Long"?"中文长标题正在测试长字换行与长文件名":"现场","低频更有劲，空气感打开",entry,active);
                    string file=Path.Combine(Asset.Root,"Sample-"+theme+"-"+kind+".png");
                    byte[] data=Poster.Encode(graphic);
                    File.WriteAllBytes(file,data);
                    Assert(graphic.PixelWidth==1200 && graphic.PixelHeight==760,"1200 x 760 "+theme+" "+kind);
                    Assert(ShareImage.ReadFile(file)==expected,"QR readback "+theme+" "+kind);
                    if (first==null) first=data;
                    else Assert(first.SequenceEqual(data),"one fixed paper card palette across themes "+theme+" "+kind);
                }
            }
            var officialOnly=OfficialShare.Parse(CodeExample);
            var poster = new Poster(style.Common);
            Assert(Poster.Encode(poster.Render("","",officialOnly,PeqFile.Parse(Parameters))).SequenceEqual(
                Poster.Encode(poster.Render("","",officialOnly,null))),"an official QR cannot include a stale curve");
            Throws<FormatException>(()=>ShareImage.Read(null),"null image");
            Throws<FormatException>(()=>PresetSource.Load("example.gif"),"unknown file type");
        }
    }
}

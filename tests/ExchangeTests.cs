using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

namespace PocketEQ
{
    internal static partial class Tests
    {
        static void ShareWorkflow()
        {
            var desktop=new VirtualDesktop();
            var bus=new TestDevices();
            bus.Plug(A,1);
            var app=Make(bus,desktop);
            app.Start(false,false);
            Wait(app);
            Capture(app.Main.Panel,"00-Plain-panel");
            Hit(app.Main.Panel,"share");
            var share=app.Share;
            var sheet=share.Sheet;
            Capture(sheet,"40-Send");
            Assert(share.Open && !Exists(sheet,"save-png"),"no invented preset without TXT");
            Hit(sheet,"home-export");
            Assert(desktop.Opened==Product.Home,"explicit link to TOPPING export page");
            desktop.Opened=null;
            desktop.Text=Parameters;
            Hit(sheet,"paste-file"); Wait(app);
            Find<TextBox>(sheet,"title").Text="现场";
            Find<TextBox>(sheet,"note").Text="低频更有劲，空气感打开";
            Assert(!Find<Button>(sheet,"save-png").IsEnabled,"old preview cannot be saved while typing");
            DrainUntil(()=>Find<Button>(sheet,"save-png").IsEnabled);
            Capture(sheet,"41-File");
            Hit(sheet,"copy-card");
            Assert(PeqFile.Parse(ShareImage.Read(desktop.Graphic)).ToText()==PeqFile.Parse(Parameters).ToText(),"copied bitmap restores exact filters");
            Hit(sheet,"save-png");
            Assert(desktop.SavedExtension=="png" && desktop.SavedFile.Length>10000,"store local PNG");
            string file=Path.Combine(Asset.Root,"音色盘-现场-卡片.png");
            File.WriteAllBytes(file,desktop.SavedFile);
            Hit(sheet,"send-save-txt");
            Assert(desktop.SavedExtension=="txt" && Encoding.ASCII.GetString(desktop.SavedFile)==PeqFile.Parse(Parameters).ToText(),"send raw TXT as fallback");
            Hit(sheet,"chat");
            Capture(sheet,"42-Chat");
            Hit(sheet,"simulate");Wait(app);
            Assert(share.Page==SharePage.Receive && desktop.Opened==null && Exists(sheet,"save-txt"),
                "chat copy is tested locally and the filters recovered");
            share.FileInput(Path.Combine(Asset.Root,"00-Plain-panel.png"));
            Wait(app);
            Assert(!Exists(sheet,"save-txt") && Words(sheet).Contains("原图") && Words(sheet).Contains("TXT"),"no stale actions on unrecognized content");
            Capture(sheet,"43-Recover");
            Find<TextBox>(sheet,"receive-input").Text=Parameters;
            Hit(sheet,"decode"); Wait(app);
            Capture(sheet,"44-Result");
            Assert(Words(sheet).Contains("4 段已启用") && Words(sheet).Contains("未写入耳放"),"read-only result has table and write status");
            var name=Find<TextBlock>(sheet,"received-name");
            var state=Find<TextBlock>(sheet,"received-state");
            double nameY=name.TranslatePoint(new Point(0,name.ActualHeight/2),sheet.Body).Y;
            double stateY=state.TranslatePoint(new Point(0,state.ActualHeight/2),sheet.Body).Y;
            Assert(Math.Abs(nameY-stateY)<1.1 && (string)name.ToolTip==name.Text,
                "full-size card preview keeps its name and neutral device status on one line");
            Assert(Exists(sheet,"received-plot") && !Words(sheet).Contains("632") && Exists(sheet,"all-bands"),
                "received parameters have an independent chart; placeholder values do not crowd the preview");
            Hit(sheet,"all-bands");
            Assert(Words(sheet).Contains("632") && Words(sheet).Contains("PK 关"),
                "all ten original positions are still available for review");
            Hit(sheet,"all-bands");
            Hit(sheet,"copy-txt");
            Assert(desktop.Text==PeqFile.Parse(Parameters).ToText(),"copy canonical TXT");
            Hit(sheet,"save-txt");
            Assert(desktop.SavedExtension=="txt" && PeqFile.Parse(Encoding.ASCII.GetString(desktop.SavedFile)).Count==4,"receive saves valid TXT");
            Hit(sheet,"instructions");
            Assert(Words(sheet).Contains("导入滤波器配置") && Words(sheet).IndexOf("备份",StringComparison.Ordinal)>=0 &&
                Words(sheet).IndexOf("备份",StringComparison.Ordinal)<Words(sheet).IndexOf("导入滤波器配置",StringComparison.Ordinal),
                "back up the destination before file import, even when the website applies it immediately");
            Hit(sheet,"another");share.FileInput(file);Wait(app);
            Assert(Words(sheet).Contains("现场") && Exists(sheet,"save-txt"),"receive saved original card");
            Hit(sheet,"send-tab");Hit(sheet,"send-official");
            foreach (var code in new[] { "PREAMP01", "Filter 分享码 ABCD-1234" })
            {
                Find<TextBox>(sheet,"official-input").Text=code;
                DrainUntil(()=>Find<Button>(sheet,"save-png").IsEnabled);
                Hit(sheet,"copy-card");
                string decoded = ShareImage.Read(desktop.Graphic);
                var parsed = new ShareData(new PresetSource("",decoded));
                Assert(!parsed.IsPreset && parsed.Raw==(code=="PREAMP01" ? code : "ABCD1234"),"official code is never interpreted as a PEQ header "+code);
            }
            Find<TextBox>(sheet,"official-input").Text="7K3M-9QXA";
            DrainUntil(()=>Find<Button>(sheet,"save-png").IsEnabled);
            Capture(sheet,"45-Code");
            Hit(sheet,"copy-ref");
            Assert(desktop.Text=="7K3M9QXA","copies eight characters for import");
            Hit(sheet,"copy-card");
            Assert(ShareImage.Read(desktop.Graphic)=="7K3M9QXA","official payload never embeds old filters");
            Find<TextBox>(sheet,"official-input").Text=new string('X',4097);
            Assert(!Find<Button>(sheet,"save-png").IsEnabled && Words(sheet).Contains("过长"), "overlong reference disables save and explains why");
            Find<TextBox>(sheet,"official-input").Text="https://other.example/peq/demo";
            Assert(!Find<Button>(sheet,"save-png").IsEnabled && !Find<Button>(sheet,"copy-card").IsEnabled,"bad link invalidates existing preview");
            Find<TextBox>(sheet,"official-input").Text=LinkExample;
            DrainUntil(()=>Find<Button>(sheet,"save-png").IsEnabled);
            Capture(sheet,"46-Link");
            Hit(sheet,"copy-card");
            Assert(ShareImage.Read(desktop.Graphic)==LinkExample,"official link card");
            Find<TextBox>(sheet,"official-input").Text="";
            Assert(!Find<Button>(sheet,"save-png").IsEnabled && Find<Image>(sheet,"preview").Source==null, "clear input discards preview");
            Hit(sheet,"receive-tab");
            if (Exists(sheet,"another")) Hit(sheet,"another");
            desktop.Text="PREAMP01";
            Hit(sheet,"paste"); Wait(app);
            Assert(Words(sheet).Contains("PREA-MP01") && !Exists(sheet,"save-txt"),"incoming PREAMP code stays a code");
            Hit(sheet,"another");
            desktop.Text=CodeExample;
            Hit(sheet,"paste"); Wait(app);
            Assert(!Exists(sheet,"save-txt") && desktop.Opened==null && Words(sheet).Contains("DEMO-8X27"),"receive code has no curve or automatic browser");
            Capture(sheet,"47-ReceivedCode");
            Hit(sheet,"open-reference");
            Assert(desktop.Opened==Product.Home && desktop.Text==CodeExample,"copy then explicitly launch only official destination");
            Hit(sheet,"another");
            desktop.Text=LinkExample;
            Hit(sheet,"paste"); Wait(app);
            Hit(sheet,"open-reference");
            Assert(desktop.Opened==LinkExample,"public link opens after explicit action");
            Hit(sheet,"another");
            desktop.Text=Parameters;
            Hit(sheet,"paste");
            Hit(sheet,"send-tab");
            Assert(share.Page==SharePage.File && !share.Loading,"changing tabs invalidates stale import");
            Hit(sheet,"share-close");
            Assert(!share.Open && bus.Writes.Count==0 && app.Session.CanPower,"full share flow has no device writes");
            app.Shutdown();
        }
    }
}

using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Text.RegularExpressions;

namespace PocketEQ
{
    internal static partial class Tests
    {
        static void EnglishView(Surface view,string name)
        {
            Capture(view,name);
            string copy=Words(view)+" | "+view.View.Title+" | "+
                string.Join(" | ",Ui.Descendants(view.Body).Select(e=>AutomationProperties.GetName(e)));
            copy=copy.Replace(Product.ShortName,"").Replace(Product.Author,"").Replace("中文","");
            var match=Regex.Match(copy,@"[^|]*[\u4e00-\u9fff][^|]*");
            Assert(!match.Success,name+" localized labels including automation: "+match.Value.Trim());
        }

        static void LanguageTests()
        {
            FirstLanguage();
            string root=Path.Combine(temp,"language");
            var bus=new TestDevices();
            bus.Plug(A,1);
            var desk=new VirtualDesktop();
            var prefs=new Prefs(root){ Theme="Sleeve",ReducedMotion=true };
            var app=Make(bus,desk,prefs);
            var home=app.Main.Panel;
            app.Start(false,false); Wait(app);
            Assert(Words(home).Contains("均衡"),"explicit Chinese preferences use Chinese controls");
            Hit(home,"settings");
            Assert(Exists(home,"language") && Words(home).Contains("English"),"language switch is discoverable in settings");
            Hit(home,"language");
            Assert(app.Windows.All(window=>window.View.Language.IetfLanguageTag.Equals("en-US",StringComparison.OrdinalIgnoreCase)),
                "all window roots announce the active reading language");
            Assert(Words(home).Contains("Settings") && Words(home).Contains("中文") &&
                File.ReadAllLines(Path.Combine(root,"preferences.v1")).Contains("language=en"),
                "apply and remember English without restarting");
            EnglishView(home,"60-Settings-en");
            Hit(home,"guide");
            Assert(desk.Opened==Path.Combine(Asset.Root,"Guide.en.txt"),"open English help through the local guide action");
            desk.Opened=null;
            Hit(home,"keyboard"); EnglishView(home,"61-Keys-en"); Hit(home,"keyboard-back");
            Hit(home,"back");
            EnglishView(home,"62-Panel-en");
            app.Hide();
            Hit(app.Mini.Bar,"mini2");
            Assert(app.ToastOpen && app.Session.Pending!=null,"switch from mini bar when panel is hidden");
            EnglishView(app.Toast.Toast,"62-Pending-en");
            Wait(app);
            EnglishView(app.Toast.Toast,"62-Result-en");
            app.Show(); Wait(app);
            EnglishView(home,"63-Switched-en");
            Assert(app.Text.Tooltip.Contains("EQ2") && bus.Writes.Count==1,"localized feedback still depends on real state");
            Hit(home,"edit2");
            EnglishView(app.Dialogs.Dialog,"64-Name-en");
            Find<TextBox>(app.Dialogs.Dialog,"alias").Text="设置";
            Hit(app.Dialogs.Dialog,"save");
            Assert(Words(home).Contains("设置") && prefs.Name(A.Key,2)=="设置","user names are never treated as translatable copy");
            Hit(home,"edit2"); Find<TextBox>(app.Dialogs.Dialog,"alias").Text="Live";
            Hit(app.Dialogs.Dialog,"save");
            Hit(home,"power");
            EnglishView(app.Dialogs.Dialog,"65-Guard-en");
            Assert(Words(app.Dialogs.Dialog).ToLowerInvariant().Contains("volume"),"English volume warning before bypass");
            Hit(app.Dialogs.Dialog,"keep");
            Hit(home,"devices"); EnglishView(home,"66-Devices-en"); Hit(home,"devices-close");
            app.OpenMenu(); Wait(app); EnglishView(app.Tray.Menu,"67-Menu-en");
            app.DismissMenu(); app.Show(); Wait(app);
            EnglishView(app.Mini.Bar,"68-Bar-en");
            Hit(home,"tune");
            var tuner=app.Tuner.Workspace;
            EnglishView(tuner,"69-New-en");
            Hit(tuner,"tune-examples"); Wait(app);
            EnglishView(tuner,"69-Library-en");
            Hit(tuner,"compare-Vocal");
            EnglishView(tuner,"69-Compare-en");
            Hit(tuner,"tune-examples"); Wait(app); Hit(tuner,"example-Live");
            Find<TextBox>(tuner,"tune-gain").Text="3";
            EnglishView(tuner,"70-Tuner-en");
            Hit(tuner,"tune-card");
            var sheet=app.Share.Sheet;
            EnglishView(sheet,"71-Card-en");
            Hit(sheet,"copy-card");
            File.WriteAllBytes(Path.Combine(Asset.Root,"71-Print-en.png"),Poster.Encode(desk.Graphic));
            var value=PeqFile.Parse(ShareImage.Read(desk.Graphic));
            Assert(value.Filters[0].Gain==3,"numbers and file vocabulary remain invariant in English");
            Assert(FileName.Safe("Live-Card")=="ToneDeck-Live-Card" &&
                new ShareData(new PresetSource("ToneDeck-Live-Card",Parameters)).Name=="Live",
                "English export and import share a stable file name");
            Hit(sheet,"receive-tab");
            desk.Text=Parameters;
            Hit(sheet,"paste"); Wait(app);
            EnglishView(sheet,"72-Receive-en");
            Hit(sheet,"instructions"); EnglishView(sheet,"73-Steps-en");
            Hit(sheet,"another"); desk.Text=CodeExample;
            Hit(sheet,"paste"); Wait(app);
            EnglishView(sheet,"74-Code-en");
            Hit(sheet,"share-close"); Hit(tuner,"tune-close");
            bus.Online.Clear(); app.Poll(); Wait(app);
            EnglishView(home,"75-Offline-en");
            app.Shutdown();
            var again=Make(bus,desk,new Prefs(root));
            again.Start(false,false); Wait(again);
            home=again.Main.Panel;
            Hit(home,"settings");
            Assert(Words(home).Contains("Settings"),"language survives a new process preferences read");
            Hit(home,"language"); Hit(home,"back");
            Assert(again.Windows.All(window=>window.View.Language.IetfLanguageTag.Equals("zh-CN",StringComparison.OrdinalIgnoreCase)),
                "reading language returns to Chinese");
            Assert(new ShareData(new PresetSource("ToneDeck-Live-Card",Parameters)).Name=="Live",
                "English exports can be read back after reverting to Chinese");
            Assert(Words(home).Contains("耳放") && bus.Writes.Count==1 && desk.Opened==null,
                "switch back with no device actions or browser calls");
            again.Shutdown();
        }

        static void FirstLanguage()
        {
            string root=Path.Combine(temp,"first-language");
            string path=Path.Combine(root,Product.Brand,"preferences.v1");
            var thread=System.Threading.Thread.CurrentThread;
            var initial=thread.CurrentUICulture;
            try
            {
                foreach(string culture in new[]{"zh-CN","zh-TW","en-US","en-GB","de-DE","ja-JP"})
                {
                    thread.CurrentUICulture=CultureInfo.GetCultureInfo(culture);
                    Assert(Prefs.LoadProduct(root).English==!culture.StartsWith("zh-",StringComparison.Ordinal),
                        "new installation chooses a supported language for "+culture);
                }
                Assert(!Directory.Exists(root),"language detection never writes a preference");
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path,"theme=Night\r\n");
                Assert(!Prefs.LoadProduct(root).English,"existing Chinese-only installs remain in Chinese");
                var explicitChoice=Prefs.LoadProduct(root);
                explicitChoice.English=true;
                Assert(explicitChoice.Save(),"test the explicit English choice");
                thread.CurrentUICulture=CultureInfo.GetCultureInfo("zh-CN");
                Assert(Prefs.LoadProduct(root).English,"saved choice wins over system language");
            }
            finally
            {
                thread.CurrentUICulture=initial;
                if (File.Exists(path)) File.Delete(path);
                foreach(string name in new[]{Path.GetDirectoryName(path),root})
                    if(Directory.Exists(name) && !Directory.EnumerateFileSystemEntries(name).Any()) Directory.Delete(name);
            }
        }
    }
}

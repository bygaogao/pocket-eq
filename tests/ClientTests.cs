using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PocketEQ
{
    internal static partial class Tests
    {
        static T Find<T>(Surface view, string id) where T : FrameworkElement
        {
            var matches = Ui.Descendants(view.Body).OfType<T>().Where(x => Ui.Id(x)==id).ToList();
            if (matches.Count!=1) throw new Exception(view.View.Title+" expected one "+id+", got "+matches.Count);
            return matches[0];
        }

        static bool Exists(Surface view, string id)
        {
            return Ui.Descendants(view.Body).Any(n => Ui.Id(n)==id);
        }

        static string Words(Surface view)
        {
            return string.Join(" | ", Ui.Descendants(view.Body).OfType<TextBlock>()
                .Where(t => t.Visibility!=Visibility.Collapsed).Select(t=>t.Text));
        }

        static void Hit(Surface view, string id)
        {
            var b = Find<ButtonBase>(view,id);
            if (!b.IsEnabled) throw new Exception("Cannot click disabled "+id+" on "+view.View.Title);
            b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        }

        static void Capture(Surface surface,string name,double scale=1)
        {
            surface.Fit();
            var w=surface.View;
            var pixels = new RenderTargetBitmap((int)Math.Ceiling(w.Width*scale),(int)Math.Ceiling(w.Height*scale),96*scale,96*scale,PixelFormats.Pbgra32);
            var frame=(FrameworkElement)w.Content;
            pixels.Render(frame);
            File.WriteAllBytes(Path.Combine(Asset.Root,name+".png"),Poster.Encode(pixels));
            string visible=Words(surface);
            Assert(!visible.Contains("隶属") && !visible.Contains("Pocket EQ") && !visible.Contains("B面") && !visible.Contains("B-SIDE"),"current brand "+name);
            Assert(!visible.Contains("听两句") && !visible.Contains("FM 87.6") && !visible.Contains("本机备注") &&
                !visible.Contains("不抢焦点") && !visible.Contains("不会登录"),"concise UI "+name);
            if (surface.Kind == SurfaceKind.Panel)
                Assert(visible.Contains("音色盘 | ToneDeck"),"two-line product signature "+name);
            Assert(!w.IsVisible && !w.ShowInTaskbar && !w.ShowActivated,"offscreen window "+name);
            Assert(w.Height<=surface.HeightLimit+16.5 && w.Width<=surface.WidthLimit+16.5,"within viewport "+name);
        }

        static Presenter Make(TestDevices bus,VirtualDesktop desktop = null,Prefs prefs = null)
        {
            prefs = prefs ?? new Prefs(Path.Combine(temp,"member")){ Theme="Auto",ReducedMotion=true,Mini=false,LaunchAtLogin=null,Quiet=true };
            var boot = new Startup(new VirtualStartup(),prefs,TestExe);
            boot.Refresh();
            var client = new Presenter(prefs,new Controller(bus),desktop ?? new VirtualDesktop(),boot);
            return client;
        }

        static void Wait(Presenter app)
        {
            DrainUntil(() => !app.Session.Running && !app.Share.Loading && !app.Tuner.Loading);
        }

        static void SettingsFailures()
        {
            var bus = new TestDevices();
            bus.Plug(A,3);
            var blocked = Path.Combine(temp,"preferences.v1");
            Assert(File.Exists(blocked),"failure fixture is an ordinary test file");
            var prefs = new Prefs(blocked);
            var desktop = new VirtualDesktop { DenyOpen=true };
            var client = Make(bus,desktop,prefs);
            var panel = client.Main.Panel;
            client.Start(false,false); Wait(client);
            Hit(panel,"eq1");Wait(client);
            Assert(AutomationProperties.GetItemStatus(Find<RadioButton>(panel,"eq1"))=="已生效" &&
                Words(panel).Contains("未保存"),"settings failure cannot obscure readback");
            Hit(panel,"settings");
            Assert(Words(panel).Contains("未保存"),"preference failure visible in settings");
            Hit(panel,"guide");
            Assert(Words(panel).Contains("无法打开"),"open failure appears on the active settings page");
            Hit(panel,"back");Hit(panel,"power");Hit(client.Dialogs.Dialog,"off-confirm");Wait(client);
            Assert(Words(panel).Contains("调低耳放音量") && Words(panel).Contains("未保存"),"settings error never replaces the bypass warning");
            client.Shutdown();
        }

        static void EdgeCases()
        {
            var bus=new TestDevices();
            bus.Plug(A,2);
            var prefs=new Prefs(Path.Combine(temp,"member"));
            var app=Make(bus,null,prefs);
            var home=app.Main.Panel;
            var dialog=app.Dialogs.Dialog;
            app.Start(false,false);Wait(app);
            Assert(prefs.HasRecall(A.Key) && prefs.Recall(A.Key)==2,"remember confirmed local slot");
            home.HeightLimit=360;
            bus.Slots[A.Key]=4;
            app.Poll();Wait(app);
            Assert(app.Text.Icon=="normal" && Words(home).Contains("外部配置") && !Words(home).Contains("EQ4") && !prefs.HasRecall(A.Key),
                "external preset supersedes stale recall in a compact panel");
            Capture(home,"21-External");
            Hit(home,"power");
            Assert(Words(dialog).Contains("无法恢复"),"warning before leaving an external preset");
            Hit(dialog,"off-confirm");Wait(app);
            Assert(!new Prefs(Path.Combine(temp,"member")).HasRecall(A.Key),"external state survives restart in bypass");
            Hit(home,"enable");
            Assert(app.Modal && dialog.InitialFocus=="cancel" && bus.Writes.Count==1,"no guess on re-enable");
            Capture(dialog,"22-Enable");
            Hit(dialog,"cancel");
            Assert(!app.Modal && bus.Writes.Count==1 && app.Text.Mode==0,"cancel stays in bypass");
            Hit(home,"enable");
            bus.Slots[A.Key]=3;app.Poll();Wait(app);
            Assert(!app.Modal && bus.Writes.Count==1 && app.Text.Mode==3,"remote change cancels pending enable choice");
            bus.Slots[A.Key]=4;app.Poll();Wait(app);
            bus.Slots[A.Key]=0;app.Poll();Wait(app);
            Hit(home,"enable"); Hit(dialog,"enable2");Wait(app);
            Assert(bus.Writes.SequenceEqual(new[]{ A.Key+":0",A.Key+":2" }) && app.Text.Mode==2,"only explicit local slot is enabled");
            bus.LostReply=true;
            Hit(home,"eq1");Wait(app);
            var toggle=Find<ToggleButton>(home,"power");
            Assert(toggle.IsChecked==null && AutomationProperties.GetItemStatus(toggle)=="状态未知" && !toggle.IsEnabled,
                "indeterminate power matches the screen reader state");
            app.Shutdown();
        }

        static void ClientWorkflow()
        {
            var bus = new TestDevices();
            var app = Make(bus);
            var home = app.Main.Panel;
            var dialog = app.Dialogs.Dialog;
            var menu = app.Tray.Menu;
            var bar = app.Mini.Bar;
            app.Preferences.Mini = true;
            app.Start(true,false);
            Wait(app);
            Assert(!app.PanelOpen && !app.BarOpen && !app.MenuOpen && bus.Writes.Count==0,"quiet start only in tray");
            app.OpenMenu();
            Wait(app);
            Assert(Words(menu).Contains("在桌面显示小条"),"tray action reflects actually hidden widget after quiet login");
            Hit(menu,"tray-bar");
            Assert(app.BarOpen && app.Preferences.Mini,"restore remembered bar on demand");
            app.OpenMenu(); Wait(app); Hit(menu,"tray-bar");
            app.Show();
            Wait(app);
            Capture(home,"01-Offline");
            Assert(Words(home).Contains("耳放未连接") && !Exists(home,"eq1") && !Exists(home,"power") &&
                Words(home).Contains("调音台") && Words(home).Contains("分享中心"),
                "offline footer exposes local tools by name and omits unavailable hardware controls");
            app.Preferences.Name(A.Key,1,"人声");
            app.Preferences.Name(A.Key,2,"现场");
            app.Preferences.Name(A.Key,3,"暖声");
            bus.Plug(A,1);
            app.Poll(); Wait(app);
            Capture(home,"02-Connected");
            var stableHeight=home.View.Height;
            Assert(app.Session.Current.Active==1 && bus.Writes.Count==0 && Find<RadioButton>(home,"eq1").IsChecked==true,"insert observes current slot");
            Hit(home,"eq2");
            Assert(!Find<RadioButton>(home,"eq2").IsEnabled && Find<RadioButton>(home,"eq2").IsChecked==false && !Words(home).Contains("正在使用"),"pending selection not acknowledged optimistically");
            Assert(app.Text.Icon == "pending" && Words(home).Contains("等待确认") && !Find<ToggleButton>(home,"power").IsEnabled,"wait indicated on panel and icon");
            Capture(home,"03-Pending");
            Assert(Math.Abs(stableHeight-home.View.Height)<0.1,"panel holds position while switching");
            Wait(app);
            Capture(home,"03-Confirmed");
            Assert(Math.Abs(stableHeight-home.View.Height)<0.1,"readback does not push the panel or its targets");
            Assert(Find<RadioButton>(home,"eq2").IsChecked==true &&
                AutomationProperties.GetItemStatus(Find<RadioButton>(home,"eq2"))=="已生效","slot 2 read back");
            Hit(home,"eq1"); Wait(app);
            Assert(bus.Writes.SequenceEqual(new[]{A.Key+":2",A.Key+":1"}),"one click per comparison");
            Hit(home,"eq1");
            Assert(bus.Writes.Count==2 && !app.Session.Running,"clicking current slot is a no-op");
            Hit(home,"hide");
            Assert(!app.PanelOpen && !app.Stopped,"collapse keeps session");
            app.OpenMenu(); Wait(app);
            Capture(menu,"04-Tray");
            Hit(menu,"tray-bar");
            Assert(app.BarOpen && !app.MenuOpen && !app.PanelOpen,"enable separate desktop bar from tray");
            Capture(bar,"05-Bar");
            var originalWidth=bar.View.Width;
            Hit(bar,"mini2");
            Capture(bar,"06-Bar-Pending");
            Capture(app.Toast.Toast,"07-Toast");
            Assert(app.ToastOpen && originalWidth==bar.View.Width && !app.PanelOpen,"pending bar preserves hit targets and announces without opening panel");
            Wait(app);
            Assert(!app.PanelOpen && app.Text.Mode==2 && app.ToastOpen && bus.Writes.Count==3,"one-click background switch");
            app.OpenMenu(); Wait(app);
            Hit(menu,"tray1"); Wait(app);
            Assert(bus.Writes.Count==4 && !app.MenuOpen && app.Text.Mode==1 && !app.PanelOpen,"tray opens then selects in two clicks");
            app.Show(); Wait(app);
            Hit(home,"power");
            Assert(app.Dialogs.Kind==DialogKind.Off && dialog.InitialFocus=="keep" && Find<Button>(dialog,"keep").IsDefault,"off guard defaults to safe action");
            Assert(Words(dialog).Contains("音量可能突然变大") && Words(dialog).Contains("调低耳放音量") && Words(dialog).Contains("摘下耳机"),"volume warning visible");
            Capture(dialog,"08-Guard");
            Hit(dialog,"keep"); Wait(app);
            Assert(app.Text.Mode==1 && bus.Writes.Count==4,"cancel leaves PEQ and mode alone");
            Hit(home,"power");
            bus.Slots[A.Key]=3;
            app.Poll(); Wait(app);
            Assert(!app.Modal && app.Text.Mode==3 && bus.Writes.Count==4,"external change revokes off consent");
            app.OpenMenu(); Wait(app); Hit(menu,"tray-power");
            Assert(app.Dialogs.Kind==DialogKind.Off && bus.Writes.Count==4,"tray uses the same confirmation");
            Hit(dialog,"off-confirm"); Wait(app);
            Assert(app.Text.Icon=="bypass" && bus.Writes.Last()==A.Key+":0" && Words(bar).Contains("直通") && !Exists(bar,"mini1"),"bypass replaces quick slots");
            app.Show(); Wait(app);
            Capture(home,"09-Bypass");
            Assert(!Exists(home,"eq2") && !Find<ToggleButton>(home,"power").IsChecked.Value,"off removes ordinary selection");
            Hit(home,"enable"); Wait(app);
            Assert(app.Text.Mode==3 && bus.Writes.Last()==A.Key+":3","restore last known mode for A");
            Hit(home,"edit2");
            var alias=Find<TextBox>(dialog,"alias");
            alias.Text=new string('长',13);
            Assert(!Find<Button>(dialog,"save").IsEnabled && Words(dialog).Contains("13 / 12"),"explicit 12-character limit");
            alias.Text="电影院";
            Capture(dialog,"10-Name");
            Hit(dialog,"save");
            Assert(app.Preferences.Name(A.Key,2)=="电影院" && app.Preferences.Name(B.Key,2)=="" && bus.Writes.Count==6,"rename local to one interface");
            Hit(home,"settings");
            Assert(Words(home).Contains("不愧是高高") && Words(home).Contains("@bygaogao"),"author credit");
            Assert(!app.Boot.Enabled && !Exists(home,"quiet"),"a fresh install starts without a login registration");
            Hit(home,"autostart");
            Hit(home,"quiet");
            Assert(!app.Preferences.Quiet,"tray-only launch toggle");
            Hit(home,"autostart");
            Assert(!app.Boot.Enabled && app.Preferences.LaunchAtLogin==false && !Exists(home,"quiet"),
                "login opt-out hides the dependent tray preference");
            Hit(home,"theme-Night");
            Assert(app.Appearance.Night && app.Main.InSettings,"theme changes without leaving settings");
            Capture(home,"11-Settings");
            Find<Expander>(home,"extra-skins").IsExpanded = true;
            Capture(home,"11-Settings-expanded");
            Find<Expander>(home,"extra-skins").IsExpanded = false;
            Hit(home,"back");
            Capture(home,"11-Night");
            Hit(home,"settings");
            Hit(home,"theme-Radio");
            Capture(home,"12-Radio-Settings");
            Hit(home,"back");
            Capture(home,"12-Radio");
            Assert(app.Appearance.Radio && !app.Main.InSettings && !Words(home).Contains("FM 87.6"),"radio theme without decorative copy");
            Hit(home,"settings");Hit(home,"theme-Sleeve");Hit(home,"back");
            bus.LostReply = true;
            Hit(home,"eq1"); Wait(app);
            Capture(home,"13-Unknown");
            Assert(app.Text.Icon=="unknown" && Words(home).Contains("不会自动重发") && !Find<RadioButton>(home,"eq1").IsEnabled,"unknown state is visible and locked");
            bus.LostReply=false;
            Hit(home,"retry"); Wait(app);
            Assert(app.Text.Mode==1 && bus.Writes.Count==7,"unknown reread never writes");
            bus.Override=3;
            Hit(home,"eq2"); Wait(app);
            Assert(app.Text.Mode==3 && Words(home).Contains("没有重发") && bus.Writes.Count==8,"mismatch explains readback without guessing its cause");
            Capture(home,"14-Different");
            bus.Override=-1;
            bus.LostReply=true;
            bus.OnSelect=()=> {bus.Online.Clear();bus.Plug(B,2);};
            Hit(home,"eq1");Wait(app);
            Capture(home,"15-Recovery");
            Assert(Words(home).Contains("没有把这条指令转给") && app.Session.Key==A.Key && !Find<ToggleButton>(home,"power").IsEnabled,"swap is explicit");
            Hit(home,"wait"); Wait(app);
            Capture(home,"16-Wait");
            Assert(app.Session.Key==A.Key && !app.Session.CanPower,"can wait for original device");
            Hit(home,"devices");
            Capture(home,"17-Selection");
            Hit(home,"control-"+B.Key); Wait(app);
            Assert(app.Session.Key==B.Key && app.Text.Mode==2 && bus.Writes.Count==9 && !Words(home).Contains("电影院"),"switch control reads B without copying aliases or commands");
            bus.LostReply=false;bus.OnSelect=null;bus.Busy=true;
            app.Poll();Wait(app);
            Capture(home,"18-Busy");
            Assert(Words(home).Contains("被占用") && !app.Session.CanSelect,"busy device blocks controls");
            bus.Busy=false;
            Hit(home,"retry");Wait(app);
            Assert(app.Text.Mode==2 && bus.Writes.Count==9,"retry after busy only reads");
            Hit(home,"eq3");
            Hit(home,"settings");
            Assert(!Find<Button>(home,"quit").IsEnabled && !Find<Button>(menu,"tray-quit").IsEnabled,"in-flight operation cannot be abandoned by UI exit");
            Wait(app);
            Hit(home,"quit");
            Assert(Find<Button>(dialog,"cancel").IsDefault && dialog.InitialFocus=="cancel","exit default is cancel");
            Capture(dialog,"19-Quit");
            Hit(dialog,"cancel");
            Assert(!app.Modal && app.PanelOpen,"cancel exit stays open");
            Hit(home,"quit");Hit(dialog,"quit-confirm");
            Capture(dialog,"20-Goodbye");
            Assert(app.Exiting && !app.MenuOpen && !app.PanelOpen && !app.BarOpen && !app.Session.CanPower && Words(dialog).Contains("手动打开"),"goodbye removes controls and respects opt-out");
            Hit(dialog,"reopen");Wait(app);
            Assert(app.PanelOpen && app.Session.CanPower && bus.Writes.Count==10,"explicit reopen refreshes without a write");
            app.Shutdown();
            Assert(app.Stopped && !app.Session.CanPower,"real shutdown stops controller");
        }
    }
}

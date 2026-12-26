using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Threading;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using Forms=System.Windows.Forms;
using Pixel=System.Drawing.Point;

namespace PocketEQ
{
    internal sealed class VirtualTray : ITrayIcon
    {
        public event Action Left,Right,Attached;
        public event Action<bool> RefreshStyle;
        public event Action<bool> SystemSleep;
        internal string State,Tip;
        internal bool Visible;
        public void Update(string state,string tip,bool visible) { State=state;Tip=tip;Visible=visible; }
        public Pixel Anchor() { var work=Forms.Screen.PrimaryScreen.WorkingArea;return new Pixel(work.Right-30,work.Bottom); }
        public void RestoreFocus() { }
        public void Dispose() { Visible=false; }
        internal void Toggle() { Left(); }
        internal void Menu() { Right(); }
        internal void ChangeDevice() { Attached(); }
        internal void ChangeScreen() { RefreshStyle(false); }
        internal void Sleep(bool sleeping) { SystemSleep(sleeping); }
    }

    internal static partial class Tests
    {
        [DllImport("user32.dll")] static extern IntPtr GetThreadDesktop(int tid);
        [DllImport("kernel32.dll")] static extern int GetCurrentThreadId();
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetUserObjectInformationW(IntPtr obj,int info,StringBuilder text,int length,out int required);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessageW(IntPtr window,int message,IntPtr w,IntPtr l);
        [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int GetStyle(IntPtr w, int id);

        static void Pulse()
        {
            Dispatcher.CurrentDispatcher.Invoke(new Action(()=>{}),DispatcherPriority.ApplicationIdle);
        }

        static T Pattern<T>(Surface surface,string id,PatternInterface pattern)
        {
            var element = Find<ButtonBase>(surface,id);
            return (T)UIElementAutomationPeer.CreatePeerForElement(element).GetPattern(pattern);
        }

        static void KeyStroke(Surface window,Key key)
        {
            var args=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(window.View),Environment.TickCount,key) {
                RoutedEvent=Keyboard.PreviewKeyDownEvent };
            window.View.RaiseEvent(args);
            Pulse();
        }

        static void OpeningFocus()
        {
            var bus=new TestDevices();
            bus.Plug(A,2);
            var desktop=new VirtualDesktop { Text=Parameters };
            var app=Make(bus,desktop);
            var panel=app.Main.Panel;
            var sheet=app.Share.Sheet;
            using (var shell=new WindowsShell(app,w=>{},new VirtualTray()))
            {
                app.Start(false,false); Wait(app); Pulse();
                string first=panel.FocusId;
                string stage="visible="+panel.View.IsVisible+", active="+panel.View.IsActive+
                    ", focusSlot="+app.Main.FocusSlot+", modifiers="+Keyboard.Modifiers+
                    ", enabled="+Find<RadioButton>(panel,"eq3").IsEnabled;
                KeyStroke(panel,Key.Down);
                string afterArrow=panel.FocusId;
                stage+=" afterArrow active="+panel.View.IsActive+", focusSlot="+app.Main.FocusSlot;
                KeyStroke(panel,Key.F2);
                Assert(app.Dialogs.Kind==DialogKind.Rename && app.Dialogs.Dialog.FocusId=="alias" &&
                    Words(app.Dialogs.Dialog).Contains("EQ3") && bus.Writes.Count==0,
                    "F2 renames the focused slot without switching"+
                    " / "+stage+", first="+first+", arrow="+afterArrow+", dialog="+app.Dialogs.Kind+
                    ", popupFocus="+app.Dialogs.Dialog.FocusId+", writes="+bus.Writes.Count);
                KeyStroke(app.Dialogs.Dialog,Key.Escape);
                Assert(panel.FocusId=="eq3","return from editing to the focused slot");
                bus.Plug(B,1);
                app.Poll(); Wait(app); Pulse();
                Hit(panel,"devices"); Hit(panel,"control-"+B.Key); Wait(app); Pulse();
                string changed=panel.FocusId;
                Hit(panel,"share"); Pulse();
                Hit(sheet,"paste-file"); Wait(app); Pulse();
                var memo=Find<TextBox>(sheet,"note");
                memo.Focus();
                memo.Text="测试一段正在编辑的备注";
                memo.Select(3,2);
                app.SystemChanged(); Pulse();
                var refreshed=Find<TextBox>(sheet,"note");
                var current=sheet.FocusId+"@"+refreshed.SelectionStart+"+"+refreshed.SelectionLength;
                Assert(first=="eq2" && afterArrow=="eq3" && changed=="eq1" && current=="note@3+2" && bus.Writes.Count==0,
                    "native focus on first read, arrow, device change, editing after style update: "+first+", "+afterArrow+", "+changed+", "+current+" / "+stage);
                app.CloseShare();
                panel.Focus("settings");
                app.Session.Refresh(); Wait(app); Pulse();
                Assert(panel.FocusId=="settings","a read never steals an intentional settings focus");
                KeyStroke(panel,Key.Back); Wait(app); Pulse();
                Assert(bus.Writes.Count==0, "backspace never guesses a prior slot on a new device");
                KeyStroke(panel,Key.D3); Wait(app); Pulse();
                KeyStroke(panel,Key.Back); Wait(app); Pulse();
                Assert(app.Text.Mode==1 && bus.Writes.SequenceEqual(new[]{B.Key+":3",B.Key+":1"}),
                    "backspace compares the last two confirmed EQs only on the selected unit");
                Hit(panel,"settings"); Pulse();
                KeyStroke(panel,Key.Back); Wait(app); Pulse();
                Assert(app.Main.InSettings && bus.Writes.Count==2, "settings never handle comparison shortcuts");
                Hit(panel,"back"); Hit(panel,"edit2"); Pulse();
                KeyStroke(app.Dialogs.Dialog,Key.Back); Wait(app); Pulse();
                Assert(app.Dialogs.Kind==DialogKind.Rename && bus.Writes.Count==2, "backspace in a name is editing only");
                app.CancelDialog();
                Hit(panel,"settings"); Pulse();
                Hit(panel,"keyboard"); Pulse();
                Assert(Words(panel).Contains("退格") && Words(panel).Contains("全局快捷键") && panel.FocusId=="keyboard-back",
                    "keyboard settings describe local keys and open with Back focused");
                KeyStroke(panel,Key.Escape);
                Assert(app.Main.InSettings && panel.FocusId=="keyboard", "return to the keyboard row, not the main panel");
                KeyStroke(panel,Key.Escape);
                Assert(!app.Main.InSettings && panel.FocusId=="settings","second Esc closes settings");
                Hit(panel,"tune"); Pulse();
                var tuning=app.Tuner.Workspace;
                Assert(tuning.View.IsActive && tuning.FocusId=="tune-open" && !panel.View.IsEnabled,
                    "the local editor receives focus and modal ownership");
                Hit(tuning,"tune-paste"); Wait(app); Pulse();
                tuning.Focus("tune-band-1");
                KeyStroke(Find<Button>(tuning,"tune-band-1"),tuning,Key.Down);
                Assert(tuning.FocusId=="tune-band-2" && Find<TextBox>(tuning,"tune-hz").Text=="320",
                    "keyboard navigation chooses a filter for editing");
                var gain=Find<TextBox>(tuning,"tune-gain");
                gain.Focus(); gain.Text="-2.375"; gain.Select(2,3);
                app.SystemChanged(); Pulse();
                gain=Find<TextBox>(tuning,"tune-gain");
                Assert(gain.IsKeyboardFocused && gain.SelectionStart==2 && gain.SelectionLength==3 && gain.Text=="-2.375",
                    "theme change keeps the numeric value, cursor and selection");
                gain.Text="-";
                app.SystemChanged(); Pulse();
                Assert(Find<TextBox>(tuning,"tune-gain").Text=="-" && !Find<Button>(tuning,"tune-save").IsEnabled,
                    "invalid edit cannot become exportable on refresh");
                KeyStroke(tuning,Key.Escape);
                Assert(app.Tuner.Open && Find<TextBox>(tuning,"tune-gain").Text=="-2.375", "Esc cancels a partial number before closing");
                var curve=Find<ResponsePlot>(tuning,"tune-curve");
                var pin=curve.Marker(2);
                Assert(curve.Focus() && curve.BeginAdjustment(pin,false),"focus a plotted point in the active editor");
                curve.AdjustTo(pin+new Vector(75,-16));
                Assert(Find<TextBox>(tuning,"tune-hz").Text!="320","dragging the marker updates the numeric frequency");
                KeyStroke(tuning,Key.Escape);
                Assert(app.Tuner.Open && !curve.Adjusting && Find<TextBox>(tuning,"tune-hz").Text=="320" &&
                    Find<TextBox>(tuning,"tune-gain").Text=="-2.375","Esc during a drag restores both parameters and keeps the workspace open");
                Hit(tuning,"tune-examples"); Wait(app); Pulse();
                Hit(tuning,"library-set"); Pulse();
                Assert(tuning.View.IsActive && tuning.FocusId=="set-browse","start an empty listening set at the file choice");
                Hit(tuning,"set-draft"); Pulse();
                Assert(tuning.FocusId=="set-title-1","the first new listening title receives the keyboard");
                var caption=Find<TextBox>(tuning,"set-title-1");
                caption.Text="听一听";
                caption.Select(1,2);
                app.Tuner.Draw(true); Pulse();
                Assert(tuning.FocusId=="set-title-1" && Find<TextBox>(tuning,"set-title-1").SelectedText=="一听",
                    "redrawing a listening set retains the cursor and selection");
                KeyStroke(tuning,Key.Escape);
                Assert(tuning.FocusId=="library-set","Esc returns to the library action");
                KeyStroke(tuning,Key.Escape);
                Assert(tuning.FocusId=="tune-examples" && Find<TextBox>(tuning,"tune-gain").Text=="-2.375",
                    "leaving the set restores the unchanged editor");
                Hit(tuning,"tune-card"); Pulse();
                Assert(sheet.View.IsActive && !tuning.View.IsVisible,"card owns the active window");
                KeyStroke(sheet,Key.Escape);
                Assert(tuning.View.IsActive && tuning.FocusId=="tune-card", "card closes to its invoking tuning button");
                KeyStroke(tuning,Key.Escape);
                Assert(panel.View.IsActive && panel.FocusId=="tune" && bus.Writes.Count==2,
                    "editor closes to the home panel without a device write");
                app.Shutdown();
            }
            foreach (var s in app.Windows) if (s.View.IsVisible) s.View.Close();
        }

        static void KeyStroke(FrameworkElement target,Surface window,Key key)
        {
            var args=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(window.View),Environment.TickCount,key) {
                RoutedEvent=Keyboard.PreviewKeyDownEvent };
            target.RaiseEvent(args);
            Pulse();
        }

        [DllImport("user32.dll", CharSet=CharSet.Unicode)]
        static extern int RegisterWindowMessage(string message);

        static void IconTests()
        {
            int inserts=0,edits=0,removes=0,clicked=0,menus=0,hotplug=0;
            NotificationIcon.IconData recent=new NotificationIcon.IconData();
            NotificationIcon.SimulatedShell=(message,data)=>{
                recent=data;
                if(message==0)inserts++;
                if(message==1)edits++;
                if(message==2)removes++;
                return true;
            };
            using (var icon=new NotificationIcon())
            {
                icon.Left+=()=>clicked++;
                icon.Right+=()=>menus++;
                icon.Attached+=()=>hotplug++;
                foreach(string state in new[]{"normal","eq1","eq2","eq3","bypass","pending","unknown","offline"})
                {
                    icon.Update(state,"音色盘 · "+state,true);
                    Assert(recent.icon!=IntPtr.Zero && recent.tip=="音色盘 · "+state && recent.size==(IntPtr.Size==8?976:956),
                        "icon data and native handle "+state+" bytes="+recent.size);
                }
                Assert(inserts==1 && edits==7 && recent.version==4,"register once then update the same icon");
                var host = new KeyHost();
                icon.SimulatedShortcuts = host;
                int keyDigit=0;
                using (var keys=new Shortcuts(icon))
                {
                    keys.Command+=d=>keyDigit=d;
                    Assert(keys.Apply(ShortcutScheme.CtrlAlt),"install a key group on the isolated message sink");
                    int id=host.Keys.Single(p=>p.Value==3*256+50).Key;
                    SendMessageW(recent.window,0x0312,new IntPtr(id),new IntPtr((50<<16)+3));
                    Pulse();
                    Assert(keyDigit==2,"registered message ID and virtual key dispatch the corresponding digit");
                    keys.Pause();
                    keyDigit=0;
                    SendMessageW(recent.window,0x0312,new IntPtr(id),new IntPtr((50<<16)+3));
                    Pulse();
                    Assert(host.Keys.Count==0 && keyDigit==0,"late message after unregister is ignored");
                }
                SendMessageW(recent.window,(int)recent.callback,IntPtr.Zero,new IntPtr(0x10400));
                SendMessageW(recent.window,(int)recent.callback,IntPtr.Zero,new IntPtr(0x10401));
                SendMessageW(recent.window,(int)recent.callback,IntPtr.Zero,new IntPtr(0x1007b));
                Pulse();
                Assert(clicked==2 && menus==1,"v4 pointer, keyboard and context menu messages");
                SendMessageW(recent.window,RegisterWindowMessage("TaskbarCreated"),IntPtr.Zero,IntPtr.Zero);
                Pulse();
                Assert(inserts==2,"Explorer restart re-registers the tray icon");
                SendMessageW(recent.window,0x219,IntPtr.Zero,IntPtr.Zero);
                SendMessageW(recent.window,0x219,IntPtr.Zero,IntPtr.Zero);
                DrainUntil(()=>hotplug>0);
                Assert(hotplug==1,"USB event burst coalesced");
                var powers=new System.Collections.Generic.List<bool>();
                icon.SystemSleep+=value=>powers.Add(value);
                foreach(int code in new[]{4,18,7,10}) SendMessageW(recent.window,0x218,new IntPtr(code),IntPtr.Zero);
                Pulse();
                Assert(powers.SequenceEqual(new[]{true,false}), "suspend and automatic resume delivered once, duplicate interactive resume ignored");
                icon.Update("normal","",false);
                Assert(removes==1,"tray registration removed on exit");
            }
            NotificationIcon.SimulatedShell=null;
        }

        static int WindowTests(string desktopId)
        {
            string report = null;
            try
            {
                var name = new StringBuilder(1024);
                int len;
                if (!desktopId.StartsWith("ToneDeckQA",StringComparison.Ordinal) || desktopId.Length != "ToneDeckQA".Length + 32 ||
                    !GetUserObjectInformationW(GetThreadDesktop(GetCurrentThreadId()),2,name,2048,out len) || name.ToString()!=desktopId)
                    throw new InvalidOperationException("Window tests require a private desktop created by Test-Windows.ps1");
                report=Path.Combine(Asset.Root,"windows-"+desktopId+".txt");
                Assert(true,"on a disposable desktop, isolated from the input desktop");
                var wpf=new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
                IconTests();
                OpeningFocus();
                var edit=new TextBox {Text="test",CaretIndex=4};
                var document=new Window { Width=460,Height=240,Title="ToneDeck QA editor",Content=edit };
                document.Show();
                document.Activate();
                edit.Focus();
                Pulse();
                var bus = new TestDevices();
                bus.Plug(A,1);
                var app=Make(bus);
                var tray=new VirtualTray();
                var home=app.Main.Panel;
                var bar=app.Mini.Bar;
                var dialog=app.Dialogs.Dialog;
                var menu=app.Tray.Menu;
                var share=app.Share.Sheet;
                Window owner=null;
                using (var shell=new WindowsShell(app,value=>owner=value,tray))
                {
                    app.Start(true,false);
                    Wait(app); Pulse();
                    Assert(tray.Visible && tray.State=="eq1" && tray.Tip.Contains("EQ1") && !app.Windows.Any(w=>w.View.IsVisible),
                        "quiet launch identifies the confirmed EQ in the tray without a popup");
                    tray.Toggle();
                    Wait(app); Pulse();
                    Assert(home.View.IsVisible && home.View.IsActive,"tray left opens a native WPF flyout");
                    Assert(home.FocusId=="eq1","focus starts on confirmed EQ1, actual "+home.FocusId);
                    KeyStroke(home,Key.Down);
                    Assert(home.FocusId=="eq2" && bus.Writes.Count==0,"arrow navigation moves focus without writing, actual "+home.FocusId+" modifiers="+Keyboard.Modifiers);
                    KeyStroke(home,Key.Enter);Wait(app);Pulse();
                    Assert(app.Text.Mode==2 && bus.Writes.Count==1,"Enter selects only the focused row");
                    Assert(tray.State=="eq2" && tray.Tip.Contains("EQ2"), "icon and tooltip follow the actual readback");
                    Assert(home.FocusId=="eq2","keyboard stays on target after confirmation, actual "+home.FocusId);
                    KeyStroke(home,Key.D1);Wait(app);Pulse();
                    Assert(app.Text.Mode==1 && bus.Writes.Count==2,"panel number key switches once");
                    Hit(home,"power");Pulse();
                    Assert(dialog.View.IsActive && dialog.FocusId=="keep" && !home.View.IsEnabled,"off dialog traps focus on keep, actual "+dialog.FocusId);
                    KeyStroke(dialog,Key.Escape);
                    Assert(!dialog.View.IsVisible && home.FocusId=="power" && app.Text.Mode==1,"Esc cancels and restores power focus");
                    Hit(home,"settings");Pulse();
                    Assert(home.FocusId=="back","settings opens at Back");
                    Hit(home,"rename2");Pulse();
                    var alias=Find<TextBox>(dialog,"alias");
                    Assert(alias.IsKeyboardFocused && alias.SelectionLength==alias.Text.Length,"rename focuses and selects its current text");
                    alias.Text="测试";
                    Hit(dialog,"save");Pulse();
                    Assert(Words(home).Contains("测试"),"renaming updates live settings");
                    KeyStroke(home,Key.Escape);
                    Assert(!app.Main.InSettings && home.FocusId=="settings","Esc from Settings goes back and restores focus");
                    Hit(home,"share"); Pulse();
                    Assert(share.View.IsActive && !home.View.IsEnabled && owner==share.View,"share is the active file-dialog owner");
                    Hit(share,"receive-tab"); Pulse();
                    Assert(share.View.IsVisible && Find<TextBox>(share,"receive-input").IsVisible,"native share sheet resizes for receiving");
                    Hit(share,"send-tab"); Pulse();
                    Assert(share.View.IsActive && Find<Button>(share,"choose-txt").IsVisible,"return to compact send sheet");
                    KeyStroke(share,Key.Escape);
                    Assert(home.View.IsActive && home.FocusId=="share" && owner==home.View,"share Esc restores invoking button and owner");
                    Hit(home,"devices");Pulse();
                    Assert(home.FocusId=="devices-close","device popover has keyboard focus");
                    KeyStroke(home,Key.Escape);
                    Assert(!app.Main.DevicesOpen && home.FocusId=="devices","device popover Esc returns to chip");
                    KeyStroke(home,Key.Escape);
                    Assert(!home.View.IsVisible && tray.Visible,"Esc collapses without closing client");
                    tray.Menu();Wait(app);Pulse();
                    Assert(menu.View.IsVisible && menu.View.IsActive,"tray right opens native keyboard menu");
                    KeyStroke(menu,Key.End);
                    Assert(menu.FocusId=="tray-quit","End goes to exit");
                    KeyStroke(menu,Key.Home);
                    Assert(menu.FocusId=="tray1","Home goes to EQ1");
                    int beforeTools=bus.Writes.Count;
                    Hit(menu,"tray-tune"); Pulse();
                    Assert(app.Tuner.Workspace.View.IsActive && !home.View.IsVisible && !menu.View.IsVisible,
                        "connected tray opens the editor directly");
                    Hit(app.Tuner.Workspace,"tune-close"); Pulse();
                    tray.Menu(); Wait(app); Pulse();
                    Hit(menu,"tray-share"); Pulse();
                    Assert(share.View.IsActive && !home.View.IsVisible && !menu.View.IsVisible,
                        "connected tray opens the sharing window directly");
                    Hit(share,"share-close"); Pulse();
                    Assert(!app.Modal && !home.View.IsVisible && bus.Writes.Count==beforeTools,
                        "closing a tray tool restores the hidden state without a selection");
                    tray.Menu(); Wait(app); Pulse();
                    Hit(menu,"tray-bar");Pulse();
                    Assert(bar.View.IsVisible && !menu.View.IsVisible && bar.View.Topmost,"menu shows topmost bar without panel");
                    var hwnd=new WindowInteropHelper(bar.View).Handle;
                    int flags=GetStyle(hwnd,-20);
                    Assert((flags & 0x08000080)==0x08000080,"strip HWND has NOACTIVATE and TOOLWINDOW");
                    document.Activate();
                    edit.Focus();
                    Pulse();
                    Assert(edit.IsKeyboardFocused,"test document holds caret before switching");
                    var mouse = SendMessageW(hwnd,0x21,hwnd,new IntPtr(0x02010001));
                    Assert(mouse.ToInt32()==3,"native strip handles WM_MOUSEACTIVATE with MA_NOACTIVATE");
                    Hit(bar,"mini2"); Wait(app);Pulse();
                    Assert(edit.IsKeyboardFocused && edit.CaretIndex==4 && app.Text.Mode==2,"bar action and toast leave test editor caret intact");
                    var notice = new WindowInteropHelper(app.Toast.Toast.View).Handle;
                    Assert(notice != IntPtr.Zero && (GetStyle(notice,-20)&0x08000080)==0x08000080,"toast does not activate");
                    tray.Toggle();Wait(app);Pulse();
                    NativeWindows.RectPx region;
                    var area=Forms.Screen.PrimaryScreen.WorkingArea;
                    Assert(NativeWindows.GetWindowRect(new WindowInteropHelper(home.View).Handle,out region) &&
                        region.Left >= area.Left && region.Right <= area.Right+1 && region.Top >= area.Top && region.Bottom <= area.Bottom+1,
                        "native flyout stays on the actual monitor");
                    tray.ChangeScreen();tray.ChangeDevice();Wait(app);Pulse();
                    int writes=bus.Writes.Count;
                    var slot3=Pattern<ISelectionItemProvider>(home,"eq3",PatternInterface.SelectionItem);
                    slot3.Select();
                    Assert(app.Session.Pending!=null && !Find<RadioButton>(home,"eq3").IsChecked.Value,
                        "UI Automation requests EQ3 without preselecting it");
                    Wait(app);Pulse();
                    Assert(app.Text.Mode==3 && bus.Writes.Count==writes+1 &&
                        Ui.Descendants(home.Body).OfType<RadioButton>().Count(b=>b.IsChecked==true)==1,
                        "UI Automation reports exactly one confirmed slot");
                    Pattern<IToggleProvider>(home,"power",PatternInterface.Toggle).Toggle(); Pulse();
                    Assert(dialog.FocusId=="keep" && app.Dialogs.Kind==DialogKind.Off && bus.Writes.Count==writes+1,
                        "UI Automation uses the same volume guard");
                    KeyStroke(dialog,Key.Escape);
                    Hit(home,"settings");
                    bool loginBefore=app.Boot.Enabled;
                    Pattern<IToggleProvider>(home,"autostart",PatternInterface.Toggle).Toggle(); Pulse();
                    Assert(app.Boot.Enabled!=loginBefore && Find<ToggleButton>(home,"autostart").IsChecked==!loginBefore,
                        "UI Automation updates the actual simulated login setting");
                    Hit(home,"quit");Pulse();
                    Assert(dialog.FocusId=="cancel","quit focuses Cancel");
                    Hit(dialog,"quit-confirm");Pulse();
                    Assert(!tray.Visible && !bar.View.IsVisible && !home.View.IsVisible && dialog.View.IsVisible,"quit removes tray and bar and stops session");
                    Hit(dialog,"finish");Pulse();
                    Assert(app.Stopped,"goodbye completes client shutdown");
                }
                document.Close();
                wpf.Shutdown();
                evidence.Add("PASS "+passed+" isolated WPF checks. Actual HWNDs, simulated tray, device, startup and clipboard.");
                File.WriteAllLines(report,evidence);
                return 0;
            }
            catch(Exception e)
            {
                if(report!=null)
                {
                    evidence.Add(e.ToString());
                    File.WriteAllLines(report,evidence);
                }
                return 1;
            }
        }
    }
}

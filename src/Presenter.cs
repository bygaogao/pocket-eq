using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace PocketEQ
{
    // Window visibility is applied by WindowsShell. The same views run offscreen in the test build.
    internal sealed class Presenter
    {
        internal readonly Prefs Preferences;
        internal readonly Startup Boot;
        internal readonly DeviceSession Session;
        internal readonly StateText Text;
        internal readonly Theme Appearance;
        internal readonly PanelView Main;
        internal readonly MiniBar Mini;
        internal readonly TrayPanel Tray;
        internal readonly Dialogs Dialogs;
        internal readonly ShareCenter Share;
        internal readonly TuningCenter Tuner;
        internal readonly TrayToast Toast;
        internal readonly Commands Actions;
        internal event Action Updated, ExitRequested;
        internal bool PanelOpen { get; private set; }
        internal bool MenuOpen { get; private set; }
        internal bool ToastOpen { get; private set; }
        internal bool BarOpen { get; private set; }
        internal bool Exiting { get { return Dialogs.Kind == DialogKind.Goodbye; } }
        internal bool Modal { get { return Dialogs.Kind != DialogKind.None || Share.Open || Tuner.Open; } }
        internal bool Stopped { get; private set; }
        internal IEnumerable<Surface> Windows { get { return new[]{Main.Panel,Tray.Menu,Mini.Bar,Toast.Toast,Dialogs.Dialog,Share.Sheet,Tuner.Workspace}; } }
        readonly DispatcherTimer poll = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2100) };
        readonly DispatcherTimer dismissToast = new DispatcherTimer();
        readonly DispatcherTimer finishExit = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        bool started, saveError;
        int oldMode = -1;
        string lastKey = "";
        SurfaceKind returnTo = SurfaceKind.Panel;

        internal Presenter(Prefs prefs,Controller controller,IDesktop desktop,Startup startup,IShortcutHost host=null)
        {
            Preferences = prefs;
            Lang.English=prefs.English;
            Boot = startup;
            Session = new DeviceSession(controller);
            Text = new StateText(Session,prefs);
            Text.Hotkeys = new Shortcuts(host);
            Text.Hotkeys.Command += Shortcut;
            Appearance = new Theme(prefs);
            Actions = new Commands {
                Hide = Hide, Show = Show, Settings = Settings, Keyboard = KeyboardSettings, Back = Back, Exit = AskQuit,
                Control = Control, ShowDevices = () => Devices(true), CloseDevices = () => Devices(false),
                Power = Power, ChooseSlot = ChooseSlot, Rename = Rename, Tune = ShowTuner, Share = ShowShare, ToggleWidget = ToggleBar,
                PreferencesChanged = PreferencesChanged, SetShortcuts=SetShortcuts, Warning = Warning
            };
            Actions.Paste=PasteOnPanel;
            Main = new PanelView(Text,Appearance,Actions,startup,desktop);
            Tray = new TrayPanel(Text,Appearance,Actions,DismissMenu);
            Mini = new MiniBar(Text,Appearance,Actions);
            Toast = new TrayToast(Appearance,Show);
            Dialogs = new Dialogs(Text,Appearance) {
                Cancel = CancelDialog, ConfirmPower = ConfirmOff, EnableSlot = EnableSlot, Rename = SaveName,
                ConfirmExit = BeginExit, Reopen = Reopen, CloseApp = Shutdown,
                ReturnTuning = () => { Dialogs.Clear(); ShowTuner(); }
            };
            Share = new ShareCenter(Appearance,desktop,CloseShare);
            Tuner = new TuningCenter(Appearance,desktop,CloseTuner,new PresetLibrary(prefs.PresetFolder));
            Share.EditRequested += (file,note) =>
            {
                if (Stopped || !Share.Open) return;
                Share.Close();
                returnTo=SurfaceKind.Share;
                Tuner.FromShare(file,note);
                Notify();
            };
            Tuner.CardRequested += (file,note) =>
            {
                if (Stopped || !Tuner.Open) return;
                Tuner.Close();
                returnTo=SurfaceKind.Tuning;
                Share.FromTuner(file,note,Tuner.UpdateCaption);
                Notify();
            };
            Session.Changed += Changed;
            poll.Tick += (s,e) => Poll();
            dismissToast.Tick += (s,e) => { ClearToast(); Notify(); };
            finishExit.Tick += (s,e) => Shutdown();
            HookPanelDrop();
            Main.Draw(true);
        }

        internal void Start(bool quiet, bool timer = true)
        {
            if (started) return;
            started = true;
            Text.Hotkeys.Apply(Preferences.Shortcuts);
            PanelOpen = !quiet;
            BarOpen = !quiet && Preferences.Mini;
            if (timer) poll.Start();
            Session.Refresh();
        }

        internal void Poll()
        {
            if (!Stopped && !Exiting && Dialogs.Kind != DialogKind.Quit) Session.Poll();
        }

        internal void Notify()
        {
            if (Stopped) return;
            if (Updated != null) Updated();
        }

        internal void Redraw(bool reset = false)
        {
            if (Stopped || Exiting) return;
            Text.LocalIssue = saveError ? Lang.T("本机设置未保存，请检查文件夹权限。") : Boot.Error ?? "";
            if (!Main.InSettings) Text.SettingsIssue = "";
            Main.Draw(reset);
            Mini.Draw();
            Tray.Draw(BarOpen);
            Notify();
        }

        void Changed(Feedback change,Request action)
        {
            if (Stopped || Exiting) return;
            bool interrupted = (Dialogs.Kind == DialogKind.Off && !Dialogs.Permit.Matches(Session.Current)) ||
                (Dialogs.Kind == DialogKind.Enable && (!Session.CanPower || Dialogs.EditingKey != Session.Key || Text.Mode != 0));
            bool editingChanged = Dialogs.Kind == DialogKind.Rename && Dialogs.EditingKey != Session.Key;
            if (interrupted || editingChanged) Dialogs.Clear();
            bool different = Text.Mode != oldMode || Session.Key != lastKey;
            if (Session.Current.Connected && different && Text.Mode >= 1 && Text.Mode <= 4)
            {
                if (Text.Mode == 4 ? !Preferences.WasExternal(Session.Key) :
                    !Preferences.HasRecall(Session.Key) || Preferences.Recall(Session.Key) != Text.Mode)
                {
                    Preferences.Recall(Session.Key,Text.Mode);
                    Save();
                }
                Main.FocusSlot = Text.Mode == 4 ? 1 : Text.Mode;
            }
            oldMode = Text.Mode;
            lastKey = Session.Key;
            Text.FeedbackText(change,action);
            if (interrupted || editingChanged)
            {
                Text.Notice = Lang.T("耳放状态已变化，已取消刚才的操作。");
                Text.Tone = "Warn";
            }
            bool silent = Preferences.QuietSwitches && action != null && action.From > 0 && action.Destination > 0 &&
                (change == Feedback.Pending || change == Feedback.Confirmed || change == Feedback.AlreadyThere);
            if (silent) ClearToast();
            else if (!PanelOpen && !MenuOpen && !Modal && action != null)
            {
                if (change == Feedback.Pending)
                    Flash(Lang.T("正在")+Text.Change(action)+"…",Lang.T("等待耳放确认"),"Pending",0);
                else if (change == Feedback.Unconfirmed || Text.Unknown)
                    Flash(Lang.T("结果未知 · ")+Text.UnitLabel,Session.Status == Connection.Recovery ?
                        Lang.T("另一台耳放已接入，未转发指令。点击选择设备。") : Lang.T("没有收到耳放确认。点击查看，不会自动重发。"),"Unknown",5600);
                else if (Text.Notice != "")
                    Flash(Text.Notice,Text.UnitLabel,Text.Tone,Text.Tone == "Ok" ? 2800 : 5600);
                else if (change != Feedback.None) ClearToast();
            }
            else if (change != Feedback.Pending) ClearToast();
            Redraw();
            if (change == Feedback.Confirmed && Text.Mode > 0 && Appearance.Animated && PanelOpen && !Main.InSettings)
                Main.Highlight(Text.Mode);
        }

        void Flash(string title,string note,string tone,int ms)
        {
            dismissToast.Stop();
            Toast.Show(title,note,tone);
            ToastOpen = true;
            if (ms > 0)
            {
                dismissToast.Interval = TimeSpan.FromMilliseconds(ms);
                dismissToast.Start();
            }
        }

        void ClearToast() { ToastOpen = false; dismissToast.Stop(); }

        internal void TogglePanel()
        {
            if (Modal) { Notify(); return; }
            if (PanelOpen) Hide(); else Show();
        }

        internal void Show()
        {
            if (Exiting) { Reopen(); return; }
            if (Modal) { Notify(); return; }
            MenuOpen = false;
            PanelOpen = true;
            ClearToast();
            Main.DevicesOpen = Main.InSettings = false;
            if (Preferences.Mini) BarOpen = true;
            Redraw(true);
            Poll();
        }

        internal void Hide()
        {
            if (Modal) return;
            PanelOpen = false;
            Main.DevicesOpen = Main.InSettings = false;
            Notify();
        }

        internal void OpenMenu()
        {
            if (Modal) { Notify(); return; }
            ClearToast();
            PanelOpen = false;
            Main.InSettings = Main.DevicesOpen = false;
            MenuOpen = true;
            Tray.Draw(BarOpen);
            Notify();
            Poll();
        }

        internal void DismissMenu() { MenuOpen = false; Notify(); }

        void Settings()
        {
            if (Modal) return;
            MenuOpen = Main.DevicesOpen = false;
            Main.InKeyboard = false;
            PanelOpen = Main.InSettings = true;
            BarOpen = Preferences.Mini;
            ClearToast();
            Boot.Refresh();
            Appearance.Reload();
            Redraw(true);
            Main.Panel.Focus("back");
        }

        void KeyboardSettings()
        {
            if (Modal || !Main.InSettings || Main.DevicesOpen) return;
            Main.InKeyboard = true;
            Redraw(true);
            Main.Panel.Focus("keyboard-back");
        }

        void Back()
        {
            if (Main.InKeyboard)
            {
                Main.InKeyboard = false;
                Redraw(true);
                Main.Panel.Focus("keyboard");
                return;
            }
            Main.InSettings = false;
            Redraw(true);
            Main.Panel.Focus("settings");
        }

        void Devices(bool open)
        {
            if (Modal) return;
            Main.DevicesOpen = open;
            Main.Draw();
            Main.Panel.Focus(open ? "devices-close" : "devices");
            Notify();
        }

        void Control(string key)
        {
            if (Modal) return;
            Main.DevicesOpen = Main.InSettings = false;
            if (!Session.Control(key)) Redraw();
        }

        bool Save() { saveError = !Preferences.Save(); return !saveError; }

        internal void MoveBar(int x,int y)
        {
            Preferences.X = x;
            Preferences.Y = y;
            Save();
        }

        void ToggleBar()
        {
            if (Modal) return;
            MenuOpen = false;
            BarOpen = !BarOpen;
            Preferences.Mini = BarOpen;
            PreferencesChanged();
        }

        void Shortcut(int digit)
        {
            if (!started || Stopped || Modal || Main.DevicesOpen || Main.InSettings ||
                Session.Locked || digit<1 || digit>4) return;
            if (!Session.CanSelect || Text.Mode > 3 || (digit==4 && !Session.CanCompare) || digit==Text.Mode)
            {
                if (!PanelOpen && !MenuOpen)
                {
                    if (Text.Unknown && ToastOpen) return;
                    if (!Session.CanSelect || Text.Mode > 3)
                        Flash(Text.State,Lang.T("打开面板查看"),"Warn",3200);
                    else if (digit==4)
                        Flash(Lang.T("尚无上一档"),Lang.T("先切换一次档位，再来回对比。"),"Warn",3200);
                    else if (!Preferences.QuietSwitches)
                        Flash(Text.ModeName(digit)+Lang.T(" · 正在使用"),Text.UnitLabel,"Ok",1800);
                    Notify();
                }
                return;
            }
            MenuOpen = false;
            if (digit==4) Session.Compare(Session.Key,Text.Mode,Session.PreviousSlot);
            else Session.Select(Session.Key,digit);
        }

        void SetShortcuts(ShortcutScheme choice)
        {
            if (Modal || !Main.InKeyboard) return;
            if (!Text.Hotkeys.Apply(choice)) { Redraw(); return; }
            Preferences.Shortcuts = choice;
            PreferencesChanged();
        }

        void PreferencesChanged()
        {
            if (Lang.English!=Preferences.English)
            {
                Lang.English=Preferences.English;
                Text.RefreshLanguage();
                foreach (var window in Windows) window.UpdateTitle();
                ClearToast();
            }
            Text.SettingsIssue = "";
            Save();
            Redraw();
        }

        void Warning(string issue)
        {
            if (Main.InSettings) Text.SettingsIssue = issue;
            else
            {
                Text.Tone = "Warn";
                Text.Notice = issue;
            }
            Redraw();
        }

        void Power()
        {
            if (!Session.CanPower || Modal) return;
            MenuOpen = false;
            ClearToast();
            if (Text.Mode == 0)
            {
                if (Session.RestoreSlot != 0)
                    Session.Enable(Text.Key,Session.RestoreSlot);
                else ChooseSlot();
                return;
            }
            Dialogs.ReturnId = "power";
            Dialogs.Off();
            Notify();
        }

        void ChooseSlot()
        {
            if (!Session.CanPower || Modal || Text.Mode != 0) return;
            Dialogs.ReturnId = Main.Panel.FocusId;
            Dialogs.ChooseSlot();
            Notify();
        }

        void EnableSlot(int slot)
        {
            if (Dialogs.Kind != DialogKind.Enable) return;
            string seen = Dialogs.EditingKey;
            Dialogs.Clear();
            if (!Session.Enable(seen,slot)) Warning(Lang.T("耳放状态已变化，请重新选择。"));
        }

        void ConfirmOff()
        {
            if (Dialogs.Kind != DialogKind.Off) return;
            var permit = Dialogs.Permit;
            Dialogs.Clear();
            if (!Session.ConfirmOff(permit)) Warning(Lang.T("设备状态已变化，已取消关闭均衡。"));
        }

        void Rename(int slot)
        {
            if (Modal || slot < 1 || slot > 3 || Text.Key == "") return;
            Dialogs.ReturnId = Main.Panel.FocusId;
            Dialogs.Edit(slot);
            Notify();
        }

        void SaveName(int slot,string name)
        {
            if (Dialogs.Kind != DialogKind.Rename || Prefs.TextLength(name) > 12 || Dialogs.EditingKey != Session.Key) return;
            Preferences.Name(Text.Key,slot,name);
            Save();
            string id = Dialogs.ReturnId;
            Dialogs.Clear();
            Text.Notice = "";
            Redraw();
            if (PanelOpen) Main.Panel.Focus(id);
        }

        internal void CancelDialog()
        {
            if (Dialogs.Kind == DialogKind.None) return;
            if (Exiting) { Shutdown(); return; }
            string id = Dialogs.ReturnId;
            Dialogs.Clear();
            Notify();
            if (PanelOpen) Main.Panel.Focus(id);
        }

        void ShowTuner()
        {
            if (Modal) return;
            ClearToast();
            MenuOpen = false;
            Tuner.Show();
            Notify();
        }

        internal void CloseTuner()
        {
            if (Tuner.Confirming) { Tuner.Keep(); return; }
            Tuner.Close();
            if (returnTo==SurfaceKind.Share)
            {
                returnTo=SurfaceKind.Panel;
                Share.Show();
                Notify();
                Share.Sheet.Focus(Share.Page==SharePage.Receive?"edit-received":"edit-outgoing");
                return;
            }
            Notify();
            if (PanelOpen) Main.Panel.Focus("tune");
        }

        void PasteOnPanel()
        {
            if (!PanelOpen || Modal || Main.InSettings || Main.DevicesOpen) return;
            ShowShare();
            Share.Navigate(SharePage.Receive);
            Share.Paste();
        }

        void ShowShare()
        {
            if (Modal) return;
            ClearToast();
            MenuOpen = false;
            Share.Show();
            Notify();
        }

        internal void CloseShare()
        {
            Share.Close();
            if (returnTo==SurfaceKind.Tuning)
            {
                returnTo=SurfaceKind.Panel;
                Tuner.Show();
                Notify();
                Tuner.Workspace.Focus("tune-card");
                return;
            }
            Notify();
            if (PanelOpen) Main.Panel.Focus("share");
        }

        void HookPanelDrop()
        {
            var window = Main.Panel.View;
            window.AllowDrop = true;
            window.PreviewDragOver += (s,e) =>
            {
                if (Modal || !e.Data.GetDataPresent(DataFormats.FileDrop)) return;
                e.Handled = true;
                e.Effects = DragDropEffects.Copy;
            };
            window.PreviewDrop += (s,e) =>
            {
                if (Modal || !e.Data.GetDataPresent(DataFormats.FileDrop)) return;
                e.Handled = true;
                var files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files == null || files.Length != 1) { Warning(Lang.T("请一次放入一个文件。")); return; }
                ShowShare();
                Share.Navigate(SharePage.Receive);
                Share.FileInput(files[0]);
            };
        }

        void AskQuit()
        {
            if (Session.Locked || Modal) return;
            MenuOpen = false;
            ClearToast();
            Dialogs.ReturnId = "quit";
            Dialogs.Exit(Tuner.Unsaved || Tuner.SetUnsaved);
            Notify();
        }

        void BeginExit()
        {
            if (Dialogs.Kind != DialogKind.Quit || Session.Locked) return;
            poll.Stop();
            Session.Stop();
            Text.Hotkeys.Pause();
            Save();
            ClearToast();
            PanelOpen = MenuOpen = BarOpen = false;
            Dialogs.Goodbye(Boot.Enabled,Boot.OtherCopy);
            finishExit.Start();
            Notify();
        }

        void Reopen()
        {
            if (!Exiting) return;
            finishExit.Stop();
            Dialogs.Clear();
            PanelOpen = true;
            BarOpen = Preferences.Mini;
            Main.InSettings = Main.DevicesOpen = false;
            Text.Hotkeys.Apply(Preferences.Shortcuts);
            poll.Start();
            Session.Resume();
        }

        internal void Shutdown()
        {
            if (Stopped) return;
            Stopped = true;
            finishExit.Stop();
            poll.Stop();
            ClearToast();
            Session.Stop();
            Text.Hotkeys.Dispose();
            Share.Close();
            Tuner.Close();
            Save();
            if (ExitRequested != null) ExitRequested();
        }

        internal void SystemChanged()
        {
            if (Stopped || Exiting) return;
            Appearance.Apply(Preferences);
            Redraw();
            if (Share.Open) Share.Draw(true);
            if (Tuner.Open) Tuner.Draw(true);
        }
    }
}

using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using Pixel = System.Drawing.Point;
using PixelSize = System.Drawing.Size;
using Rectangle = System.Drawing.Rectangle;

namespace PocketEQ
{
    internal static class NativeWindows
    {
        [DllImport("user32.dll")] internal static extern bool SetWindowPos(IntPtr w,IntPtr after,int x,int y,int width,int height,uint flags);
        [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(IntPtr w);
        [DllImport("user32.dll")] internal static extern IntPtr SetActiveWindow(IntPtr w);
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr handle);
        [DllImport("user32.dll")] internal static extern bool IsIconic(IntPtr handle);
        [DllImport("user32.dll")] internal static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] internal static extern bool GetWindowRect(IntPtr handle,out RectPx box);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Pixel point,uint flags);
        [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr monitor, int kind, out uint dx, out uint dy);
        [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")] static extern IntPtr GetLong64(IntPtr window,int index);
        [DllImport("user32.dll",EntryPoint="SetWindowLongPtrW")] static extern IntPtr SetLong64(IntPtr window,int index,IntPtr value);
        [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int GetLong32(IntPtr window,int index);
        [DllImport("user32.dll",EntryPoint="SetWindowLongW")] static extern int SetLong32(IntPtr window,int index,int value);
        [StructLayout(LayoutKind.Sequential)]
        internal struct RectPx { internal int Left,Top,Right,Bottom; }

        internal static double Scale(Pixel at)
        {
            uint x,y;
            if (GetDpiForMonitor(MonitorFromPoint(at,2),0,out x,out y)==0 && x>0) return x/96.0;
            return 1;
        }

        internal static void NoActivate(Window window)
        {
            var handle = new WindowInteropHelper(window).Handle;
            const int style = -20, flags = 0x08000000 | 0x80;
            if (IntPtr.Size == 8) SetLong64(handle,style,new IntPtr(GetLong64(handle,style).ToInt64() | flags));
            else SetLong32(handle,style,GetLong32(handle,style) | flags);
            HwndSource.FromHwnd(handle).AddHook(Mouse);
        }

        static IntPtr Mouse(IntPtr hwnd,int msg,IntPtr w,IntPtr l,ref bool handled)
        {
            if (msg != 0x21) return IntPtr.Zero;
            handled = true;
            return new IntPtr(3); // MA_NOACTIVATE: keep delivering the click, leave typing focus alone.
        }
    }

    internal interface ITrayIcon : IDisposable
    {
        event Action Left, Right, Attached;
        event Action<bool> RefreshStyle;
        event Action<bool> SystemSleep;
        Pixel Anchor();
        void Update(string state,string tooltip,bool visible);
        void RestoreFocus();
    }

    internal sealed class WindowsShell : IDisposable
    {
        readonly Presenter client;
        readonly Action<Window> setOwner;
        readonly ITrayIcon tray;
        readonly Dispatcher dispatcher;
        readonly DispatcherTimer deactivate = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
        readonly DispatcherTimer environment = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(135) };
        bool disposing, syncing, dragging, restyle;
        Pixel grip;
        IntPtr previousWindow;
        Surface active;
        DialogKind lastDialog;

        internal WindowsShell(Presenter presenter,Action<Window> owner,ITrayIcon icon)
        {
            client = presenter;
            setOwner = owner;
            dispatcher = client.Main.Panel.View.Dispatcher;
            tray = icon;
            tray.Left += () => { deactivate.Stop(); client.TogglePanel(); ActivateCurrent(); };
            tray.Right += () => { deactivate.Stop(); client.OpenMenu(); ActivateCurrent(); };
            tray.Attached += client.Poll;
            tray.SystemSleep += client.Session.PowerChanged;
            tray.RefreshStyle += changed => { restyle |= changed; environment.Stop(); environment.Start(); };
            environment.Tick += (s,e) =>
            {
                environment.Stop();
                if (restyle) { restyle = false; client.SystemChanged(); }
                else Apply();
            };
            deactivate.Tick += (s,e) =>
            {
                deactivate.Stop();
                if (disposing || syncing || client.Modal || client.Windows.Any(w=>w.View.IsActive)) return;
                if (client.MenuOpen) client.DismissMenu();
                else if (client.PanelOpen) client.Hide();
            };
            foreach (var surface in client.Windows) Wire(surface);
            var handle = client.Mini.Grip;
            handle.MouseLeftButtonDown += StartDrag;
            handle.MouseMove += Drag;
            handle.MouseLeftButtonUp += (s,e) => { if (dragging) EndDrag(); };
            handle.LostMouseCapture += (s,e) => { if (dragging) EndDrag(); };
            client.Updated += Apply;
        }

        void Wire(Surface surface)
        {
            var view = surface.View;
            if (!surface.Interactive) view.SourceInitialized += (s,e) => NativeWindows.NoActivate(view);
            if (surface.Kind == SurfaceKind.Share || surface.Kind == SurfaceKind.Dialog || surface.Kind == SurfaceKind.Tuning)
                view.SizeChanged += (s,e) =>
                {
                    if (!disposing && !syncing && view.IsVisible && e.HeightChanged)
                        dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(() =>
                        {
                            if (!disposing && view.IsVisible && !syncing) Position(surface);
                        }));
                };
            view.DpiChanged += (s,e) => dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(() =>
            {
                if (!disposing && !syncing && view.IsVisible && !dragging) Position(surface);
            }));
            view.Closing += (s,e) =>
            {
                if (disposing || client.Stopped || dispatcher.HasShutdownStarted) return;
                e.Cancel = true;
                dispatcher.BeginInvoke(new Action(() =>
                {
                    if (surface == client.Share.Sheet) client.CloseShare();
                    else if (surface == client.Tuner.Workspace) client.CloseTuner();
                    else if (surface == client.Dialogs.Dialog) client.CancelDialog();
                    else if (surface == client.Tray.Menu) client.DismissMenu();
                    else if (surface == client.Main.Panel) client.Hide();
                }));
            };
            if (surface == client.Main.Panel || surface == client.Tray.Menu)
                view.Deactivated += (s,e) =>
                {
                    if (!syncing && !disposing && !client.Modal) { deactivate.Stop(); deactivate.Start(); }
                };
            view.Activated += (s,e) =>
            {
                deactivate.Stop();
                if (!surface.Interactive || disposing || syncing) return;
                // A background launch can become active later. Never override
                // a field or button the user has already chosen on activation.
                dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(() =>
                {
                    if (!disposing && active==surface && view.IsActive && surface.FocusId=="")
                        surface.Focus(surface.InitialFocus);
                }));
            };
        }

        IntPtr Handle(Window view) { return new WindowInteropHelper(view).Handle; }

        void StartDrag(object sender,MouseButtonEventArgs e)
        {
            if (e.Handled || e.ClickCount != 1 || client.Modal) return;
            NativeWindows.RectPx box;
            if (!NativeWindows.GetWindowRect(Handle(client.Mini.Bar.View),out box)) return;
            var pt = Forms.Cursor.Position;
            grip = new Pixel(pt.X-box.Left,pt.Y-box.Top);
            dragging = client.Mini.Grip.CaptureMouse();
            e.Handled = true;
        }

        void Drag(object sender,MouseEventArgs e)
        {
            if (!dragging) return;
            if (e.LeftButton != MouseButtonState.Pressed) { EndDrag(); return; }
            var pt = Forms.Cursor.Position;
            var screen = Forms.Screen.FromPoint(pt);
            var view = client.Mini.Bar.View;
            var size = SizeOf(view,NativeWindows.Scale(pt));
            var point = Placement.Clamp(new Pixel(pt.X-grip.X,pt.Y-grip.Y),screen.WorkingArea,size);
            NativeWindows.SetWindowPos(Handle(view),IntPtr.Zero,point.X,point.Y,0,0,0x15);
        }

        void EndDrag()
        {
            dragging = false;
            client.Mini.Grip.ReleaseMouseCapture();
            NativeWindows.RectPx rect;
            if (NativeWindows.GetWindowRect(Handle(client.Mini.Bar.View),out rect))
                client.MoveBar(rect.Left,rect.Top);
            Position(client.Mini.Bar);
        }

        static PixelSize SizeOf(Window window,double scale)
        {
            return new PixelSize((int)Math.Ceiling(window.Width*scale),(int)Math.Ceiling(window.Height*scale));
        }

        Pixel Origin(Surface s)
        {
            var p = client.Preferences;
            if (s.Kind == SurfaceKind.Bar && !double.IsNaN(p.X) && !double.IsNaN(p.Y))
                return new Pixel((int)p.X+15,(int)p.Y+15);
            return tray.Anchor();
        }

        void Position(Surface surface)
        {
            if (dragging && surface.Kind == SurfaceKind.Bar) return;
            var view = surface.View;
            var icon = Origin(surface);
            var screen = Forms.Screen.FromPoint(icon);
            var area = screen.WorkingArea;
            double scale = NativeWindows.Scale(icon);
            bool wasCompact = client.Main.Compact;
            bool compactMenu = client.Tray.Compact;
            double previousWidth = surface.WidthLimit;
            int oldShareLayout = client.Share.Layout;
            int oldTunerLayout = client.Tuner.Layout;
            surface.HeightLimit = Math.Min(surface.Kind == SurfaceKind.Panel ? 720 : 1200, Math.Floor(area.Height / scale)-16);
            surface.WidthLimit = Math.Floor(area.Width / scale)-16;
            if (surface == client.Main.Panel && wasCompact != client.Main.Compact) client.Main.Draw();
            if (surface == client.Tray.Menu && compactMenu != client.Tray.Compact) client.Tray.Draw(client.BarOpen);
            if (surface == client.Share.Sheet && oldShareLayout != client.Share.Layout) client.Share.Draw(true);
            if (surface == client.Tuner.Workspace && oldTunerLayout != client.Tuner.Layout) client.Tuner.Draw(true);
            if (surface == client.Mini.Bar && previousWidth != surface.WidthLimit) client.Mini.Draw();
            surface.Fit();
            var size = SizeOf(view,scale);
            Pixel point;
            if (surface.Kind == SurfaceKind.Dialog || surface.Kind == SurfaceKind.Share || surface.Kind == SurfaceKind.Tuning)
                point = Placement.Center(area,size);
            else if (surface.Kind == SurfaceKind.Bar)
                point = Placement.Bar(area,size,client.Preferences.X,client.Preferences.Y,scale);
            else point = Placement.Flyout(screen.Bounds,area,icon,size,surface.Kind == SurfaceKind.Menu);
            if (surface.Kind == SurfaceKind.Toast && client.Mini.Bar.View.IsVisible)
            {
                NativeWindows.RectPx bar;
                if (NativeWindows.GetWindowRect(Handle(client.Mini.Bar.View),out bar) &&
                    Rectangle.FromLTRB(bar.Left,bar.Top,bar.Right,bar.Bottom).IntersectsWith(new Rectangle(point,size)))
                    point = Placement.Clamp(new Pixel(point.X,bar.Top-size.Height >= area.Top ? bar.Top-size.Height : bar.Bottom),area,size);
            }
            var hwnd = new WindowInteropHelper(view).EnsureHandle();
            NativeWindows.SetWindowPos(hwnd,IntPtr.Zero,point.X,point.Y,size.Width,size.Height,0x14);
        }

        bool Visible(Surface s)
        {
            switch (s.Kind)
            {
                case SurfaceKind.Bar: return client.BarOpen;
                case SurfaceKind.Menu: return client.MenuOpen;
                case SurfaceKind.Panel: return client.PanelOpen;
                case SurfaceKind.Dialog: return client.Dialogs.Kind != DialogKind.None;
                case SurfaceKind.Share: return client.Share.Open;
                case SurfaceKind.Tuning: return client.Tuner.Open;
                default: return client.ToastOpen && !client.Modal && !client.PanelOpen && !client.MenuOpen;
            }
        }

        internal void Apply()
        {
            if (disposing || syncing || client.Stopped) return;
            syncing = true;
            try
            {
                tray.Update(client.Text.Icon,client.Text.Tooltip,!client.Exiting);
                var next = client.Dialogs.Kind != DialogKind.None ? client.Dialogs.Dialog :
                    client.Tuner.Open ? client.Tuner.Workspace :
                    client.Share.Open ? client.Share.Sheet : client.MenuOpen ? client.Tray.Menu :
                    client.PanelOpen ? client.Main.Panel : null;
                bool switchFocus = active != next || lastDialog != client.Dialogs.Kind;
                lastDialog = client.Dialogs.Kind;
                bool focused = client.Windows.Any(s=>s.View.IsActive);
                if (active == null && next != null)
                {
                    var handle = NativeWindows.GetForegroundWindow();
                    if (handle != IntPtr.Zero && handle != NativeWindows.GetShellWindow() &&
                        !client.Windows.Any(s => Handle(s.View) == handle)) previousWindow = handle;
                }
                setOwner(client.Tuner.Open ? client.Tuner.Workspace.View : client.Share.Open ? client.Share.Sheet.View : client.Main.Panel.View);
                foreach (var surface in client.Windows)
                {
                    var view = surface.View;
                    if (!Visible(surface))
                    {
                        if (view.IsVisible) view.Hide();
                        continue;
                    }
                    bool disabled = client.Modal && surface != next;
                    view.IsEnabled = !disabled;
                    if (!view.IsVisible)
                    {
                        view.Opacity = 0;
                        Position(surface);
                        view.Show();
                    }
                    Position(surface);
                    view.Opacity = disabled ? .72 : 1;
                }
                if (next == null && active != null && focused && !client.Exiting)
                {
                    if (active.Kind == SurfaceKind.Menu) tray.RestoreFocus();
                    else if (previousWindow != IntPtr.Zero && NativeWindows.IsWindowVisible(previousWindow) && !NativeWindows.IsIconic(previousWindow))
                        NativeWindows.SetForegroundWindow(previousWindow);
                    previousWindow = IntPtr.Zero;
                }
                active = next;
                if (switchFocus && active != null) ActivateCurrent();
            }
            finally { syncing = false; }
        }

        internal void ActivateCurrent()
        {
            if (active == null || !active.View.IsVisible) return;
            var hwnd = Handle(active.View);
            if (!active.View.IsActive && !NativeWindows.SetForegroundWindow(hwnd))
                NativeWindows.SetActiveWindow(hwnd); // only selects our own thread's window
            active.View.UpdateLayout();
            active.Focus(active.InitialFocus);
        }

        public void Dispose()
        {
            if (disposing) return;
            disposing = true;
            client.Updated -= Apply;
            tray.SystemSleep -= client.Session.PowerChanged;
            environment.Stop();
            deactivate.Stop();
            tray.Dispose();
        }
    }
}

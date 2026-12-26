using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace PocketEQ
{
    // A hidden, top-level message sink receives Explorer restarts and USB topology changes.
    internal sealed class NotificationIcon : ITrayIcon, IShortcutHost
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        internal struct IconData
        {
            internal int size;
            internal IntPtr window;
            internal uint id, flags, callback;
            internal IntPtr icon;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string tip;
            internal uint state, mask;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=256)] public string info;
            internal uint version;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=64)] public string title;
            internal uint infoFlags;
            internal Guid guid;
            internal IntPtr balloon;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct Identifier
        {
            internal int size;
            internal IntPtr window;
            internal uint id;
            internal Guid guid;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Bounds { internal int left,top,right,bottom; }

#if TESTS
        // Exercise the real HwndSource and message routing, replacing only the Explorer boundary.
        internal static Func<uint, IconData, bool> SimulatedShell;
        internal IShortcutHost SimulatedShortcuts;
        static bool Shell_NotifyIconW(uint message, ref IconData info) { return SimulatedShell(message,info); }
        static int Shell_NotifyIconGetRect(ref Identifier icon,out Bounds rect) { rect = new Bounds(); return -1; }
#else
        [DllImport("user32.dll",SetLastError=true)]
        static extern bool RegisterHotKey(IntPtr window,int id,uint modifiers,uint key);
        [DllImport("user32.dll",SetLastError=true)]
        static extern bool UnregisterHotKey(IntPtr window,int id);
        [DllImport("shell32.dll", CharSet=CharSet.Unicode, ExactSpelling=true)]
        static extern bool Shell_NotifyIconW(uint message, ref IconData info);
        [DllImport("shell32.dll")]
        static extern int Shell_NotifyIconGetRect(ref Identifier icon, out Bounds location);
#endif
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        static extern int RegisterWindowMessage(string name);
        [DllImport("user32.dll")]
        static extern uint GetDpiForWindow(IntPtr hwnd);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        static extern IntPtr FindWindow(string type,string title);

        const int Callback = 0x8001, Select = 0x400, KeySelect = 0x401, Context = 0x007B;
        readonly int taskbar = RegisterWindowMessage("TaskbarCreated");
        readonly HwndSource sink;
        readonly DispatcherTimer retry = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        readonly DispatcherTimer device = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(280) };
        IconData data;
        Icon icon;
        string asset;
        bool added, wanted, v4, disposed;
        int size;
        public event Action Left, Right, Attached;
        public event Action<bool> RefreshStyle;
        public event Action<bool> SystemSleep;
        public event Action<int,int,int> Pressed;

        public bool Register(int id,int modifiers,int virtualKey)
        {
            if (disposed) return false;
#if TESTS
            return SimulatedShortcuts!=null && SimulatedShortcuts.Register(id,modifiers,virtualKey);
#else
            return RegisterHotKey(sink.Handle,id,(uint)modifiers,(uint)virtualKey);
#endif
        }

        public void Release(int id)
        {
            if (disposed) return;
#if TESTS
            if (SimulatedShortcuts!=null) SimulatedShortcuts.Release(id);
#else
            UnregisterHotKey(sink.Handle,id);
#endif
        }

        internal NotificationIcon()
        {
            sink = new HwndSource(new HwndSourceParameters("ToneDeck.Tray") {
                WindowStyle = unchecked((int)0x80000000), ExtendedWindowStyle=0x08000080, Width=1, Height=1
            });
            sink.AddHook(Proc);
            data = new IconData { size = Marshal.SizeOf(typeof(IconData)), window = sink.Handle, id = 1,
                callback = Callback, flags = 1|2|4|128, tip = Product.Title };
            retry.Tick += (s,e) => { if (wanted && !added) Publish(); else retry.Stop(); };
            device.Tick += (s,e) => { device.Stop(); if (Attached != null) Attached(); };
        }

        public Point Anchor()
        {
            var key = new Identifier { size = Marshal.SizeOf(typeof(Identifier)), window = data.window, id = data.id };
            Bounds rect;
            if (added && Shell_NotifyIconGetRect(ref key,out rect)==0 && rect.right>rect.left && rect.bottom>rect.top)
                return new Point(rect.left+(rect.right-rect.left)/2,rect.top+(rect.bottom-rect.top)/2);
            var screen = Forms.Screen.PrimaryScreen;
            return new Point(screen.WorkingArea.Right-20, screen.WorkingArea.Top > screen.Bounds.Top ? screen.WorkingArea.Top - 1 : screen.WorkingArea.Bottom-1);
        }

        static int IconPixels()
        {
            try
            {
                uint dpi = GetDpiForWindow(FindWindow("Shell_TrayWnd",null));
                return Math.Max(16, Math.Min(64,(int)Math.Round(16*dpi/96.0)));
            }
            catch (EntryPointNotFoundException) { return 16; }
        }

        public void Update(string state,string tooltip,bool visible)
        {
            wanted = visible;
            if (disposed) return;
            if (!visible) { Remove(); return; }
            string name = (Theme.DarkTaskbar() ? "dark-" : "light-")+state+".ico";
            int pixels = IconPixels();
            string tip = tooltip.Length > 125 ? tooltip.Substring(0,124)+"…" : tooltip;
            if (name == asset && pixels == size && data.tip == tip && added) return;
            Icon previous = null;
            if (asset != name || size != pixels)
            {
                previous = icon;
                using (var stream = Asset.Get(name)) icon = new Icon(stream,pixels,pixels);
                size = pixels;
                asset = name;
                data.icon = icon.Handle;
            }
            data.tip = tip;
            Publish();
            if (previous != null) previous.Dispose();
        }

        void Publish()
        {
            if (disposed || !wanted || icon == null) return;
            if (added && Shell_NotifyIconW(1,ref data)) return;
            added = Shell_NotifyIconW(0,ref data);
            if (!added) { retry.Start(); return; }
            data.version = 4;
            v4 = Shell_NotifyIconW(4,ref data);
            retry.Stop();
        }

        void Remove()
        {
            retry.Stop();
            if (added) Shell_NotifyIconW(2,ref data);
            added = false;
        }

        public void RestoreFocus()
        {
            if (added) Shell_NotifyIconW(3,ref data);
        }

        IntPtr Proc(IntPtr hwnd,int msg,IntPtr w,IntPtr l,ref bool handled)
        {
            if (disposed) return IntPtr.Zero;
            if (msg == 0x0312) // WM_HOTKEY, only registered combinations.
            {
                int packed=unchecked((int)l.ToInt64());
                if (Pressed!=null) Pressed(unchecked((int)w.ToInt64()),packed & 0xffff,(packed>>16)&0xffff);
                handled=true;
            }
            else if (msg == Callback)
            {
                int code = (int)(l.ToInt64() & 0xffff);
                bool open = v4 ? code == Select || code == KeySelect : code == 0x202;
                bool menu = v4 ? code == Context : code == 0x205;
                if (open || menu)
                {
                    var callback = open ? Left : Right;
                    if (callback != null) sink.Dispatcher.BeginInvoke(callback);
                }
                handled = true;
            }
            else if (taskbar != 0 && msg == taskbar)
            {
                added = false;
                if (wanted) sink.Dispatcher.BeginInvoke(new Action(Publish));
            }
            else if (msg == 0x218) // WM_POWERBROADCAST
            {
                // PBT_APMRESUMESUSPEND may follow the automatic resume.
                // Only react to the automatic one so there is one fresh read.
                long code=w.ToInt64();
                if ((code==4 || code==18) && SystemSleep!=null) SystemSleep(code==4);
            }
            else if (msg == 0x219)
            {
                device.Stop();
                device.Start();
            }
            else if (msg == 0x1a || msg == 0x31a || msg == 0x15 || msg == 0x7e)
            {
                sink.Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (!disposed && RefreshStyle != null) RefreshStyle(msg != 0x7e);
                }));
            }
            return IntPtr.Zero;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            retry.Stop();
            device.Stop();
            Remove();
            if (icon != null) icon.Dispose();
            sink.RemoveHook(Proc);
            sink.Dispose();
        }
    }
}

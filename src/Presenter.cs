using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace PocketEQ
{
    internal enum Page
    {
        Home,
        Menu,
        Devices,
        Names,
        Skins,
        About,
        Bypass,
        Share,
        Receive,
        Card
    }

    internal sealed partial class Presenter
    {
        internal readonly Components ui;
        readonly Prefs settings;
        readonly Controller controller;
        readonly IDesktop desktop;
        readonly Startup startup;
        internal event Action StateUpdated;
        internal event Action ExitRequested;
        internal Prefs Preferences
        {
            get
            {
                return settings;
            }
        }

        internal Snapshot DeviceState
        {
            get
            {
                return state;
            }
        }

        internal Skin Appearance
        {
            get
            {
                return skin;
            }
        }

        internal Startup Boot
        {
            get
            {
                return startup;
            }
        }

        internal bool CanSwitch
        {
            get
            {
                return !writing && !closed && state.Connected;
            }
        }

        internal Page CurrentPage
        {
            get
            {
                return page;
            }
        }

        readonly string skinDir = Path.Combine(Asset.Root, "Skins");
        readonly List<Button> slots = new List<Button>();
        readonly DispatcherTimer poll = new DispatcherTimer();
        List<Skin> skins;
        Skin skin;
        int bad;
        Snapshot state = new Snapshot();
        Page page, backPage;
        string selected, editingKey;
        Request confirmation;
        Button saveNames;
        bool busy, writing, closed, unsaved, started, showStartup;
        Request pending;
        internal Window W
        {
            get
            {
                return ui.Window;
            }
        }

        internal Presenter(Prefs prefs, Controller c, IDesktop system, Startup login)
        {
            settings = prefs;
            controller = c;
            desktop = system;
            startup = login;
            ui = new Components();
            Reload();
            Apply();
            Pin();
            ui.Btn("Menu").Click += (s, e) => Back();
            ui.Btn("Device").Click += (s, e) => Go(page == Page.Devices ? Page.Home : Page.Devices);
            ui.Btn("Theme").Click += (s, e) => Go(page == Page.Skins ? Page.Home : Page.Skins);
            ui.Btn("Pin").Click += (s, e) =>
            {
                settings.Pin = !settings.Pin;
                Pin();
                Save();
            };
            ui.Btn("Mode").Click += (s, e) => Mini();
            ui.Btn("ContextAction").Click += (s, e) =>
            {
                if (page == Page.Share)
                    Launch(Product.Shares);
                else if (page == Page.Receive)
                    Launch(Product.Community);
                else if (page == Page.Card)
                    Launch(Product.Home);
            };
            HookDrop();
            ui.Btn("Hide").Click += (s, e) => Hide();
            ui.Btn("Enabled").Click += (s, e) => Toggle();
            ui.Find<Border>("Shell").PreviewMouseLeftButtonDown += Drag;
            W.PreviewKeyDown += Keys;
            W.Closed += (s, e) =>
            {
                closed = true;
                pending = null;
                poll.Stop();
                Save();
            };
            W.Deactivated += (s, e) =>
            {
                if (page == Page.Bypass)
                    Go(Page.Home);
            };
            poll.Interval = TimeSpan.FromMilliseconds(2100);
            poll.Tick += (s, e) =>
            {
                if (W.IsVisible && !busy)
                    Refresh();
            };
            Go(Page.Home);
        }

        internal void Start(bool visible)
        {
            if (started)
                return;
            started = true;
            showStartup = visible && startup.FirstUse;
            if (visible)
            {
                poll.Start();
                Go(Page.Home);
                Refresh();
            }
        }

        internal void OpenPage(Page target)
        {
            if (closed)
                return;
            Go(target);
            Show();
        }

        internal void Quit()
        {
            if (closed)
                return;
            closed = true;
            pending = null;
            poll.Stop();
            Save();
            if (ExitRequested != null)
                ExitRequested();
        }

        internal void ToggleTaskbar()
        {
            settings.Taskbar = !settings.Taskbar;
            W.ShowInTaskbar = settings.Taskbar;
            Save();
            Go(Page.Menu);
        }

        internal void ToggleStartup()
        {
            startup.Set(!startup.Enabled);
            if (page == Page.Menu)
                Go(Page.Menu);
            else if (showStartup && page == Page.Home)
                Go(Page.Home);
            else
                Render();
        }

        internal void QuickSwitch(int slot, string observedKey)
        {
            if (!CanSwitch || observedKey != state.Key || slot < 1 || slot > 3)
                return;
            QueueSlot(slot);
        }

        internal void Hide()
        {
            if (closed)
                return;
            pending = null;
            if (page == Page.Bypass)
                Go(Page.Home);
            poll.Stop();
            W.Hide();
        }

        internal void Show()
        {
            if (closed)
                return;
            if (W.WindowState == WindowState.Minimized)
                W.WindowState = WindowState.Normal;
            if (!W.IsVisible)
                W.Show();
            W.Activate();
            Clamp();
            poll.Start();
            Refresh();
        }

        internal void Restore()
        {
            var r = SystemParameters.WorkArea;
            W.Left = double.IsNaN(settings.X) ? r.Right - W.Width - 15 : settings.X;
            W.Top = double.IsNaN(settings.Y) ? r.Bottom - W.Height - 12 : settings.Y;
            Clamp();
        }

        internal void Clamp()
        {
            if (!W.IsLoaded || double.IsNaN(W.Left) || double.IsNaN(W.Top))
                return;
            var r = SystemParameters.WorkArea;
            var src = PresentationSource.FromVisual(W);
            if (src != null)
            {
                var m = src.CompositionTarget.TransformToDevice;
                var box = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)((W.Left + W.Width / 2) * m.M11), (int)((W.Top + 34) * m.M22))).WorkingArea;
                r = new Rect(box.X / m.M11, box.Y / m.M22, box.Width / m.M11, box.Height / m.M22);
            }

            W.MaxHeight = Math.Max(137, r.Height);
            W.Top = Math.Max(r.Top, Math.Min(r.Bottom - Math.Min(W.MaxHeight, W.Height), W.Top));
            W.Left = Math.Max(r.Left, Math.Min(r.Right - W.Width, W.Left));
        }

        void Drag(object sender, MouseButtonEventArgs e)
        {
            var obj = e.OriginalSource as DependencyObject;
            while (obj != null && obj != sender)
            {
                if (obj is Button || obj is TextBox || obj is System.Windows.Controls.Primitives.ScrollBar)
                    return;
                if (!(obj is Visual))
                    return;
                obj = VisualTreeHelper.GetParent(obj);
            }

            if (e.GetPosition(W).Y > 108)
                return;
            if (e.ClickCount == 2 && page == Page.Home)
            {
                Mini();
                return;
            }

            if (e.LeftButton == MouseButtonState.Pressed)
            {
                try
                {
                    W.DragMove();
                }
                catch (InvalidOperationException)
                {
                }

                Clamp();
                settings.X = W.Left;
                settings.Y = W.Top;
                Save();
            }
        }

        void Keys(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape && page != Page.Home)
            {
                Back();
                e.Handled = true;
                return;
            }

            if (page != Page.Home || Keyboard.Modifiers != ModifierKeys.None || e.IsRepeat)
                return;
            int slot = e.Key >= Key.D1 && e.Key <= Key.D3 ? e.Key - Key.D0 : e.Key >= Key.NumPad1 && e.Key <= Key.NumPad3 ? e.Key - Key.NumPad0 : 0;
            if (slot > 0)
            {
                Switch(slot);
                e.Handled = true;
            }
        }

        void Back()
        {
            Go(page == Page.Home ? Page.Menu : backPage);
        }

        void Pin()
        {
            W.Topmost = settings.Pin;
            var pin = ui.Btn("Pin");
            pin.SetResourceReference(Button.ForegroundProperty, settings.Pin ? "Accent" : "Secondary");
            pin.ToolTip = settings.Pin ? "取消置顶" : "窗口置顶";
            System.Windows.Automation.AutomationProperties.SetName(pin, (string)pin.ToolTip);
        }

        void Mini()
        {
            settings.Mini = !settings.Mini;
            Save();
            Go(Page.Home);
        }

        void Save()
        {
            unsaved = !settings.Save();
        }

        void Reload()
        {
            skins = Skin.Load(skinDir, out bad);
        }

        void Apply()
        {
            string id = settings.Theme == "Auto" ? (Skin.SystemDark() ? "Dark" : "Light") : settings.Theme;
            skin = skins.FirstOrDefault(x => x.Id == id);
            if (skin == null)
            {
                skin = skins[0];
                settings.Theme = skin.Id;
            }

            ui.Apply(skin);
        }

        internal void SystemChanged()
        {
            if (settings.Theme == "Auto")
            {
                Apply();
                Render();
            }

            Clamp();
        }

        void SetTheme(string id)
        {
            settings.Theme = id;
            Apply();
            Save();
            Go(Page.Home);
        }

        internal void Go(Page p, Page parent = Page.Home)
        {
            if (p != Page.Home)
                showStartup = false;
            page = p;
            backPage = parent;
            importGeneration++;
            loading = false;
            submit = null;
            details = null;
            rawBox = null;
            note = "";
            noteWarning = false;
            if (page != Page.Card)
                card = null;
            if (p != Page.Bypass)
                confirmation = null;
            editingKey = null;
            saveNames = null;
            slots.Clear();
            bool mini = p == Page.Home && settings.Mini;
            string[] headings =
            {
                "本地 PEQ（硬件）",
                "菜单",
                "连接与设备",
                "档位名称",
                "外观与皮肤",
                "关于",
                "关闭 PEQ？",
                "分享 EQ",
                "导入分享",
                "分享卡片"
            };
            ui.Header(p == Page.Home, headings[(int)p], mini);
            ui.CompactIcon(settings.Mini);
            switch (p)
            {
                case Page.Home:
                    for (int i = 1; i <= 3; i++)
                    {
                        int n = i;
                        slots.Add(ui.Preset(i, mini, () => Switch(n)));
                    }

                    if (!mini)
                    {
                        ui.Rows.Children.Add(Components.Divider(10, 10));
                        ui.Rows.Children.Add(Components.ShareButtons(() => Go(Page.Share), () => Go(Page.Receive)));
                        if (showStartup)
                        {
                            ui.Rows.Children.Add(Components.Divider(9, 3));
                            ui.Rows.Children.Add(Components.SwitchRow("开机启动", startup.Enabled, ToggleStartup));
                        }
                    }

                    break;
                case Page.Menu:
                    ui.Choice(settings.Mini ? "标准模式" : "迷你模式", Mini, "双击标题栏");
                    if (settings.Mini)
                        ui.Rows.Children.Add(Components.ShareButtons(() => Go(Page.Share, Page.Menu), () => Go(Page.Receive, Page.Menu)));
                    ui.Choice("档位名称", () => Go(Page.Names, Page.Menu), "本机").IsEnabled = state.Connected;
                    ui.Choice("连接与设备", () => Go(Page.Devices, Page.Menu), "›");
                    ui.Choice("外观与皮肤", () => Go(Page.Skins, Page.Menu), skin.Name);
                    ui.Rows.Children.Add(Components.Divider(6, 4));
                    ui.Rows.Children.Add(Components.SwitchRow("开机启动", startup.Enabled, ToggleStartup));
                    ui.Rows.Children.Add(Components.SwitchRow("任务栏图标", settings.Taskbar, ToggleTaskbar));
                    ui.Rows.Children.Add(Components.Divider(4, 4));
                    ui.Choice("关于", () => Go(Page.About, Page.Menu), Product.DisplayVersion);
                    ui.Choice("退出 Pocket EQ", Quit);
                    break;
                case Page.Devices:
                    foreach (Unit d in state.Found)
                    {
                        var item = d;
                        ui.Choice("DX1 II   ·   " + d.ShortID, () =>
                        {
                            if (busy)
                                return;
                            selected = item.Key;
                            state = new Snapshot();
                            Go(Page.Home);
                            Refresh();
                        }, "USB", state.Connected && state.Unit.Key == d.Key);
                    }

                    if (!state.Connected && !state.Choose)
                        ui.Note(state.Error.Length > 0 ? state.Error : "正在连接…");
                    ui.Choice("重新检测", () =>
                    {
                        if (!busy)
                            Refresh();
                    }, "↻");
                    break;
                case Page.Names:
                    if (!state.Connected)
                    {
                        Go(Page.Devices);
                        return;
                    }

                    string id = state.Unit.Key;
                    editingKey = id;
                    var fields = new TextBox[3];
                    for (int j = 0; j < 3; j++)
                        fields[j] = ui.Edit(j + 1, settings.Name(id, j + 1));
                    ui.Note("仅在本机显示，留空恢复默认。");
                    saveNames = ui.Primary("保存", () =>
                    {
                        if (!state.Connected || id != state.Unit.Key)
                        {
                            Go(Page.Devices);
                            return;
                        }

                        for (int j = 0; j < 3; j++)
                            settings.Name(id, j + 1, fields[j].Text);
                        Save();
                        Go(Page.Home);
                    }, "");
                    break;
                case Page.Skins:
                    Reload();
                    ui.Choice("跟随系统", () => SetTheme("Auto"), "", settings.Theme == "Auto");
                    foreach (var theme in skins)
                    {
                        var t = theme;
                        ui.Choice(t.Name, () => SetTheme(t.Id), "", settings.Theme == theme.Id);
                    }

                    ui.Choice("皮肤目录", () => Launch(skinDir), "↗");
                    if (bad > 0)
                        ui.Note("已忽略 " + bad + " 个无效皮肤");
                    break;
                case Page.Bypass:
                    ui.Confirm("关闭后音量可能变大，请先调低音量。", "确认关闭", ConfirmBypass, () => Go(Page.Home));
                    break;
                case Page.Share:
                    ShowEditor(false);
                    break;
                case Page.Receive:
                    ShowEditor(true);
                    break;
                case Page.Card:
                    ShowCard();
                    break;
                case Page.About:
                    ui.Note(Product.Name + "  ·  " + Product.DisplayVersion + "\nDX1 II 第三方桌面控件");
                    ui.Note("开发者    " + Product.Author);
                    ui.Choice("GitHub   @" + Product.User, () => Launch(Product.Profile), "↗");
                    ui.Choice("TOPPING Home", () => Launch(Product.Home), "↗");
                    ui.Choice("使用说明", () => Launch(Path.Combine(Asset.Root, "Guide.txt")), "↗");
                    break;
            }

            Render();
        }

        void Launch(string what)
        {
            try
            {
                desktop.Open(what);
            }
            catch (Exception)
            {
                Message("无法打开，请检查默认应用", true);
            }
        }

        void Render()
        {
            RenderWindow();
            if (StateUpdated != null)
                StateUpdated();
        }

        void RenderWindow()
        {
            ui.Status(state, writing);
            if (page != Page.Home)
            {
                bool invalid = page == Page.Names && (!state.Connected || editingKey != state.Key);
                if (saveNames != null)
                    saveNames.IsEnabled = !invalid;
                string info = note;
                if (page == Page.Menu && !string.IsNullOrEmpty(startup.Error))
                    info = startup.Error;
                if (invalid)
                    info = "请重新连接原设备";
                ui.Hint(info, invalid || noteWarning || page == Page.Menu);
                Size(!string.IsNullOrEmpty(info));
                return;
            }

            for (int i = 1; i <= slots.Count; i++)
                ui.ShowPreset(slots[i - 1], i, settings.Name(state.Key, i), settings.Mini, state.Active == i, state.Connected && !writing);
            string message = state.Error;
            if (state.Active == 4 && message == "")
                message = "当前使用外部配置";
            if (unsaved && message == "")
                message = "本机偏好未保存";
            if (message == "" && !string.IsNullOrEmpty(startup.Error))
                message = startup.Error;
            ui.Hint(message);
            Size(message.Length != 0);
        }

        void Size(bool note)
        {
            double size = ui.MeasureHeight(page == Page.Home && settings.Mini, page == Page.Home, note, skin);
            if (W.Height == size)
                return;
            W.Height = size;
            if (W.IsLoaded)
            {
                if (!double.IsNaN(settings.Y))
                    W.Top = settings.Y;
                Clamp();
            }
        }

        void Toggle()
        {
            if (page != Page.Home || settings.Mini || !state.Connected || writing)
                return;
            if (state.Active == 0)
            {
                Switch(settings.Recall(state.Key));
                return;
            }

            confirmation = new Request(state, 0);
            Go(Page.Bypass);
        }

        void ConfirmBypass()
        {
            bool ok = page == Page.Bypass && confirmation != null && confirmation.Matches(state);
            Go(Page.Home);
            if (ok)
                Switch(0);
        }

        void Switch(int n)
        {
            if (page != Page.Home)
                return;
            QueueSlot(n);
        }

        void QueueSlot(int n)
        {
            if (writing || !state.Connected || closed)
                return;
            if (n == state.Active)
            {
                pending = null;
                return;
            }

            pending = new Request(state, n);
            if (!busy)
                Refresh();
        }

        internal async void Refresh()
        {
            if (busy || closed || !started)
                return;
            busy = true;
            var request = pending;
            string chosen = selected;
            pending = null;
            writing = request != null;
            if (writing)
                Render();
            var next = await Task.Run(() => controller.Inspect(chosen, request));
            if (closed)
                return;
            if (!W.Dispatcher.CheckAccess())
            {
                await W.Dispatcher.InvokeAsync(() => CompleteRefresh(next));
                return;
            }

            CompleteRefresh(next);
        }

        void CompleteRefresh(Snapshot next)
        {
            if (closed)
                return;
            busy = false;
            writing = false;
            Present(next);
            if (pending != null)
            {
                if (!pending.Matches(next))
                    pending = null;
                else
                    Refresh();
            }
        }

        void Present(Snapshot next)
        {
            bool changed = next.Connected != state.Connected || next.Key != state.Key || !next.Found.Select(x => x.Key).SequenceEqual(state.Found.Select(x => x.Key)) || next.Error != state.Error;
            state = next;
            if (next.Connected)
            {
                selected = state.Key;
                if (state.Active >= 1 && state.Active <= 3)
                    settings.Recall(selected, state.Active);
            }
            else if (next.Found.Count == 0)
                selected = null;
            if (page == Page.Bypass && (confirmation == null || !confirmation.Matches(next)))
                Go(Page.Home);
            else if (changed && (page == Page.Devices || page == Page.Menu))
                Go(page, backPage);
            else
                Render();
        }
#if TESTS
        internal void ShowStartupPreview()
        {
            showStartup = true;
            Go(Page.Home);
        }

        internal void Preview(Snapshot data)
        {
            if (started)
                throw new InvalidOperationException();
            Present(data);
        }

        internal Request Pending
        {
            get
            {
                return pending;
            }
        }
#endif
    }
}

using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace PocketEQ
{
    internal sealed partial class PanelView
    {
        readonly StateText text;
        readonly DeviceSession live;
        readonly Theme theme;
        readonly Commands actions;
        readonly ReadbackSlot[] slots = new ReadbackSlot[3];
        internal readonly Surface Panel;
        internal bool DevicesOpen, InSettings, InKeyboard;
        internal bool Compact { get { return Panel.HeightLimit < 452; } }
        internal ScrollViewer Scroller;
        internal int FocusSlot = 1;
        int restoreSlot;
        bool readingPlaceholder;
        readonly SettingsView settings;
        internal PanelView(StateText labels, Theme style, Commands commands, Startup startup, IDesktop desktop)
        {
            text = labels;
            live = text.Live;
            theme = style;
            actions = commands;
            Panel = new Surface(SurfaceKind.Panel,theme,theme.Width,Product.Title);
            settings = new SettingsView(text, style, actions, startup, desktop);
            Panel.View.PreviewKeyDown += Keys;
        }

        internal void Draw(bool reset = false)
        {
            string oldId = Panel.FocusId;
            // A visible read starts on the device chip. Once it finishes,
            // replace only that temporary focus with the confirmed control.
            bool readFinished = readingPlaceholder && !live.Reading && oldId=="devices" && !InSettings && !DevicesOpen;
            readingPlaceholder = live.Reading && !InSettings && !DevicesOpen;
            if (reset || InSettings || DevicesOpen) restoreSlot = 0;
            else if (live.Pending != null && live.Pending.Destination > 0 && Panel.View.IsActive)
                restoreSlot = live.Pending.Destination;
            double oldScroll = reset || Scroller == null ? 0 : Scroller.VerticalOffset;
            var header = Header();
            if (!InSettings && !DevicesOpen && live.CanSelect && live.Current.Active <= 3 && (reset || oldId == ""))
                FocusSlot = live.Current.Active;
            if (!InSettings) InKeyboard = false;
            if (InSettings) header = Ui.Stack(header,settings.Navigation(InKeyboard));
            FrameworkElement content = InKeyboard ? settings.KeyboardView() : InSettings ? settings.Build() : MainBody();
            Scroller = Ui.Scroll(content);
            Ui.Identify(Scroller, "body", InSettings ? Lang.T("设置") : Lang.T("均衡档位"));
            var issue = InSettings && text.SettingsIssue.Length != 0 ? text.SettingsIssue : text.LocalIssue;
            if (issue.Length > 0)
            {
                var alert = Ui.Copy(issue,11.5,"Warn",true);
                Ui.Live(alert,issue);
                header = Ui.Stack(header,Ui.Space(alert,1,0,1,6));
            }
            var body = Ui.Column(header, Scroller, InSettings ? null : Footer());
            Ui.Space(body,14,theme.Radio ? 0 : Compact ? 6 : 12,14,Compact ? 5 : 10);
            var root = new Grid();
            root.Children.Add(body);
            if (DevicesOpen)
            {
                body.IsEnabled = false;
                root.Children.Add(DeviceList());
            }
            string initial = DevicesOpen ? "devices-close" : InKeyboard ? "keyboard-back" : InSettings ? "back" :
                live.CanSelect ? "eq" + FocusSlot : live.CanPower ? "enable" :
                live.Status == Connection.Recovery ? "change-control" : live.Status == Connection.Unknown || text.Busy || live.Status == Connection.Failed ? "retry" : "devices";
            Panel.Content(root, initial, !reset && !readFinished);
            if (oldScroll > 0) Scroller.ScrollToVerticalOffset(oldScroll);
            if (!live.Locked && restoreSlot > 0)
            {
                if (live.CanSelect && (oldId == "devices" || oldId == "" || oldId.StartsWith("eq",StringComparison.Ordinal)))
                    Panel.Focus("eq"+restoreSlot);
                restoreSlot = 0;
            }
        }

        FrameworkElement Header()
        {
            var brand = Ui.Stack(Ui.Text(Product.ShortName,17,"Text",true),Ui.Text(Product.Brand,10.5,"AccentText",true));
            var identity = Ui.Row(Ui.Mark(34),Ui.Space(brand,8));
            var chip = Ui.Row(Ui.Dot(text.Dot), Ui.Space(Ui.Text(text.DeviceButtonLabel,12,"Text",true),7,0,8),Ui.Glyph(DevicesOpen ? "M6 15L12 9 18 15" : Art.Down,9,"Text2"));
            var plate = Ui.Box(chip, "BgDesktopApp","Border","Pill");
            plate.Padding = new Thickness(10,0,10,0);
            plate.Height = 30;
            var device = Ui.Button("devices",Lang.T("受控设备 ") + text.UnitLabel,actions.ShowDevices,"Action",plate);
            device.Tag = "Pill";
            device.Height = 40;
            device.ToolTip = Lang.T("连接与设备 · ") + text.UnitLabel;
            var right = Ui.Row(device,Ui.Space(Ui.Icon("hide",Lang.T("收起到托盘"),"M4 12H20",actions.Hide,13),4));
            var header = Ui.Between(identity, right);
            var head = Ui.Stack();
            if (theme.Radio)
            {
                var stripe = Ui.Box(null,"Accent");
                stripe.Height = 4;
                head.Children.Add(Ui.Space(stripe,-14,0,-14,Compact ? 5 : 9));
            }
            head.Children.Add(Ui.Space(header,0,0,0,Compact ? 3 : 7));
            if (theme.Radio)
            {
                var line = new Line { X2=337, StrokeThickness = 1.5, StrokeDashArray = new DoubleCollection(new[]{3.0,2.0}) };
                Ui.Colorize(line,Shape.StrokeProperty,"BorderStrong");
                head.Children.Add(Ui.Space(line,0,0,0,Compact ? 3 : 8));
            }
            return head;
        }

        FrameworkElement Tools()
        {
            var editor=Ui.Button("tune",Lang.T("本地调音台"),actions.Tune,"Outline",
                Ui.Row(Ui.Glyph(Art.Tune,16),Ui.Space(Ui.Text(Lang.T("调音台"),13,"Text",true),8)));
            var share=Ui.Button("share",Lang.T("分享中心"),actions.Share,"Outline",
                Ui.Row(Ui.Glyph(Art.Share,16),Ui.Space(Ui.Text(Lang.T("分享中心"),13,"Text",true),8)));
            var setup=Ui.Icon("settings",Lang.T("设置与退出"),Art.Gear,actions.Settings,18);
            return Ui.Stack(Ui.Divider(Compact?4:10,Compact?4:10),Ui.Between(Ui.Pair(editor,share),Ui.Space(setup,8)));
        }

        FrameworkElement Footer()
        {
            if (text.OfflineTools) return Tools();
            string name = live.Reading ? Lang.T("读取中") : text.Unknown ? Lang.T("状态未知") : Lang.T("均衡");
            string hint = !live.CanPower ? (text.Unknown ? Lang.T("请检查设备状态") : text.DisabledReason) :
                text.Mode == 0 ? Lang.T("直通 · 不做 EQ 处理") : Lang.T("关闭前会先提醒音量风险");
            bool? enabled = text.Ready && !live.Reading ? (bool?)(text.Mode > 0) : null;
            var toggle = Ui.Switch("power",Lang.T("均衡（PEQ）开关"),enabled,actions.Power);
            toggle.IsEnabled = live.CanPower;
            toggle.ToolTip = hint;
            var labels = Ui.Text(name,13,"Text",true);
            labels.VerticalAlignment = VerticalAlignment.Center;
            var icons = Ui.Row(
                live.CanCompare ? CompareButton() : null,
                live.CanPower ? Ui.Icon("refresh",Lang.T("重新读取耳放状态"),Art.Refresh,live.Refresh,15) : null,
                Ui.Icon("tune",Lang.T("本地调音台"),Art.Tune,actions.Tune,18),
                Ui.Icon("share",Lang.T("分享卡片"),Art.Share,actions.Share,16),
                Ui.Icon("settings",Lang.T("设置与退出"),Art.Gear,actions.Settings,18));
            return Ui.Stack(Ui.Divider(Compact ? 4 : 10,Compact ? 2 : 7),Ui.Between(Ui.Row(labels,Ui.Space(toggle,5)),icons));
        }

        Button CompareButton()
        {
            int previous = live.PreviousSlot, current = text.Mode;
            string key = live.Key;
            string label = Lang.T("切回") + text.ModeName(previous);
            var code=Ui.Text("EQ"+previous,12,"Text",true);
            code.FontFamily=Theme.Mono;
            var button = Ui.Button("compare", label, () => live.Compare(key,current,previous), "Action",
                Ui.Row(Ui.Glyph(Art.Swap,13,"Text2"),Ui.Space(code,6)));
            button.Height = 34;
            button.Width = 64;
            button.Tag = "Pill";
            Ui.Colorize(button,Control.BackgroundProperty,"BgSunken");
            button.ToolTip = label + Lang.T("（退格键）");
            AutomationProperties.SetAcceleratorKey(button,"Backspace");
            return Ui.Space(button,0,0,4);
        }

        FrameworkElement MainBody()
        {
            var layout = Ui.Stack();
            // Keep quick comparison targets fixed. Success is visible on the active slot.
            if (text.Notice != "" && !live.Locked && text.Tone != "Ok")
            {
                var message = Ui.Box(Ui.Copy(text.Notice,12,"Text"),text.Tone+"Soft",text.Tone,"Card",9);
                message.BorderThickness = new Thickness(3,0,0,0);
                Ui.Live(message.Child as FrameworkElement, text.Notice);
                layout.Children.Add(Ui.Space(message,0,0,0,8));
            }
            if (live.Reading)
            {
                layout.Children.Add(Block(Lang.T("正在读取…"),"","Warn",null,null));
                return layout;
            }
            if (live.Status == Connection.Recovery) { layout.Children.Add(Recovery()); return layout; }
            if (live.Status == Connection.Unknown)
            {
                layout.Children.Add(Block(Lang.T("结果未知"),Lang.F("{0} 没有确认是否已{1}。音色盘不会自动重发。",
                    text.UnitLabel,text.Change(live.Uncertain)),"Unknown",Art.Eye,Ui.Button("retry",Lang.T("重新读取"),live.Refresh,"Primary")));
            }
            else if (!text.Ready)
            {
                layout.Children.Add(Disconnected());
                return layout;
            }
            else if (live.Pending != null && (live.Pending.Destination == 0 || live.Pending.From == 0))
            {
                layout.Children.Add(Block(live.Pending.Destination == 0 ? Lang.T("正在关闭均衡…") : Lang.T("正在开启均衡…"),
                    Lang.T("等待耳放确认。"),"Warn",null,null));
                return layout;
            }
            else if (text.Mode == 0) { layout.Children.Add(Bypass()); return layout; }
            else if (text.Mode == 4 && live.Pending == null)
                layout.Children.Add(Ui.Space(Ui.Copy(Lang.T("当前使用外部配置")),0,0,0,8));
            for (int i = 1; i <= 3; i++)
                layout.Children.Add(Ui.Space(Slot(i), 0, i == 1 ? 0 : theme.Gap));
            return Ui.Space(layout,0,0,0,Compact ? 0 : 7);
        }

        FrameworkElement Slot(int index)
        {
            string key = live.Key;
            var pending = live.Pending ?? live.Uncertain;
            bool active = live.CanSelect && text.Mode == index;
            bool target = pending != null && pending.From > 0 && pending.Destination == index;
            bool stale = !target && pending != null && pending.From == index;
            bool named = text.Alias(index).Length != 0;
            string title = named ? text.Alias(index) : "EQ"+index;
            string state = active ? (text.JustConfirmed ? Lang.T("已生效") : Lang.T("正在使用")) : target ? (text.Unknown ? Lang.T("待确认") : Lang.T("等待确认")) :
                stale ? Lang.T("上次确认") : "";
            string ink = active ? "TextOnActive" : "Text";
            string sub = active ? "TextOnActive2" : "Text3";
            bool small = theme.SlotHeight < 56;
            bool longTitle = Prefs.TextLength(title) > 8;
            var number = Ui.Text("EQ"+index,11,target ? (text.Unknown ? "Unknown" : "Warn") : active ? sub : "Text2",true);
            number.FontFamily = Theme.Mono;
            FrameworkElement indicator = null;
            if (!active && state.Length>0)
            {
                string badgeInk = text.Unknown ? "Unknown" : "Warn";
                var icon = target && !text.Unknown ? Ui.Spinner(theme,11) : null;
                if (small && named)
                    indicator=target ? (FrameworkElement)Ui.Space(icon??Ui.Glyph(Art.Eye,14,badgeInk),0,0,17) :
                        Ui.Space(Ui.Text(Lang.T("上次"),11,badgeInk,true),0,0,9);
                else
                    indicator = Ui.Space(Ui.Row(icon,Ui.Space(Ui.Text(state,11,badgeInk,true),icon==null ? 0 : 5)),8,0,10);
                indicator.VerticalAlignment = VerticalAlignment.Center;
                indicator.HorizontalAlignment=HorizontalAlignment.Right;
                indicator.IsHitTestVisible=false;
            }
            var titleLabel = Ui.Text(title,longTitle ? Math.Min(15,theme.SlotFontSize) : theme.SlotFontSize,ink,true);
            titleLabel.VerticalAlignment = VerticalAlignment.Center;
            var contents = new DockPanel();
            if (small)
            {
                if (named) contents.Children.Add(Ui.Space(number,0,0,12));
            }
            else contents.Children.Add(Ui.Space(RecordArt.Disc(index,38),0,0,12));
            var titles = Ui.Stack(named && !small ? Ui.Row(number,indicator) : null,titleLabel);
            titles.VerticalAlignment = VerticalAlignment.Center;
            contents.Children.Add(titles);
            var slot = Ui.Identify(new ReadbackSlot {
                Content = contents, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Padding = new Thickness(13,4,4,4), IsChecked = active, IsEnabled = live.CanSelect,
                IsTabStop = FocusSlot == index, ToolTip = text.ModeName(index) + (state == "" ? "" : " · " + state)
            }, "eq"+index, text.ModeName(index));
            slots[index-1] = slot;
            slot.SetResourceReference(FrameworkElement.StyleProperty,"Action");
            AutomationProperties.SetItemStatus(slot,state);
            if (active) Ui.Live(slot,text.ModeName(index));
            ToolTipService.SetShowOnDisabled(slot,true);
            if (target || stale) slot.Opacity = 1;
            slot.Click += (s,e) => { if (!InSettings && !DevicesOpen) { FocusSlot = index; live.Select(key,index); } };
            slot.GotKeyboardFocus += (s,e) => {
                FocusSlot = index;
                foreach (var sibling in slots) if (sibling != null) sibling.IsTabStop = sibling == slot;
            };
            var edit = Ui.Icon("edit"+index,Lang.T("重命名 · F2"),Art.Pencil,() => {
                if (live.Key == key && live.CanSelect) actions.Rename(index);
            },14);
            AutomationProperties.SetName(edit,Lang.F("给{0}改名",text.ModeName(index)));
            AutomationProperties.SetAcceleratorKey(edit,"F2");
            Ui.Colorize(edit,Control.ForegroundProperty,sub);
            edit.Opacity = 0;
            edit.IsHitTestVisible = false;
            // Reserve the rename area while waiting. Long names must not
            // expand into it and then truncate again on confirmation.
            edit.Visibility = live.CanSelect ? Visibility.Visible : Visibility.Hidden;
            var grid = new Grid();
            string fill = active ? "SurfaceActive" : target ? (text.Unknown ? "UnknownSoft" : "WarnSoft") :
                stale ? "BgSunken" : "BgDesktopApp";
            string line = active ? "SurfaceActive" : target ? (text.Unknown ? "UnknownLine" : "WarnLine") :
                stale ? "BorderStrong" : "Border";
            var shape = Ui.Box(grid,fill,line,"Row");
            shape.MinHeight = theme.SlotHeight;
            if (active && !theme.Radio) shape.BorderBrush = Brushes.Transparent;
            if (target && !text.Unknown)
            {
                var hatch = Ui.Box(null,null,null,"Row");
                hatch.Background = Theme.Lines(((SolidColorBrush)theme.Brush("WarnHatch")).Color,true,16);
                grid.Children.Add(hatch);
            }
            if (stale || target)
            {
                shape.BorderBrush = Brushes.Transparent;
                var radius = theme.Radius("Row").TopLeft;
                grid.Children.Add(new Rectangle { RadiusX = radius, RadiusY = radius, Stroke = theme.Brush(line),
                    StrokeDashArray = new DoubleCollection(new[] {3.0,2.0}), IsHitTestVisible = false });
            }
            if (theme.Radio && active)
            {
                shape.Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = Color.FromRgb(5,8,5),
                    ShadowDepth = 4, BlurRadius = 0, Direction = 315, Opacity = 1 };
            }
            grid.Children.Add(Ui.Between(slot,Ui.Space(edit,0,0,4)));
            if (indicator!=null && (small || !named)) grid.Children.Add(indicator);
            Action reveal = () => {
                bool show = shape.IsMouseOver || shape.IsKeyboardFocusWithin;
                edit.Opacity = show ? 1 : 0;
                edit.IsHitTestVisible = show;
                if (live.CanSelect && !active)
                {
                    Ui.Colorize(shape,Border.BackgroundProperty,show ? "SurfaceHover" : fill);
                    Ui.Colorize(shape,Border.BorderBrushProperty,show ? "BorderStrong" : line);
                }
            };
            shape.MouseEnter += (s,e) => reveal();
            shape.MouseLeave += (s,e) => reveal();
            shape.IsKeyboardFocusWithinChanged += (s,e) => reveal();
            return shape;
        }

        internal void Highlight(int index)
        {
            if (index < 1 || index > 3 || slots[index-1] == null) return;
            var disc = Ui.Descendants(slots[index-1]).OfType<Image>().FirstOrDefault();
            if (disc == null) return;
            var turn = new RotateTransform();
            disc.RenderTransform = turn;
            disc.RenderTransformOrigin = new Point(.5,.5);
            turn.BeginAnimation(RotateTransform.AngleProperty,
                new System.Windows.Media.Animation.DoubleAnimation(-180,0,TimeSpan.FromMilliseconds(380)) {
                    EasingFunction = new System.Windows.Media.Animation.QuadraticEase {
                        EasingMode=System.Windows.Media.Animation.EasingMode.EaseOut },
                    FillBehavior = System.Windows.Media.Animation.FillBehavior.Stop });
        }

        internal bool PasteKey(Key key,ModifierKeys modifiers,bool repeat)
        {
            if (InSettings || DevicesOpen || key!=Key.V || modifiers!=ModifierKeys.Control || repeat) return false;
            actions.Paste();
            return true;
        }

        void Keys(object sender, KeyEventArgs e)
        {
            if (PasteKey(e.Key,Keyboard.Modifiers,e.IsRepeat)) { e.Handled=true; return; }
            if (e.Key == Key.Escape)
            {
                if (DevicesOpen) actions.CloseDevices();
                else if (InSettings) actions.Back();
                else actions.Hide();
                e.Handled = true;
                return;
            }
            if (InSettings || DevicesOpen || !live.CanSelect || Keyboard.Modifiers != ModifierKeys.None || e.IsRepeat) return;
            if (e.Key == Key.Back && live.CanCompare)
            {
                live.Compare(live.Key,text.Mode,live.PreviousSlot);
                e.Handled = true;
                return;
            }
            int n = Ui.SlotKey(e.Key);
            if (n > 0) { FocusSlot = n; live.Select(live.Key,n); e.Handled = true; return; }
            if (!(Keyboard.FocusedElement is ReadbackSlot)) return;
            switch (e.Key)
            {
                case Key.Home: n = 1; break;
                case Key.End: n = 3; break;
                case Key.F2: actions.Rename(FocusSlot); e.Handled = true; return;
                case Key.Up: case Key.Left: n = (FocusSlot+1)%3+1; break;
                case Key.Down: case Key.Right: n = FocusSlot%3+1; break;
                case Key.Enter: live.Select(live.Key,FocusSlot); e.Handled = true; return;
                default: return;
            }
            slots[n-1].Focus();
            e.Handled = true;
        }
    }
}

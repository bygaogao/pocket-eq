using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PocketEQ
{
    internal sealed class TrayPanel
    {
        internal readonly Surface Menu;
        internal bool Compact { get { return Menu.HeightLimit<414; } }
        readonly StateText text;
        readonly Commands actions;
        readonly Action dismiss;
        readonly List<Button> items = new List<Button>();
        readonly BitmapSource brand;
        StackPanel rows;
        string key;
        internal TrayPanel(StateText labels, Theme theme, Commands commands, Action close)
        {
            text = labels;
            actions = commands;
            dismiss = close;
            Menu = new Surface(SurfaceKind.Menu,theme,282,"音色盘 · 快捷菜单");
            using (var stream = Asset.Get(Product.Brand+".ico"))
            {
                var icons = new IconBitmapDecoder(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                brand = icons.Frames.First(i => i.PixelWidth == 48);
                brand.Freeze();
            }
            Menu.View.PreviewKeyDown += Keys;
            Draw();
        }

        internal void Draw(bool barVisible = false)
        {
            var live = text.Live;
            key = text.Key;
            string seen = key;
            items.Clear();
            rows = Ui.Stack();
            var logo = new Image { Source = brand, Width = 18, Height = 18 };
            RenderOptions.SetBitmapScalingMode(logo,BitmapScalingMode.HighQuality);
            var head = Ui.Row(logo,Ui.Space(Ui.Text(Lang.English?Product.Brand:Product.ShortName,12,"Text",true),7),
                Ui.Text("  ·  "+text.DeviceButtonLabel,12,"Text2"));
            rows.Children.Add(Ui.Space(head,8,5,8,6));
            bool showSlots = live.CanSelect || (live.Pending != null && live.Pending.From > 0 && live.Pending.Destination > 0);
            if (!showSlots && (seen != "" || text.Busy || live.Reading || text.Unknown || live.Status == Connection.Failed))
                rows.Children.Add(Ui.Space(Ui.Copy(text.State,12,"Text2"),8,4,8,8));
            for (int i=1; showSlots && i<=3; i++)
            {
                int n = i;
                bool current = live.CanSelect && text.Mode == i;
                string note = current ? Lang.T("当前") : live.CanSelect ? (live.PreviousSlot==n ? Lang.T("上次") : "") :
                    live.Pending.Destination==n ? Lang.T("等待确认") : "";
                bool named = text.Alias(n).Length != 0;
                Item("tray"+n,named ? text.Alias(n) : "EQ"+n,note,live.CanSelect,() => {
                    dismiss();
                    live.Select(seen,n);
                }, current,named ? "EQ"+n : "");
            }
            rows.Children.Add(Ui.Divider(4,4));
            // The menu can open between issuing a switch and its readback.
            // Keep every command at the same height until that readback arrives.
            if (live.CanPower || showSlots)
                Item("tray-power",!showSlots && text.Mode == 0 ? (live.RestoreSlot != 0 ? Lang.T("开启均衡 · EQ")+live.RestoreSlot : Lang.T("选择档位并开启均衡…")) : Lang.T("关闭均衡…"),
                    "",live.CanPower,() => { if (text.Key == seen) actions.Power(); });
            Item("tray-bar",barVisible ? Lang.T("收起桌面小条") : Lang.T("在桌面显示小条"),"",true,actions.ToggleWidget);
            rows.Children.Add(Ui.Divider(4,4));
            Item("open",Lang.T("打开音色盘面板"),"",true,actions.Show);
            Item("tray-tune",Lang.T("调音台"),"",true,actions.Tune);
            Item("tray-share",Lang.T("分享中心"),"",true,actions.Share);
            Item("tray-settings",Lang.T("设置…"),"",true,actions.Settings);
            Item("tray-quit",Lang.T("退出音色盘…"),live.Locked ? text.DisabledReason : "",!live.Locked,actions.Exit);
            var focus = items.FirstOrDefault(i => i.IsEnabled && Ui.Id(i) == "tray"+text.Mode) ?? items.First(i => Ui.Id(i)=="open");
            Menu.Content(Ui.Space(Ui.Scroll(rows),6,6,6,6),Ui.Id(focus));
        }

        void Item(string id,string title,string note,bool enabled,Action run,bool active=false,string code="")
        {
            var buttonTitle = Ui.Text(title,13,"Text");
            var inner = new DockPanel();
            bool slot=id=="tray1" || id=="tray2" || id=="tray3";
            if (slot || note.Length != 0)
            {
                var reason = Ui.Space(Ui.Text(note,11,active?"Text":"Text2",active),6);
                reason.TextAlignment=TextAlignment.Right;
                if (slot) reason.MinWidth=Lang.English ? 48 : 46;
                DockPanel.SetDock(reason,Dock.Right);
                inner.Children.Add(reason);
            }
            if (code.Length != 0) inner.Children.Add(Ui.Space(Ui.Text(code,11,"Text2"),0,0,8));
            inner.Children.Add(buttonTitle);
            var b = Ui.Button(id,(code+" "+title).Trim(),run,"Action",inner);
            b.ToolTip = (code+" "+title).Trim() + (note.Length == 0 ? "" : " · "+note);
            ToolTipService.SetShowOnDisabled(b,true);
            b.Height = Compact ? 30 : 35;
            b.Padding = new Thickness(10,0,10,0);
            b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            b.IsEnabled = enabled;
            AutomationProperties.SetItemStatus(b,note);
            items.Add(b);
            rows.Children.Add(b);
        }

        void Keys(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape || e.Key == Key.Tab) { dismiss(); e.Handled = true; return; }
            int n = Ui.SlotKey(e.Key);
            if (Keyboard.Modifiers != ModifierKeys.None || e.IsRepeat) return;
            if (e.Key == Key.Back && text.Live.CanCompare)
            {
                string seen = key;
                int currentSlot = text.Mode, previous = text.Live.PreviousSlot;
                dismiss();
                text.Live.Compare(seen,currentSlot,previous);
                e.Handled = true;
                return;
            }
            if (n > 0 && text.Live.CanSelect)
            {
                string seen = key;
                dismiss();
                text.Live.Select(seen,n);
                e.Handled = true;
                return;
            }
            var enabled = items.Where(b => b.IsEnabled).ToList();
            if (enabled.Count == 0) return;
            int current = enabled.IndexOf(Keyboard.FocusedElement as Button);
            switch (e.Key)
            {
                case Key.Up: n = (current+enabled.Count-1)%enabled.Count; break;
                case Key.Down: n = (current+1)%enabled.Count; break;
                case Key.Home: n = 0; break;
                case Key.End: n = enabled.Count-1; break;
                default: return;
            }
            enabled[n].Focus();
            e.Handled = true;
        }
    }

    internal sealed class TrayToast
    {
        internal readonly Surface Toast;
        readonly Action open;
        readonly Theme theme;
        internal TrayToast(Theme style,Action show)
        {
            theme = style;
            open = show;
            Toast = new Surface(SurfaceKind.Toast,style,304,"音色盘 · 耳放状态");
        }

        internal void Show(string label,string note,string tone)
        {
            string color = theme.Contrast ? "Text" : tone == "Ok" ? "#3DBE7B" : tone == "Unknown" ? "#9B7BE6" : "#F5A623";
            var icon = tone == "Pending" ? Ui.Spinner(theme,15,color) :
                Ui.Glyph(tone == "Ok" ? Art.Check : tone == "Unknown" ? Art.Eye : Art.Warning,15,color);
            icon.VerticalAlignment = VerticalAlignment.Top;
            var panel = new DockPanel();
            panel.Children.Add(Ui.Space(icon,0,3,9));
            panel.Children.Add(Ui.Stack(Ui.Copy(label,13,"Text",true),Ui.Space(Ui.Copy(note,11.5),0,1)));
            var action = Ui.Button("toast",label+" "+note,open,"Action",panel);
            action.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            action.Focusable = false;
            action.Padding = new Thickness(12,9,12,9);
            Ui.Live(action,label+" "+note);
            var plate = Ui.Box(action,null,color,null);
            plate.BorderThickness = new Thickness(4,0,0,0);
            plate.CornerRadius = new CornerRadius(9);
            Toast.Content(plate,"toast");
        }
    }
}

using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Automation;

namespace PocketEQ
{
    internal sealed partial class PanelView
    {
        FrameworkElement Block(string title, string note, string tone, string icon, Button action)
        {
            var wait = icon == null ? Ui.Spinner(theme,20) : Ui.Glyph(icon,19,tone);
            var disc = Ui.Box(wait,tone == "Text3" ? "SurfaceHover" : tone+"Soft",null,"Pill");
            disc.Width = disc.Height = 46;
            disc.HorizontalAlignment = HorizontalAlignment.Center;
            var head = Ui.Center(Ui.Text(title,21,"Text",true,true));
            var message = Ui.Center(Ui.Copy(note,12.5));
            message.MaxWidth = 292;
            Ui.Live(message,title+"。"+note);
            var panel = Ui.Stack(disc,Ui.Space(head,0,8),note.Length == 0 ? null : Ui.Space(message,0,3));
            if (action != null)
            {
                action.MinWidth = 120;
                action.HorizontalAlignment = HorizontalAlignment.Center;
                panel.Children.Add(Ui.Space(action,0,13));
            }
            return Ui.Space(panel,9,18,9,action == null ? 24 : 14);
        }

        FrameworkElement Disconnected()
        {
            if (text.Busy)
                return Block(Lang.T("耳放被占用"), (text.Unknown ? Lang.T("上次操作结果未知。音色盘不会自动重发。") : "") +
                    Lang.T("请关闭占用设备的程序后重试。"),
                    "Warn",Art.Warning, Ui.Button("retry",Lang.T("重试"),live.Refresh,"Primary"));
            if (live.Status == Connection.Failed)
                return Block(Lang.T("暂时无法读取"),live.Current.Error+Lang.T("。请检查设备后重试。"),"Warn",Art.Warning,Ui.Button("retry",Lang.T("重试"),live.Refresh,"Primary"));
            if (live.Status == Connection.Choose)
                return Block(Lang.T("选择一台耳放"),Lang.F("已找到 {0} 台 DX1 II。",live.Current.Found.Count),"Text3",Art.Plug,
                    Ui.Button("choose",Lang.T("选择设备"), actions.ShowDevices, "Primary"));
            bool other = live.Current.Found.Count > 0;
            string what = text.Unknown ? Lang.T("正在等原耳放接入") : Lang.T("耳放未连接");
            string note = text.Unknown ? Lang.F("{0} 在等待确认时断开，{1}的结果未知。音色盘不会自动重发。",
                text.UnitLabel,text.Change(live.Uncertain)) :
                live.Selected == null ? Lang.T("请用 USB 线连接 DX1 II。") :
                text.UnitLabel + Lang.T(" 已断开，请重新连接。");
            return Block(what,note,text.Unknown ? "Unknown" : "Text3",text.Unknown ? Art.Eye : Art.Plug,
                other ? Ui.Button("choose",Lang.T("改控其他耳放"), actions.ShowDevices,"Primary") : null);
        }

        FrameworkElement Bypass()
        {
            int slot = live.RestoreSlot;
            bool known = slot != 0;
            var head = Ui.Row(Ui.Glyph(Art.Power,22,"Text2"), Ui.Space(Ui.Text(Lang.T("直通"),24,"Text",true),10));
            var enable = Ui.Button("enable",known ? Lang.T("开启均衡 · ")+text.ModeName(slot) : Lang.T("选择档位并开启均衡…"),actions.Power,"Primary");
            enable.ToolTip = known ? Lang.T("恢复本次连接的 ") + text.ModeName(slot) : Lang.T("先确认目标档位");
            var other = known ? Ui.Small("enable-other",Lang.T("选择其他档位"),actions.ChooseSlot,"Action") : null;
            var body = Ui.Stack(head,
                !known && text.Prefs.WasExternal(text.Key) ? Ui.Space(Ui.Copy(Lang.T("上次使用的外部配置无法恢复。")),0,8) : null,
                Ui.Space(enable,0,14),other == null ? null : Ui.Space(other,0,6));
            return Ui.Space(Ui.Box(body,"BgSunken","Border","Row",14),0,0,0,6);
        }

        FrameworkElement Recovery()
        {
            Unit survivor = live.Current.Found.FirstOrDefault(u => u.Key != text.Key);
            if (survivor == null) return Disconnected();
            string other = text.UnitName(survivor);
            var panel = Ui.Stack(Ui.Text(Lang.T("切换没有完成"),19,"Text",true),
                Ui.Space(Ui.Copy(Lang.F("{0} 在等待确认时断开。音色盘没有把这条指令转给 {1}。",text.UnitLabel,other),12.5),0,5,0,10));
            var old = Ui.Stack(Ui.Between(Ui.Text(text.UnitLabel,13,"Text",true),Ui.Text(Lang.T("已断开"),11,"Text2",true)),
                Ui.Space(Ui.Copy(Lang.T("操作    ")+text.Change(live.Uncertain),12),0,8),
                Ui.Space(Ui.Text(Lang.T("结果    未知"),12,"Unknown",true),0,4));
            var fresh = Ui.Stack(Ui.Between(Ui.Text(other,13,"Text",true),Ui.Text(Lang.T("已接入"),11,"AccentText",true)),
                Ui.Space(Ui.Text(Lang.T("尚未受控"),12,"Warn",true),0,8),
                Ui.Space(Ui.Copy((survivor.Port.Length == 0 ? "" : "USB "+survivor.Port+" · ")+Lang.T("选择后读取")),0,4));
            panel.Children.Add(Ui.Box(old,"BgSunken","Border","Card",12));
            panel.Children.Add(Ui.Space(Ui.Box(fresh,"BgRaised","Accent","Card",12),0,8));
            bool many = live.Current.Found.Count > 1;
            var move = Ui.Button("change-control",many ? Lang.T("选择另一台耳放") : Lang.T("改控 ")+other,() => {
                if (many) actions.ShowDevices(); else actions.Control(survivor.Key);
            },"Primary");
            panel.Children.Add(Ui.Space(move,0,11));
            panel.Children.Add(Ui.Space(Ui.Button("wait",Lang.T("先等 ")+text.UnitLabel,live.WaitForOriginal),0,7));
            panel.Children.Add(Ui.Space(Ui.Copy(Lang.T("改控只读取当前状态，不会切档。"),11),0,7));
            return panel;
        }

        FrameworkElement DeviceList()
        {
            var veil = new Grid { Background = Brushes.Transparent };
            var list = Ui.Stack();
            var close = Ui.Icon("devices-close",Lang.T("关闭设备列表"),Art.Close,actions.CloseDevices,12);
            close.Width = close.Height = 32;
            list.Children.Add(Ui.Between(Ui.Text(Lang.T("受控设备"),14,"Text",true),close));
            if (live.Selected != null && !live.Online)
                list.Children.Add(Ui.Space(Ui.Copy(text.UnitLabel+Lang.T("    已断开 · ")+(text.Unknown?Lang.T("结果未知"):Lang.T("原受控设备"))),0,5,0,5));
            if (live.Current.Found.Count == 0)
                list.Children.Add(Ui.Space(Ui.Copy(Lang.T("没有找到耳放。请检查 USB 数据线。")),0,9,0,9));
            foreach (var item in live.Current.Found)
            {
                Unit device = item;
                bool selected = text.Key == item.Key;
                string name = text.UnitName(item);
                string port = item.Port.Length == 0 ? "USB" : "USB "+item.Port;
                string status = port+" · "+(!selected ? Lang.T("选择后读取") : live.CanPower ? text.ModeName(text.Mode) : text.State);
                var heading = Ui.Stack(Ui.Text(name,13,"Text",true),Ui.Space(Ui.Text(status,11,"Text2"),0,2));
                var row = Ui.Between(heading,Ui.Space(Ui.Text(selected ? Lang.T("受控") : Lang.T("改控"),12,"AccentText",true),8));
                var button = Ui.Button("control-"+item.Key,name+" "+status,() => {
                    if (selected) actions.CloseDevices(); else actions.Control(device.Key);
                }, "Action",row);
                button.ToolTip = name+" · "+status;
                button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                button.Padding = new Thickness(10,8,10,8);
                button.IsEnabled = selected || !live.Locked;
                if (selected) Ui.Colorize(button,Control.BackgroundProperty,"BgSunken");
                list.Children.Add(Ui.Space(button,0,3));
            }
            var flyout = Ui.Box(Ui.Scroll(list),"BgRaised","BorderStrong","Card",12);
            flyout.MaxHeight = Math.Min(370,Math.Max(170,Panel.HeightLimit-78));
            flyout.Width = 290;
            flyout.VerticalAlignment = VerticalAlignment.Top;
            flyout.HorizontalAlignment = HorizontalAlignment.Right;
            flyout.Effect = new System.Windows.Media.Effects.DropShadowEffect { ShadowDepth=3, BlurRadius=12,Opacity=.25, Direction=270 };
            veil.Children.Add(Ui.Space(flyout,0,theme.Radio ? 57 : 52,14,10));
            veil.MouseLeftButtonDown += (s,e) => { if (e.OriginalSource == veil) { actions.CloseDevices(); e.Handled = true; } };
            KeyboardNavigation.SetTabNavigation(flyout,KeyboardNavigationMode.Cycle);
            return veil;
        }
    }
}

using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Automation;

namespace PocketEQ
{
    internal sealed class MiniBar
    {
        internal readonly Surface Bar;
        internal readonly Border Grip;
        readonly StateText text;
        readonly Theme style;
        readonly Commands actions;
        readonly DockPanel content;
        readonly Grid emblem=new Grid { IsHitTestVisible=false };
        StackPanel choices;

        internal MiniBar(StateText labels, Theme theme, Commands commands)
        {
            text = labels;
            style = theme;
            actions = commands;
            Bar = new Surface(SurfaceKind.Bar,theme,500,"音色盘 · 桌面小条");
            emblem.Children.Add(Ui.Mark(26));
            Grip = Ui.Identify(Ui.Box(emblem,"#00000000"),"handle","");
            Grip.Width = 34;
            Grip.Height = 36;
            Grip.Cursor = Cursors.SizeAll;
            Grip.MouseLeftButtonDown += (s,e) => { if (e.ClickCount == 2) { actions.Show(); e.Handled = true; } };
            content = Ui.Space(new DockPanel { VerticalAlignment = VerticalAlignment.Center },4,0,5);
            content.Children.Add(Grip);
            Bar.Body.Children.Add(content);
            Draw();
        }

        internal void Draw()
        {
            AutomationProperties.SetName(content,Lang.T("音色盘 · 快速切档"));
            AutomationProperties.SetName(Grip,Lang.T("拖动移动小条，双击打开面板"));
            Grip.ToolTip = Lang.T("拖动移动小条 · 双击打开面板");
            var live = text.Live;
            var request = live.Pending;
            string key = text.Key;
            if (choices != null) content.Children.Remove(choices);
            choices = Ui.Row();
            content.Children.Add(choices);
            Bar.View.Topmost = text.Prefs.Pin;
            Bar.Shell.BorderThickness = style.Radio ? new Thickness(2,4,2,2) : new Thickness(1);
            Bar.Shell.BorderBrush = style.Brush(style.Radio ? "Accent" : "Border");
            bool powerPending = request != null && (request.Destination == 0 || request.From == 0);
            if (emblem.Children.Count>1) emblem.Children.RemoveAt(1);
            if (live.CanSelect || (request != null && !powerPending))
            {
                // Each target has the same fixed geometry throughout a request.
                // Keep feedback on the record so no status can move a label.
                if (request!=null) emblem.Children.Add(Ui.Spinner(style,31));
                double available = Math.Min(Bar.Width,Bar.WidthLimit) - Grip.Width - content.Margin.Left - content.Margin.Right
                    - Bar.Shell.BorderThickness.Left - Bar.Shell.BorderThickness.Right;
                double limit=Math.Max(34,Math.Floor(available/3)-3);
                double padding=Math.Max(1,Math.Min(12,Math.Floor((limit-32)/2)));
                double labelLimit = Math.Min(96,limit-2*padding);
                var names = Enumerable.Range(1,3).Select(i=>text.Alias(i).Length==0 ? "EQ"+i : text.Alias(i)).ToArray();
                var widths=names.Select(MeasureLabel).ToArray();
                if (names.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=3 || widths.Max()>labelLimit)
                {
                    for(int i=1;i<=3;i++) names[i-1]=labelLimit<52 || text.Alias(i).Length==0 ?
                        "EQ"+i : i+" · "+names[i-1];
                    widths=names.Select(MeasureLabel).ToArray();
                }
                double width=Math.Min(limit,Math.Max(58,Math.Min(labelLimit,widths.Max())+2*padding));
                for (int i=1; i<=3; i++)
                {
                    int slot = i;
                    bool active = live.CanSelect && text.Mode == slot;
                    bool target = request != null && request.Destination == slot;
                    string title = text.ModeName(i) + (active ? Lang.T(" · 正在使用") : target ? Lang.T(" · 等待确认") : "");
                    var label = Ui.Text(names[i-1],13.5,active ? "TextOnActive" : target ? "Warn" : "Text",true);
                    var button = Pill("mini"+i,title,() => { if (live.CanSelect) live.Select(key,slot); },label);
                    button.MinWidth=button.Width=width;
                    button.Padding=new Thickness(padding,0,padding,0);
                    button.IsEnabled = live.CanSelect;
                    if (target || active) button.Opacity=1;
                    if (active || target) button.Background = style.Brush(active ? "SurfaceActive" : "WarnSoft");
                    AutomationProperties.SetItemStatus(button,active ? Lang.T("正在使用") : target ? Lang.T("等待确认") : "");
                    choices.Children.Add(button);
                }
            }
            else
            {
                bool wait = live.Locked;
                bool off = live.CanPower && text.Mode == 0;
                string title = live.Reading ? Lang.T("正在读取…") : powerPending ? (request.Destination == 0 ? Lang.T("正在关闭均衡…") : Lang.T("正在开启均衡…")) :
                    off ? Lang.T("直通 · 均衡已关闭") : text.Unknown ? (live.Status == Connection.Recovery ? Lang.T("切换没有完成") : Lang.T("结果未知")) :
                    live.Status == Connection.Choose ? Lang.T("请选择耳放") : text.Busy ? Lang.T("耳放被占用") : live.Status == Connection.Failed ? Lang.T("读取失败") : Lang.T("耳放未连接");
                var note = Ui.Row(wait ? (UIElement)Ui.Spinner(style,13) : Ui.Dot(text.Dot),
                    Ui.Space(Ui.Text(title,12.5,wait || off ? "Warn" : text.Unknown ? "Unknown" : "Text2",true),7));
                choices.Children.Add(Ui.Space(note,7,0,10));
                if (!wait && (off || text.Unknown || live.Status != Connection.Offline || live.Current.Choose))
                {
                    string action = off ? (live.RestoreSlot != 0 ? Lang.T("开启均衡") : Lang.T("选择档位…")) : Lang.T("打开面板");
                    var b = Pill("mini-action",action,off ? actions.Power : actions.Show,
                        Ui.Text(action,12.5,"ActionText",true));
                    b.Background = style.Brush("ActionBg");
                    choices.Children.Add(b);
                }
            }
            Bar.Fit();
        }

        double MeasureLabel(string value)
        {
            var label=Ui.Text(value,13.5,null,true);
            label.FontFamily=Bar.View.FontFamily;
            label.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
            return Math.Ceiling(label.DesiredSize.Width)+1;
        }

        static Button Pill(string id, string title, Action work, FrameworkElement element)
        {
            var b = Ui.Button(id,title,work,"Action",element);
            b.Tag = "Pill";
            b.Padding = new Thickness(13,0,13,0);
            b.MinWidth = 58;
            b.Height = 36;
            b.Focusable = false;
            b.IsTabStop = false;
            b.ToolTip = title;
            return Ui.Space(b,2);
        }
    }
}

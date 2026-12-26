using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;

namespace PocketEQ
{
    internal enum DialogKind { None, Off, Enable, Rename, Quit, Goodbye }

    internal sealed class Dialogs
    {
        internal readonly Surface Dialog;
        internal DialogKind Kind { get; private set; }
        internal Request Permit { get; private set; }
        internal string EditingKey { get; private set; }
        internal string ReturnId;
        internal Action Cancel, ConfirmPower, ConfirmExit, CloseApp, Reopen, ReturnTuning;
        internal Action<int,string> Rename;
        internal Action<int> EnableSlot;
        readonly StateText text;
        readonly Theme theme;
        internal Dialogs(StateText labels,Theme style)
        {
            text = labels;
            theme = style;
            Dialog = new Surface(SurfaceKind.Dialog,theme,424,Product.Name);
            Dialog.View.PreviewKeyDown += (s,e) =>
            {
                if (e.Key == Key.Escape)
                {
                    e.Handled = true;
                    if (Kind == DialogKind.Goodbye) CloseApp(); else Cancel();
                }
            };
        }

        internal void Clear()
        {
            Kind = DialogKind.None;
            EditingKey = "";
            Permit = null;
            Dialog.View.ClearValue(Control.FontFamilyProperty);
            Dialog.View.SetResourceReference(Control.FontFamilyProperty,"Font.Ui");
            Dialog.Restyle();
        }

        void Set(string title, DialogKind kind, double width, FrameworkElement panel,string focus)
        {
            Kind = kind;
            Dialog.View.Title = Lang.T("音色盘 · ") + title;
            Dialog.Width = width;
            Dialog.Shell.Background = theme.Brush("BgRaised");
            Ui.Identify(panel,"dialog",title);
            Dialog.Content(Ui.Scroll(Ui.Space(panel,20,20,20,16)),focus,false);
        }

        static Border Icon(string name,bool warn)
        {
            var icon = Ui.Box(Ui.Glyph(name,21,warn ? "Warn" : "Text2"),warn ? "WarnSoft" : "SurfaceHover");
            icon.CornerRadius = new CornerRadius(21);
            icon.HorizontalAlignment = HorizontalAlignment.Left;
            icon.Width = icon.Height = 42;
            return Ui.Space(icon,0,0,0,11);
        }

        static StackPanel Choices(Button left,Button right)
        {
            var buttons = Ui.Row(left,Ui.Space(right,8));
            buttons.HorizontalAlignment = HorizontalAlignment.Right;
            return Ui.Space(buttons,0,15);
        }

        internal void Off()
        {
            Permit = new Request(text.Live.Current,0);
            string title = Lang.T("关闭后，音量可能突然变大");
            var safe = Ui.Button("keep",Lang.T("保持开启"),Cancel,"Primary");
            safe.IsDefault = true;
            var warning = new DockPanel();
            warning.Children.Add(Ui.Space(Ui.Glyph(Art.Warning,16,"Warn"),0,0,9));
            warning.Children.Add(Ui.Copy(Lang.T("请先调低耳放音量，或摘下耳机。"),13,"Text",true));
            var box = Ui.Box(warning,"WarnSoft","WarnLine","Card",10);
            box.BorderThickness = new Thickness(3,0,0,0);
            var card = Ui.Stack(Icon(Art.Warning,true),Ui.Copy(title,19,"Text",true),
                Ui.Space(Ui.Copy(Permit.From == 4 ? Lang.T("当前使用外部配置。关闭后无法恢复此配置，重新开启时需选择 EQ1–3。") :
                    Lang.T("当前使用 ")+text.ModeName(Permit.From)+Lang.T("。关闭后将直通。"),12.5),0,6,0,12),box,
                Choices(Ui.Button("off-confirm",Lang.T("仍然关闭"),ConfirmPower,"Danger"),safe));
            Set(title,DialogKind.Off,424,card,"keep");
        }

        internal void ChooseSlot()
        {
            EditingKey = text.Key;
            string title = Lang.T("选择要开启的档位");
            var card = Ui.Stack(Ui.Text(title,18,"Text",true));
            if (text.Prefs.WasExternal(text.Key))
                card.Children.Add(Ui.Space(Ui.Copy(Lang.T("上次使用的外部配置无法恢复。"),12),0,6));
            for (int index=1; index<=3; index++)
            {
                int slot=index;
                string label = "EQ"+slot+(text.Alias(slot).Length==0 ? "" : "   "+text.Alias(slot));
                card.Children.Add(Ui.Space(Ui.Button("enable"+slot,label,() => EnableSlot(slot)),0,8));
            }
            var cancel = Ui.Button("cancel",Lang.T("取消"),Cancel,"Action");
            cancel.IsDefault = true;
            card.Children.Add(Ui.Space(cancel,0,8));
            Set(title,DialogKind.Enable,352,card,"cancel");
        }

        internal void Edit(int slot)
        {
            EditingKey = text.Key;
            string title = Lang.F("编辑 EQ{0} 名称",slot);
            var input = Ui.Input("alias",Lang.T("本机名称，最多 12 个字"),text.Alias(slot),96);
            var count = Ui.Text("",11,"Text2");
            var error = Ui.Copy(Lang.T("最多 12 个字"),12,"Danger",true);
            var save = Ui.Button("save",Lang.T("保存"),() => Rename(slot,input.Text.Trim()),"Primary");
            save.IsDefault = true;
            var details = Ui.Between(Ui.Copy(Lang.F("仅本机 · 留空恢复「档位 {0}」",slot),11),Ui.Space(count,12));
            var card = Ui.Stack(Ui.Space(Ui.Text(title,19,"Text",true),0,0,0,14),input,
                Ui.Space(details,0,6),error,Choices(Ui.Button("cancel",Lang.T("取消"),Cancel),save));
            Action validate = () =>
            {
                int length = Prefs.TextLength(input.Text.Trim());
                count.Text = length + " / 12";
                bool tooLong = length > 12;
                save.IsEnabled = !tooLong;
                AutomationProperties.SetHelpText(input,tooLong ? Lang.T("最多 12 个字") : Lang.T("留空恢复默认名称"));
                error.Visibility = tooLong ? Visibility.Visible : Visibility.Collapsed;
                Ui.Colorize(count,TextBlock.ForegroundProperty,tooLong ? "Danger" : "Text2");
                if (Kind == DialogKind.Rename) Dialog.Fit();
            };
            input.TextChanged += (s,e) => validate();
            input.GotKeyboardFocus += (s,e) => input.SelectAll();
            validate();
            Set(title,DialogKind.Rename,352,card,"alias");
            input.SelectAll();
        }

        internal void Exit(bool unsaved)
        {
            string title = Lang.T("退出音色盘？");
            var safe = Ui.Button("cancel",Lang.T("取消"),Cancel,"Primary");
            safe.IsDefault = true;
            var card = Ui.Stack(Icon(Art.Power,false),Ui.Text(title,19,"Text",true),
                Ui.Space(Ui.Copy(Lang.T("托盘和小条将关闭，耳放保持当前设置。"),13),0,8),
                unsaved ? Ui.Space(Ui.Copy(Lang.T("调音台有未保存的修改，退出后将丢失。"),13,"Warn",true),0,10) : null,
                unsaved ? Ui.Space(Ui.Button("return-tuning",Lang.T("返回调音台"),ReturnTuning),0,10) : null,
                Choices(Ui.Button("quit-confirm",Lang.T("退出音色盘"),ConfirmExit,"Danger"),safe));
            Set(title,DialogKind.Quit,424,card,"cancel");
        }

        internal void Goodbye(bool auto,bool other)
        {
            string state = text.Ready ? Lang.T("最后回读   ") + text.ModeName(text.Mode) : text.State;
            var title = Ui.Row(Ui.Mark(36,true),Ui.Space(Ui.Text(Lang.T("音色盘已退出"),19,"BrandInk",true),10,4));
            var restore = Ui.Button("reopen",Lang.T("重新打开音色盘"),Reopen,"Primary",Ui.Text(Lang.T("重新打开音色盘"),13,"BrandPaper",true));
            restore.Background = theme.Contrast ? theme.Brush("BrandInk") : Ui.Solid("#171411");
            var close = Ui.Button("finish",Lang.T("关闭"),CloseApp,"Action",Ui.Text(Lang.T("关闭"),13,"BrandInk",true));
            close.MinHeight = 40;
            var readout = Ui.Box(Ui.Copy(state,12,"BrandInk",true),"BrandPaper2",null,"Card",10);
            var body = Ui.Stack(title,Ui.Space(readout,0,14,0,9),
                Ui.Copy(other ? Lang.T("登录时仍启动另一版本。") :
                    auto ? Lang.T("下次登录时自动启动。") : Lang.T("下次需手动打开。"),13,theme.Contrast?"Text2":"#5E5548"),
                Ui.Space(Ui.Pair(close,restore),0,14));
            Set(Lang.T("已退出"),DialogKind.Goodbye,392,body,"finish");
            Dialog.View.FontFamily = Theme.Sans;
            Dialog.Shell.Background = theme.Contrast ? theme.Brush("BgRaised") : Ui.Solid("#FAF4E8");
            Dialog.Shell.CornerRadius = new CornerRadius(20);
        }
    }
}

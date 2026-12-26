using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;

namespace PocketEQ
{
    internal sealed partial class SettingsView
    {
        Button KeyboardRow()
        {
            bool failed = text.Hotkeys.Error.Length > 0;
            string hint = failed ? Lang.T("组合键不可用") : text.Hotkeys.Active == ShortcutScheme.Off ?
                Lang.T("仅面板和托盘") : Shortcuts.Label(text.Hotkeys.Active);
            var next = Ui.Row(Ui.Text(hint,12,failed ? "Warn" : "Text2"), Ui.Space(Ui.Glyph("M9 6L15 12 9 18",10),10));
            var link = Ui.Button("keyboard",Lang.T("快捷键与提示"),actions.Keyboard,"Action",
                Ui.Between(Ui.Text(Lang.T("快捷键与提示"),13,"Text",true),next));
            link.Height = 40;
            link.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            AutomationProperties.SetItemStatus(link,hint);
            return link;
        }

        Button Choice(ShortcutScheme scheme, string id)
        {
            bool active = scheme == text.Hotkeys.Active;
            string name = Shortcuts.Label(scheme);
            var label = Ui.Center(Ui.Text(name,12,active?"TextOnActive":"Text2",true));
            var button = Ui.Button(id,name,()=>actions.SetShortcuts(scheme),"Action",label);
            if (active) Ui.Colorize(button,Control.BackgroundProperty,"SurfaceActive");
            AutomationProperties.SetItemStatus(button,active?Lang.T("已选"):"");
            button.Height=36;
            return button;
        }

        static FrameworkElement Keys(string action, params string[] values)
        {
            var group = Ui.Row();
            foreach (var key in values)
            {
                var cap = Ui.Box(Ui.Center(Ui.Text(key,12,"Text",true)),"BgDesktopApp","Border","Control");
                cap.MinWidth=28;
                cap.Height=26;
                cap.Padding=new Thickness(6,0,6,0);
                cap.CornerRadius=new CornerRadius(5);
                group.Children.Add(Ui.Space(cap,4));
            }
            return Ui.Space(Ui.Between(Ui.Text(action,13,"Text",true),group),0,6,0,6);
        }

        internal FrameworkElement KeyboardView()
        {
            var groups = new UniformGrid { Columns=3,Rows=1 };
            groups.Children.Add(Choice(ShortcutScheme.Off,"keys-off"));
            groups.Children.Add(Choice(ShortcutScheme.CtrlAlt,"keys-alt"));
            groups.Children.Add(Choice(ShortcutScheme.CtrlShift,"keys-shift"));
            var body = Ui.Stack(Caption(Lang.T("面板与托盘菜单")),
                Keys(Lang.T("切换档位"),"1","2","3"),
                Keys(Lang.T("切回上一档"),Lang.T("退格")),
                Keys(Lang.T("选择并确认"),"↑","↓","Enter"),
                Keys(Lang.T("返回或收起"),"Esc"),
                Keys(Lang.T("在面板中重命名"),"F2"),
                Keys(Lang.T("在面板中接收预设"),"Ctrl","V"),
                Ui.Divider(8,0), Caption(Lang.T("全局快捷键")),
                Ui.Box(groups,"BgSunken","Border","Card",4));
            if (text.Hotkeys.Error!="")
            {
                var message=Ui.Copy(text.Hotkeys.Error,12,"Warn",true);
                Ui.Live(message,text.Hotkeys.Error);
                body.Children.Add(Ui.Space(message,0,8));
            }
            string prefix = text.Hotkeys.Active==ShortcutScheme.Off ? Lang.T("组合键") : Shortcuts.Label(text.Hotkeys.Active);
            body.Children.Add(Ui.Space(Keys(Lang.T("切换档位"),prefix,"1 / 2 / 3"),0,12,0,6));
            body.Children.Add(Keys(Lang.T("切回上一档"),prefix,"4"));
            body.Children.Add(Ui.Divider());
            body.Children.Add(Setting("quiet-switches",Lang.T("切档时仅提示异常"),prefs.QuietSwitches,() => {
                prefs.QuietSwitches=!prefs.QuietSwitches; actions.PreferencesChanged();
            }));
            return body;
        }
    }
}

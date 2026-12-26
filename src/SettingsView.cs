using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;

namespace PocketEQ
{
    internal sealed partial class SettingsView
    {
        readonly StateText text;
        readonly Prefs prefs;
        readonly Theme theme;
        readonly Commands actions;
        readonly Startup startup;
        readonly IDesktop desktop;
        bool? skinsExpanded;

        internal SettingsView(StateText labels, Theme style, Commands commands, Startup boot, IDesktop host)
        {
            text = labels;
            prefs = labels.Prefs;
            theme = style;
            actions = commands;
            startup = boot;
            desktop = host;
        }

        void SetTheme(string key)
        {
            prefs.Theme = key;
            theme.Apply(prefs);
            actions.PreferencesChanged();
        }

        void Open(string path)
        {
            try { desktop.Open(path); }
            catch (Exception) { actions.Warning(Lang.T("无法打开，请检查文件和默认应用。")); }
        }

        static TextBlock Caption(string label)
        {
            return Ui.Space(Ui.Text(label,12,"Text2",true),0,10,0,5);
        }

        internal FrameworkElement Navigation(bool keyboard)
        {
            string title = keyboard ? Lang.T("快捷键与提示") : Lang.T("设置");
            var back = Ui.Icon(keyboard ? "keyboard-back" : "back",keyboard ? Lang.T("返回设置") : Lang.T("返回面板"),Art.Back,actions.Back,14);
            var head=Ui.Row(back,Ui.Text(title,18,"Text",true));
            if (keyboard) return head;
            var language=Ui.Small("language",prefs.English ? "中文" : "English",() => {
                prefs.English=!prefs.English;
                actions.PreferencesChanged();
            });
            return Ui.Between(head,language);
        }

        FrameworkElement Setting(string id, string label, bool check, Action change)
        {
            var toggle = Ui.Switch(id,label,check,change);
            toggle.Width=double.NaN;
            toggle.HorizontalAlignment=HorizontalAlignment.Stretch;
            toggle.Content=Ui.Text(label,13,"Text",true);
            return toggle;
        }

        internal FrameworkElement Build()
        {
            var body = Ui.Stack(Caption(Lang.T("本机档位名称")));
            if (text.Key == "") body.Children.Add(Ui.Copy(Lang.T("请先连接并选择耳放。")));
            else
            {
                string key = text.Key;
                for (int i=1; i<=3; i++)
                {
                    int n = i;
                    var label = Ui.Text("EQ"+i,12,"Text2",true);
                    label.FontFamily = Theme.Mono;
                    label.Width = 38;
                    bool named = text.Alias(i).Length > 0;
                    var name = Ui.Text(named ? text.Alias(i) : Lang.T("添加名称"),13,named ? "Text" : "Text2",named);
                    var line = new DockPanel();
                    line.Children.Add(Ui.Space(RecordArt.Disc(i,24),0,0,10));
                    line.Children.Add(label);
                    line.Children.Add(name);
                    var edit = Ui.Button("rename"+n,Lang.F("给{0}改名",text.ModeName(n)),
                        () => { if (text.Key == key) actions.Rename(n); },
                        "Action",Ui.Between(line,Ui.Space(Ui.Glyph(Art.Pencil,14,"Text2"),8,0,10)));
                    edit.Height=38;
                    edit.ToolTip=AutomationProperties.GetName(edit);
                    edit.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                    body.Children.Add(edit);
                    body.Children.Add(Ui.Divider(0,0));
                }
            }
            body.Children.Add(KeyboardRow());
            body.Children.Add(Caption(Lang.T("外观")));
            if (theme.Contrast)
                body.Children.Add(Ui.Text(Lang.T("已跟随 Windows 高对比度设置"),13,"Text",true));
            else AddAppearance(body);
            AddDesktopSettings(body);
            return body;
        }

        void AddAppearance(StackPanel body)
        {
            string[] ids = { "Auto", "Sleeve", "Night", "Radio" };
            string[] names = { Lang.T("跟随系统"), Lang.T("纸套"), Lang.T("夜场"), Lang.T("电台") };
            var group = new UniformGrid { Rows=1, Columns=4 };
            for (int i=0; i<4; i++)
            {
                string id = ids[i];
                bool on = prefs.Theme == id;
                var caption = Ui.Center(Ui.Text(names[i],12.5,on ? "TextOnActive" : "Text2",true));
                var option = Ui.Button("theme-"+id,names[i],() => SetTheme(id),"Action",caption);
                option.Height = 34;
                if (on) Ui.Colorize(option,Control.BackgroundProperty,"SurfaceActive");
                AutomationProperties.SetItemStatus(option,on ? Lang.T("已选") : "");
                group.Children.Add(option);
            }
            body.Children.Add(Ui.Box(group,"BgSunken","Border","Card",4));
            var extras = Ui.Stack();
            foreach (var extra in theme.External)
            {
                var skin = extra;
                bool selected=prefs.Theme==skin.Id;
                var pick=Ui.Small("skin-"+skin.Id,skin.Caption,()=>SetTheme(skin.Id));
                if (selected)
                {
                    Ui.Colorize(pick,Control.BackgroundProperty,"SurfaceActive");
                    Ui.Colorize(pick,Control.ForegroundProperty,"TextOnActive");
                    Ui.Colorize(pick,Control.BorderBrushProperty,"SurfaceActive");
                }
                AutomationProperties.SetItemStatus(pick,selected ? Lang.T("已选") : "");
                extras.Children.Add(Ui.Space(pick,0,2,0,4));
            }
            extras.Children.Add(Ui.Pair(Ui.Small("skin-dir",Lang.T("打开皮肤目录"),() => Open(Path.Combine(Asset.Root,"Skins"))),
                Ui.Small("skin-refresh",Lang.T("刷新列表"),() => { theme.Reload(); SetTheme(prefs.Theme); })));
            if (theme.BadSkins > 0) extras.Children.Add(Ui.Copy(Lang.F("已忽略 {0} 个无效皮肤。",theme.BadSkins),11,"Warn"));
            var fold = Ui.Identify(new Expander { Header = Ui.Text(Lang.T("更多皮肤"),12,"Text2",true), Content = Ui.Space(extras,0,6),
                IsExpanded = skinsExpanded ?? prefs.Theme.StartsWith("custom/",StringComparison.Ordinal) }, "extra-skins",Lang.T("更多皮肤"));
            fold.SetResourceReference(FrameworkElement.StyleProperty,"MoreSkins");
            fold.Expanded += (s,e) => skinsExpanded = true;
            fold.Collapsed += (s,e) => skinsExpanded = false;
            body.Children.Add(Ui.Space(fold,0,3));
        }

        void AddDesktopSettings(StackPanel body)
        {
            body.Children.Add(Caption(Lang.T("启动与桌面")));
            if (startup.OtherCopy)
            {
                body.Children.Add(Ui.Text(Lang.T("登录时启动的是另一版本"),13,"Text",true));
                var move=Ui.Small("startup-here",Lang.T("改用此版本"),()=>{ startup.Set(true); actions.PreferencesChanged(); });
                var remove=Ui.Small("startup-off",Lang.T("关闭自启"),()=>{ startup.Set(false); actions.PreferencesChanged(); });
                body.Children.Add(Ui.Space(Ui.Pair(move,remove),0,6,0,8));
            }
            else body.Children.Add(Setting("autostart",Lang.T("登录 Windows 后自动启动"),startup.Enabled,() => {
                startup.Set(!startup.Enabled); actions.PreferencesChanged();
            }));
            if (!string.IsNullOrEmpty(startup.Error) && startup.Error != text.LocalIssue) body.Children.Add(Ui.Copy(startup.Error,11.5,"Warn",true));
            body.Children.Add(Ui.Divider(0,0));
            if (startup.Enabled && !startup.OtherCopy)
            {
                body.Children.Add(Ui.Space(Setting("quiet",Lang.T("自动启动时只显示托盘图标"),prefs.Quiet,() => {prefs.Quiet=!prefs.Quiet; actions.PreferencesChanged();}),16));
                body.Children.Add(Ui.Divider(0,0));
            }
            body.Children.Add(Setting("widget",Lang.T("在桌面显示小条"),prefs.Mini,actions.ToggleWidget));
            if (prefs.Mini) body.Children.Add(Ui.Space(Setting("pin",Lang.T("小条置顶"),prefs.Pin,() => {prefs.Pin=!prefs.Pin; actions.PreferencesChanged();}),16));
            body.Children.Add(Ui.Divider(0,0));
            body.Children.Add(Setting("motion",Lang.T("减弱动效"),prefs.ReducedMotion,() => {
                prefs.ReducedMotion=!prefs.ReducedMotion; theme.Apply(prefs); actions.PreferencesChanged();
            }));
            body.Children.Add(Ui.Divider(4,9));
            var quit = Ui.Small("quit",Lang.T("退出音色盘…"),actions.Exit,"Danger");
            quit.IsEnabled = !text.Live.Locked;
            var guide = Ui.Small("guide",Lang.T("使用说明"),() => Open(Path.Combine(Asset.Root,prefs.English?"Guide.en.txt":"Guide.txt")));
            body.Children.Add(Ui.Pair(guide,quit));
            if (!quit.IsEnabled) body.Children.Add(Ui.Copy(Lang.T("操作完成后可退出。"),11));
            body.Children.Add(Ui.Divider(11,7));
            var author = Ui.Button("author","不愧是高高 · @bygaogao",() => Open(Product.Profile),"Action",
                Ui.Text("不愧是高高 · @bygaogao  ↗",12,"AccentText",true));
            author.HorizontalAlignment = HorizontalAlignment.Left;
            author.MinHeight = 32;
            body.Children.Add(Ui.Between(author,Ui.Text(Product.DisplayVersion,11,"Text2")));
        }
    }
}

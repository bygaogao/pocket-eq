using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Markup;
using System.Windows.Shapes;

namespace PocketEQ
{
    // The component factory owns visual structure. Neither templates nor skins have access to USB.
    internal sealed partial class Components
    {
        internal readonly Window Window;
        internal Components()
        {
            using (var stream = Asset.Get("Widget.xaml"))
                Window = (Window)XamlReader.Load(stream);
            Window.Title = Product.Title;
            using (var stream = Asset.Get("Controls.xaml"))
                Window.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Load(stream));
        }

        internal T Find<T>(string id)
            where T : class
        {
            return (T)Window.FindName(id);
        }

        internal Button Btn(string name)
        {
            return Find<Button>(name);
        }

        internal Panel Rows
        {
            get
            {
                return Find<StackPanel>("Rows");
            }
        }

        internal Panel Compact
        {
            get
            {
                return Find<Panel>("Compact");
            }
        }

        internal void Apply(Skin s)
        {
            foreach (var pair in s.Values)
                Window.Resources[pair.Key] = pair.Value;
            var rad = ((CornerRadius)s.Values["WindowRadius"]).TopLeft;
            Find<Border>("Top").CornerRadius = new CornerRadius(Math.Max(0, rad - 1), Math.Max(0, rad - 1), 0, 0);
            Find<Path>("ThemeIcon").Data = Geometry.Parse(s.Id == "Dark" ? "M15.8,11.7 A7.4,7.4 0 1 1 7,2 A6.8,6.8 0 0 0 15.8,11.7 Z" : "M9,5.3 A3.7,3.7 0 1 1 8.99,5.3 M9,1 V2.3 M9,15.7 V17 M1,9 H2.3 M15.7,9 H17 M3.3,3.3 L4.2,4.2 M13.8,13.8 L14.7,14.7 M3.3,14.7 L4.2,13.8 M13.8,4.2 L14.7,3.3");
        }

        internal static void Select(Button b, bool yes)
        {
            AutomationProperties.SetItemStatus(b, yes ? "已选" : "");
        }

        internal void Header(bool home, string text, bool compact)
        {
            Find<Path>("MenuIcon").Data = Geometry.Parse(home ? "M3,5 H15 M3,9 H15 M3,13 H15" : "M15,9 H3 M9,3 L3,9 L9,15");
            Btn("ContextAction").Visibility = Visibility.Collapsed;
            Btn("Menu").ToolTip = home ? "菜单" : "返回";
            AutomationProperties.SetName(Btn("Menu"), home ? "菜单" : "返回");
            Find<TextBlock>("Section").Text = text;
            Rows.Children.Clear();
            Compact.Children.Clear();
            Btn("Enabled").Visibility = home && !compact ? Visibility.Visible : Visibility.Collapsed;
            Find<Border>("Card").Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
            Compact.Visibility = compact ? Visibility.Visible : Visibility.Collapsed;
            Find<ScrollViewer>("List").ScrollToTop();
            Hint(null);
        }

        internal void Hint(string text, bool warning = true)
        {
            var v = Find<TextBlock>("Hint");
            v.Text = text ?? "";
            v.SetResourceReference(TextBlock.ForegroundProperty, warning ? "Warn" : "Accent");
            v.Visibility = String.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
            var mini = Find<TextBlock>("MiniHint");
            mini.Text = v.Text;
            mini.Visibility = Compact.Visibility == Visibility.Visible ? v.Visibility : Visibility.Collapsed;
        }

        internal void Status(Snapshot state, bool writing)
        {
            bool on = state.Connected, multi = state.Found.Count > 1;
            Find<Border>("Badge").SetResourceReference(Border.BackgroundProperty, on ? "Accent" : "Muted");
            Find<TextBlock>("State").Text = on ? (multi ? state.Unit.ShortID : "已连接") : (state.Choose ? "请选择" : state.Error == "" ? "检测中" : "未连接");
            Find<TextBlock>("Active").Text = writing ? "···" : !on ? "—" : state.Active == 0 ? "关" : state.Active > 3 ? "其他" : "EQ" + state.Active;
            string msg = on ? "DX1 II · " + state.Unit.ShortID : state.Error;
            Btn("Device").ToolTip = msg;
            AutomationProperties.SetName(Btn("Device"), "连接与设备 " + msg);
            Button toggle = Btn("Enabled");
            toggle.IsEnabled = on && !writing && toggle.Visibility == Visibility.Visible;
            Select(toggle, on && state.Active != 0);
            toggle.ToolTip = state.Active > 0 ? "关闭 PEQ（需确认）" : "启用 PEQ";
        }

        static TextBlock Label(string str)
        {
            return new TextBlock
            {
                Text = str,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        internal static Path CheckMark()
        {
            return new Path
            {
                Data = Geometry.Parse("M1,6 L5,10 L13,2"),
                Width = 15,
                Height = 13,
                StrokeThickness = 1.8,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        Button Add(string style, string label, Action action, Panel panel)
        {
            var b = new Button
            {
                Style = (Style)Window.FindResource(style)
            };
            AutomationProperties.SetName(b, label);
            b.Click += (s, e) => action();
            panel.Children.Add(b);
            return b;
        }

        internal Button Choice(string label, Action action, string detail = "", bool active = false)
        {
            var b = Add("Choice", label, action, Rows);
            var content = new DockPanel();
            if (active)
            {
                var check = CheckMark();
                check.SetResourceReference(Path.StrokeProperty, "Accent");
                DockPanel.SetDock(check, Dock.Right);
                content.Children.Add(check);
                b.SetResourceReference(Button.ForegroundProperty, "Accent");
                b.SetResourceReference(Button.BackgroundProperty, "Pale");
            }
            else if (!String.IsNullOrEmpty(detail))
            {
                var t = Label(detail);
                t.FontSize = 12;
                t.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
                DockPanel.SetDock(t, Dock.Right);
                content.Children.Add(t);
            }

            content.Children.Add(Label(label));
            b.Content = content;
            return b;
        }

        internal void Note(string note)
        {
            var t = Label(note);
            t.FontSize = 12;
            t.TextWrapping = TextWrapping.Wrap;
            t.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
            t.LineHeight = 19;
            t.Margin = new Thickness(5, 6, 5, 5);
            Rows.Children.Add(t);
        }

        internal TextBox Edit(int i, string initial)
        {
            var g = new DockPanel
            {
                Margin = new Thickness(5, 3, 5, 3)
            };
            var t = Label("EQ" + i);
            t.Width = 42;
            g.Children.Add(t);
            var f = new TextBox
            {
                Style = (Style)Window.FindResource("TextField"),
                MaxLength = 24,
                Text = initial
            };
            AutomationProperties.SetName(f, "EQ" + i + " 名称");
            g.Children.Add(f);
            Rows.Children.Add(g);
            return f;
        }

        internal Button Preset(int i, bool compact, Action action, Panel host = null)
        {
            var b = Add("PresetRow", "EQ" + i, action, host ?? (compact ? Compact : Rows));
            var g = new DockPanel();
            var check = CheckMark();
            check.Margin = new Thickness(compact ? 3 : 7, 0, 0, 0);
            check.SetBinding(Path.StrokeProperty, new System.Windows.Data.Binding("Foreground") { Source = b });
            DockPanel.SetDock(check, Dock.Right);
            g.Children.Add(check);
            if (compact)
            {
                b.Padding = new Thickness(8, 0, 8, 0);
                b.Margin = new Thickness(2, 0, 2, 0);
                b.Height = 39;
                b.FontSize = 12.5;
            }
            else
            {
                var code = Label("EQ" + i);
                code.FontSize = 12;
                code.FontWeight = FontWeights.SemiBold;
                code.Opacity = 0.87;
                code.FontFamily = new FontFamily("Segoe UI");
                code.Width = 43;
                g.Children.Add(code);
            }

            var t = Label("");
            g.Children.Add(t);
            b.Content = g;
            return b;
        }

        internal void ShowPreset(Button b, int i, string alias, bool compact, bool selected, bool online)
        {
            b.IsEnabled = online;
            Select(b, selected);
            var g = (DockPanel)b.Content;
            g.Children[0].Visibility = selected ? Visibility.Visible : Visibility.Collapsed;
            string label = alias.Length == 0 ? "预设 " + i : alias;
            ((TextBlock)g.Children[g.Children.Count - 1]).Text = compact ? (alias.Length == 0 ? "EQ" + i : alias) : label;
            b.ToolTip = "EQ" + i + " · " + label;
            AutomationProperties.SetName(b, "EQ" + i + " " + label);
        }

        internal void Confirm(string summary, string caption, Action accept, Action cancel)
        {
            var text = Label(summary);
            text.SetResourceReference(TextBlock.ForegroundProperty, "Secondary");
            text.FontSize = 13;
            text.TextWrapping = TextWrapping.Wrap;
            text.Margin = new Thickness(4, 11, 4, 26);
            Rows.Children.Add(text);
            var buttons = new System.Windows.Controls.Primitives.UniformGrid
            {
                Rows = 1,
                Columns = 2
            };
            Rows.Children.Add(buttons);
            var back = Add("Choice", "取消", cancel, buttons);
            back.Margin = new Thickness(3, 0, 5, 0);
            back.Content = "取消";
            back.HorizontalContentAlignment = HorizontalAlignment.Center;
            back.SetResourceReference(Button.BackgroundProperty, "Pale");
            back.SetResourceReference(Button.BorderBrushProperty, "Line");
            var ok = Add("Choice", caption, accept, buttons);
            ok.Content = caption;
            ok.Margin = new Thickness(5, 0, 3, 0);
            ok.HorizontalContentAlignment = HorizontalAlignment.Center;
            ok.SetResourceReference(Button.ForegroundProperty, "Warn");
            ok.SetResourceReference(Button.BorderBrushProperty, "Line");
        }

        internal double MeasureHeight(bool compact, bool home, bool note, Skin skin)
        {
            if (compact)
                return 138 + (note ? 27 : 0);
            // Shell, header, card, title and a small tolerance for fractional DPI pixel rounding.
            const double chrome = 18 + 2 + 59 + 22 + 21 + 37 + 5;
            Rows.Measure(new Size(304, double.PositiveInfinity));
            double body = Math.Max(3 * (skin.Row + 2), Math.Ceiling(Rows.DesiredSize.Height));
            return Math.Min(555, chrome + body + (note ? 28 : 0));
        }
    }
}

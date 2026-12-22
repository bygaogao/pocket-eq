using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Controls.Primitives;

namespace PocketEQ
{
    internal sealed partial class Components
    {
        internal const string SendIcon = "M2,9 L16,2 L10,16 L8,10 Z M8,10 L16,2";
        internal const string ImportIcon = "M9,2 V11 M5,7 L9,11 L13,7 M2,11 V14 Q2,16 4,16 H14 Q16,16 16,14 V11";
        internal const string FolderIcon = "M1.5,5 V4 Q1.5,3 3,3 H7 L9,5 H15 Q16.5,5 16.5,6 V14 Q16.5,15 15,15 H3 Q1.5,15 1.5,14 Z M2,7 H16";
        internal const string CopyIcon = "M6,6 H15 V16 H6 Z M3,12 V2 H12";
        internal const string LinkIcon = "M7,3 H3 V15 H15 V11 M9,9 L16,2 M10.5,2 H16 V7.5";
        internal const string PhotoIcon = "M2,3 H16 V15 H2 Z M3,13 L7,8 L10,11 L13,8 L16,11 M12,6 L12.3,6.3";
        internal const string GearIcon = "M3,4 H15 M3,9 H15 M3,14 H15 M6,2 V6 M12,7 V11 M7,12 V16";
        internal const string CloseIcon = "M4,4 L14,14 M14,4 L4,14";
        internal static void Token(FrameworkElement element, DependencyProperty property, string key)
        {
            element.SetResourceReference(property, key);
        }

        internal static TextBlock Line(string text, string color = "Secondary", double size = 13, bool strong = false)
        {
            var t = Label(text);
            t.FontSize = size;
            if (color != null)
                Token(t, TextBlock.ForegroundProperty, color);
            if (strong)
                t.FontWeight = FontWeights.SemiBold;
            return t;
        }

        internal static FrameworkElement WithGlyph(string title, string icon)
        {
            if (string.IsNullOrEmpty(icon))
                return Line(title, null, 13, true);
            var horizontal = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            var glyph = new Path
            {
                Data = Geometry.Parse(icon),
                Margin = new Thickness(0, 0, 6, 0)
            };
            glyph.SetResourceReference(FrameworkElement.StyleProperty, "Glyph");
            horizontal.Children.Add(glyph);
            horizontal.Children.Add(Line(title, null, 12.5, true));
            return horizontal;
        }

        internal static Button ActionButton(string caption, Action action, string style = "DataButton", string glyph = "")
        {
            var b = new Button
            {
                Content = WithGlyph(caption, glyph)
            };
            b.SetResourceReference(FrameworkElement.StyleProperty, style);
            AutomationProperties.SetName(b, caption);
            b.Click += (s, e) => action();
            return b;
        }

        internal static Border Divider(double top = 8, double bottom = 8)
        {
            var line = new Border
            {
                Height = 1,
                Margin = new Thickness(1, top, 1, bottom)
            };
            Token(line, Border.BackgroundProperty, "Border");
            return line;
        }

        internal static UniformGrid Pair(Button left, Button right, double top = 6)
        {
            var bar = new UniformGrid
            {
                Rows = 1,
                Columns = 2,
                Margin = new Thickness(0, top, 0, 1)
            };
            left.Margin = new Thickness(0, 0, 4, 0);
            right.Margin = new Thickness(4, 0, 0, 0);
            bar.Children.Add(left);
            bar.Children.Add(right);
            return bar;
        }

        internal static UIElement SwitchRow(string name, bool value, Action action)
        {
            var row = new DockPanel
            {
                Margin = new Thickness(10, 2, 3, 1),
                Height = 36
            };
            var toggle = new Button
            {
                ToolTip = name
            };
            toggle.SetResourceReference(FrameworkElement.StyleProperty, "Switch");
            Select(toggle, value);
            AutomationProperties.SetName(toggle, name);
            AutomationProperties.SetHelpText(toggle, value ? "已开启" : "已关闭");
            toggle.Click += (s, e) => action();
            DockPanel.SetDock(toggle, Dock.Right);
            row.Children.Add(toggle);
            var label = Line(name);
            label.Cursor = System.Windows.Input.Cursors.Hand;
            label.MouseLeftButtonUp += (s, e) => action();
            row.Children.Add(label);
            return row;
        }

        internal TextBlock Caption(string text)
        {
            var t = Line(text, "Muted", 12);
            t.Margin = new Thickness(3, 7, 2, 5);
            Rows.Children.Add(t);
            return t;
        }

        internal TextBox Input(string name, string value, int length)
        {
            var text = new TextBox
            {
                Style = (Style)Window.FindResource("TextField"),
                MaxLength = length,
                Text = value,
                Height = 36
            };
            AutomationProperties.SetName(text, name);
            return text;
        }

        internal Button Primary(string label, Action action, string icon = "")
        {
            var button = ActionButton(label, action, "Primary", icon);
            button.Margin = new Thickness(0, 9, 0, 0);
            Rows.Children.Add(button);
            return button;
        }

        internal static UIElement ShareButtons(Action send, Action receive)
        {
            return Pair(ActionButton("分享 EQ", send, "DataButton", SendIcon), ActionButton("导入分享", receive, "DataButton", ImportIcon), 0);
        }

        internal void ShortLink(string label)
        {
            var b = Btn("ContextAction");
            b.Content = WithGlyph(label, LinkIcon);
            b.Visibility = Visibility.Visible;
            AutomationProperties.SetName(b, label);
        }

        internal void CompactIcon(bool mini)
        {
            string name = mini ? "标准模式" : "迷你模式";
            Btn("Mode").ToolTip = name;
            AutomationProperties.SetName(Btn("Mode"), name);
            Find<Path>("ModeIcon").Data = Geometry.Parse(mini ? "M2,7 V3 H6 M12,3 H16 V7 M2,11 V15 H6 M12,15 H16 V11" : "M3,3.5 H15 Q16,3.5 16,4.5 V13.5 Q16,14.5 15,14.5 H3 Q2,14.5 2,13.5 V4.5 Q2,3.5 3,3.5 Z M9,9 H13 V11.5 H9 Z");
        }
    }
}

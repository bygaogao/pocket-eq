using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace PocketEQ
{
    // Windows must never check a hardware control on mouse down. The next read owns its state.
    internal sealed class ReadbackSwitch : ToggleButton
    {
        protected override void OnToggle() { }
        protected override AutomationPeer OnCreateAutomationPeer() { return new SwitchPeer(this); }

        // The built-in provider calls OnToggle directly. Route the gesture
        // through Click so the same confirmation and persistence rules apply.
        sealed class SwitchPeer : ToggleButtonAutomationPeer, IToggleProvider
        {
            internal SwitchPeer(ReadbackSwitch owner) : base(owner) { }
            void IToggleProvider.Toggle()
            {
                var control = (ReadbackSwitch)Owner;
                if (!control.IsEnabled) throw new ElementNotEnabledException();
                if (!control.IsVisible) throw new ElementNotAvailableException();
                control.OnClick();
            }
        }
    }
    internal sealed class ReadbackSlot : RadioButton
    {
        protected override void OnToggle() { }
        protected override AutomationPeer OnCreateAutomationPeer() { return new SlotPeer(this); }

        // RadioButtonAutomationPeer normally sets IsChecked without a click.
        // Only an actual device readback is allowed to check a row.
        sealed class SlotPeer : RadioButtonAutomationPeer, ISelectionItemProvider
        {
            internal SlotPeer(ReadbackSlot owner) : base(owner) { }
            void ISelectionItemProvider.Select()
            {
                var control = (ReadbackSlot)Owner;
                if (!control.IsEnabled) throw new ElementNotEnabledException();
                if (!control.IsVisible) throw new ElementNotAvailableException();
                if (control.IsChecked != true) control.OnClick();
            }
            void ISelectionItemProvider.AddToSelection() { ((ISelectionItemProvider)this).Select(); }
            void ISelectionItemProvider.RemoveFromSelection()
            {
                if (((ReadbackSlot)Owner).IsChecked == true)
                    throw new InvalidOperationException(Lang.T("请使用均衡开关关闭均衡。"));
            }
        }
    }

    internal static class Ui
    {
        internal static string Id(DependencyObject c) { return AutomationProperties.GetAutomationId(c); }

        internal static IEnumerable<FrameworkElement> Descendants(DependencyObject root)
        {
            foreach (object child in LogicalTreeHelper.GetChildren(root))
            {
                var element = child as FrameworkElement;
                if (element == null) continue;
                yield return element;
                foreach (var item in Descendants(element)) yield return item;
            }
        }

        internal static T Identify<T>(T control, string id, string name) where T : FrameworkElement
        {
            AutomationProperties.SetAutomationId(control, id);
            AutomationProperties.SetName(control, name);
            return control;
        }

        internal static SolidColorBrush Solid(string hex)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }

        internal static void Colorize(FrameworkElement node, DependencyProperty prop, string color)
        {
            if (color == null) return;
            if (color.StartsWith("#", StringComparison.Ordinal)) node.SetValue(prop, Solid(color));
            else node.SetResourceReference(prop, "Brush." + color);
        }

        internal static TextBlock Text(string label, double size = 13, string color = "Text", bool bold = false, bool wrap = false)
        {
            var t = new TextBlock {
                Text = label ?? "", FontSize = size, VerticalAlignment = VerticalAlignment.Center,
                FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
                TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
                TextTrimming = wrap ? TextTrimming.None : TextTrimming.CharacterEllipsis
            };
            if (wrap) t.LineHeight = Math.Ceiling(size * 1.50);
            Colorize(t, TextBlock.ForegroundProperty, color);
            return t;
        }

        internal static TextBlock Copy(string s, double size = 12, string color = "Text2", bool bold = false)
        {
            return Text(s, size, color, bold, true);
        }

        internal static T Space<T>(T c, double l = 0, double t = 0, double r = 0, double b = 0) where T : FrameworkElement
        {
            c.Margin = new Thickness(l,t,r,b);
            return c;
        }

        internal static StackPanel Stack(params UIElement[] items)
        {
            var panel = new StackPanel();
            foreach (var i in items) if (i != null) panel.Children.Add(i);
            return panel;
        }

        internal static StackPanel Row(params UIElement[] items)
        {
            var row = Stack(items);
            row.Orientation = Orientation.Horizontal;
            row.VerticalAlignment = VerticalAlignment.Center;
            return row;
        }

        internal static DockPanel Between(UIElement left, UIElement right)
        {
            var p = new DockPanel();
            DockPanel.SetDock(right, Dock.Right);
            p.Children.Add(right);
            p.Children.Add(left);
            return p;
        }

        internal static DockPanel Column(UIElement header, UIElement center, UIElement footer = null)
        {
            var p = new DockPanel();
            if (header != null) { DockPanel.SetDock(header,Dock.Top); p.Children.Add(header); }
            if (footer != null) { DockPanel.SetDock(footer,Dock.Bottom); p.Children.Add(footer); }
            p.Children.Add(center);
            return p;
        }

        internal static UniformGrid Pair(FrameworkElement a, FrameworkElement b, double gap = 8)
        {
            var g = new UniformGrid { Rows = 1, Columns = 2 };
            g.Children.Add(Space(a,0,0,gap/2));
            g.Children.Add(Space(b,gap/2));
            return g;
        }

        internal static Border Box(UIElement child, string background = null, string edge = null, string radius = "Control", double pad = 0)
        {
            var c = new Border { Child = child, Padding = new Thickness(pad) };
            Colorize(c, Border.BackgroundProperty, background);
            Colorize(c, Border.BorderBrushProperty, edge);
            if (edge != null) c.SetResourceReference(Border.BorderThicknessProperty, "Thickness.Border");
            if (radius != null) c.SetResourceReference(Border.CornerRadiusProperty, "Radius." + radius);
            return c;
        }

        internal static Border Divider(double top = 8, double bottom = 8)
        {
            var d = Box(null, "Border", null, null);
            d.Height = 1;
            return Space(d,0,top,0,bottom);
        }

        internal static ScrollViewer Scroll(FrameworkElement content)
        {
            return new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false, IsTabStop = false,
                CanContentScroll = false, PanningMode = PanningMode.VerticalOnly };
        }

        internal static Button Button(string id, string label, Action action, string style = "Outline", object content = null)
        {
            var b = Identify(new Button { Content = content ?? Text(label, 13, null, true) }, id, label);
            b.SetResourceReference(FrameworkElement.StyleProperty,style);
            b.Click += (s,e) => { if (b.IsEnabled) action(); };
            return b;
        }

        internal static Button Small(string id, string label, Action action, string style = "Outline")
        {
            var b = Button(id, label, action, style, Text(label,12,null,true));
            b.MinHeight = 30;
            b.Padding = new Thickness(10,3,10,3);
            return b;
        }

        internal static Button Icon(string id, string label, string glyph, Action action, double size = 18)
        {
            var icon = Glyph(glyph, size, null);
            var b = Button(id, label, action, "Action",icon);
            icon.SetBinding(Shape.StrokeProperty, new System.Windows.Data.Binding("Foreground"){ Source = b });
            b.SetResourceReference(Control.ForegroundProperty,"Brush.Text2");
            b.Width = b.Height = 38;
            b.ToolTip = label;
            return b;
        }

        internal static ReadbackSwitch Switch(string id, string label, bool? value, Action action)
        {
            var b = Identify(new ReadbackSwitch { ToolTip = label, IsChecked = value }, id, label);
            b.SetResourceReference(FrameworkElement.StyleProperty,"Switch");
            AutomationProperties.SetItemStatus(b,!value.HasValue ? Lang.T("状态未知") : value.Value ? Lang.T("已开启") : Lang.T("已关闭"));
            b.Click += (s,e) => { if (b.IsEnabled) action(); };
            return b;
        }

        internal static TextBox Input(string id, string label, string value, int maxLength)
        {
            var box = Identify(new TextBox { MaxLength = maxLength, Text = value ?? "" }, id, label);
            box.SetResourceReference(FrameworkElement.StyleProperty,"Input");
            return box;
        }

        internal static Path Glyph(string glyph, double size, string color = "Text2")
        {
            var path = new Path { Data = Geometry.Parse(glyph), Stretch = Stretch.Uniform, Width = size, Height = size,
                StrokeThickness = size >= 20 ? 1.9 : 1.5, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round, VerticalAlignment = VerticalAlignment.Center };
            Colorize(path, Shape.StrokeProperty, color);
            return path;
        }

        internal static Path Spinner(Theme theme, double size, string color = "Warn")
        {
            var arc = Glyph(Art.Spin,size,color);
            if (theme.Animated)
            {
                var rotate = new RotateTransform();
                arc.RenderTransform = rotate;
                arc.RenderTransformOrigin = new Point(.5,.5);
                // Stop as soon as this view is no longer shown.
                arc.IsVisibleChanged += (s,e) =>
                {
                    rotate.BeginAnimation(RotateTransform.AngleProperty, arc.IsVisible ?
                        new DoubleAnimation(0,360,TimeSpan.FromSeconds(.8)) { RepeatBehavior = RepeatBehavior.Forever } : null);
                };
            }
            return arc;
        }

        internal static Viewbox Mark(double size, bool fixedPalette = false)
        {
            var c = new Canvas { Width = 64, Height = 64, IsHitTestVisible = false };
            var upper = new Path();
            var lower = new Path();
            upper.SetResourceReference(Path.DataProperty,"Geometry.MarkUpper");
            lower.SetResourceReference(Path.DataProperty,"Geometry.MarkLower");
            Colorize(upper,Shape.FillProperty, fixedPalette ? "BrandInk" : "SurfaceActive");
            Colorize(lower,Shape.FillProperty, fixedPalette ? "BrandAccent" : "Mark");
            c.Children.Add(upper);
            c.Children.Add(lower);
            return new Viewbox { Width = size, Height = size, Child = c, VerticalAlignment = VerticalAlignment.Center };
        }

        internal static Ellipse Dot(string color, double size = 8)
        {
            var dot = new Ellipse { Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center };
            Colorize(dot, color == "Text3" ? Shape.StrokeProperty : Shape.FillProperty, color);
            return dot;
        }

        internal static TextBlock Center(TextBlock line)
        {
            line.TextAlignment = TextAlignment.Center;
            return line;
        }

        internal static void Live(FrameworkElement row, string message)
        {
            AutomationProperties.SetName(row,message);
            AutomationProperties.SetLiveSetting(row,AutomationLiveSetting.Polite);
            row.Loaded += (s,e) =>
            {
                var peer = System.Windows.Automation.Peers.UIElementAutomationPeer.FromElement(row)
                    ?? System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(row);
                if (peer != null) peer.RaiseAutomationEvent(System.Windows.Automation.Peers.AutomationEvents.LiveRegionChanged);
            };
        }

        internal static int SlotKey(Key key)
        {
            return key >= Key.D1 && key <= Key.D3 ? key-Key.D0 : key >= Key.NumPad1 && key <= Key.NumPad3 ? key-Key.NumPad0 : 0;
        }
    }
}

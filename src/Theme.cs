using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Effects;
using Microsoft.Win32;

namespace PocketEQ
{
    internal sealed class Theme
    {
        internal static readonly FontFamily Sans = InterfaceFont();
        internal static readonly FontFamily Mono = new FontFamily("Cascadia Mono, Consolas, Microsoft YaHei UI");
        internal readonly ResourceDictionary Common = Load("Theme.Base.xaml");
        internal readonly ResourceDictionary Styles = Load("Controls.xaml");
        internal ResourceDictionary Palette { get; private set; }
        internal string Name { get; private set; }
        internal bool Radio { get { return Name == "Radio"; } }
        internal bool Night { get { return Name == "Night"; } }
        internal bool Contrast { get { return Name == "Contrast"; } }
        internal bool Animated { get; private set; }
        internal double SlotFontSize { get; private set; }
        internal double SlotHeight { get; private set; }
        internal int BadSkins;
        internal List<Skin> External { get; private set; }
        readonly Dictionary<string, ResourceDictionary> builtIn = new Dictionary<string, ResourceDictionary>();
        readonly List<Surface> windows = new List<Surface>();

        static FontFamily InterfaceFont()
        {
            // Repeated layout with a pack font grew the retained heap in the
            // tray process. WPF can share the same local TTFs without installing
            // fonts or copying anything into the user's font directory.
            foreach (string style in new[]{"Regular","Medium","Bold","ExtraBold"})
                if (!File.Exists(Path.Combine(Asset.Root,"Fonts","DMSans-"+style+".ttf")))
                    return new FontFamily("Segoe UI, Microsoft YaHei UI, Microsoft YaHei");
            return new FontFamily(new Uri(Asset.Root,UriKind.Absolute),
                "./Fonts/#DM Sans 9pt, Microsoft YaHei UI, Microsoft YaHei, Segoe UI");
        }

        internal Theme(Prefs prefs)
        {
            foreach (string id in new[] { "Sleeve", "Night", "Radio" })
            {
                var palette = Load("Theme." + id + ".xaml");
                if (id != "Radio")
                {
                    palette["Font.Ui"] = Sans;
                    palette["Radius.Pill"] = new CornerRadius(13);
                }
                palette["Radius.Badge"] = new CornerRadius(id == "Radio" ? 2 : 10);
                palette["Radius.Bar"] = new CornerRadius(id == "Radio" ? 2 : 23);
                palette["Radius.Tab"] = new CornerRadius(id == "Radio" ? 2 : 18);
                palette["Brush.Mark"] = id == "Radio" ? Ui.Solid("#FF9147") : palette["Brush.Accent"];
                builtIn[id] = palette;
            }
            Reload();
            Apply(prefs);
        }

        internal void Reload()
        {
            External = Skin.Load(Path.Combine(Asset.Root, "Skins"), out BadSkins)
                .Where(s => s.Id.StartsWith("custom/", StringComparison.Ordinal)).ToList();
        }

        static ResourceDictionary Load(string name)
        {
            using (var stream = Asset.Get(name))
                return (ResourceDictionary)XamlReader.Load(stream);
        }

        internal static bool DarkTaskbar()
        {
#if TESTS
            return false;
#else
            try
            {
                return Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme", 0)) == 0;
            }
            catch { return true; }
#endif
        }

        // Import v1 data-only skins without loading any external XAML or replacing warning semantics.
        ResourceDictionary MapLegacy(Skin skin)
        {
            SolidColorBrush surface = (SolidColorBrush)skin.Values["Surface"];
            bool dark = surface.Color.R + surface.Color.G + surface.Color.B < 382;
            var map = new ResourceDictionary();
            map.MergedDictionaries.Add(builtIn[dark ? "Night" : "Sleeve"]);
            // v1 validated Accent against Surface only. Use the skin's existing
            // high-contrast text color if the fill would blend into the rows.
            string selected=skin.ContrastRatio("Accent","Canvas")>=3 ? "Accent" : "Secondary";
            string hover=skin.ContrastRatio(selected,"Hover")>=3 ? "Hover" : "Surface";
            string pale=skin.ContrastRatio(selected,"Pale")>=3 ? "Pale" : "Surface";
            map["Brush.BgDesktopApp"]=skin.Values["Canvas"];
            map["Brush.BgRaised"]=skin.Values["Surface"];
            map["Brush.BgSunken"]=skin.Values[pale];
            map["Brush.SurfaceHover"]=map["Brush.SurfacePress"]=map["Brush.BtnHover"]=skin.Values[hover];
            map["Brush.SurfaceActive"]=map["Brush.ActionBg"]=skin.Values[selected];
            map["Brush.TextOnActive"]=map["Brush.TextOnActive2"]=map["Brush.ActionText"]=skin.SelectionInk(selected);
            map["Brush.Text"]=map["Brush.BtnText"]=skin.Values["Text"];
            map["Brush.Text2"]=skin.Values["Secondary"];
            map["Brush.Text3"]=skin.Values["Muted"];
            map["Brush.Border"]=map["Brush.PanelBorder"]=skin.Values["Border"];
            map["Brush.BorderStrong"]=map["Brush.BtnBorder"]=skin.Values["Line"];
            map["Brush.Accent"]=map["Brush.AccentText"]=skin.Values["Accent"];
            map["Brush.Mark"]=skin.Values["Sun"];
            map["Radius.Panel"] = skin.Values["WindowRadius"];
            map["Radius.Row"] = skin.Values["RowRadius"];
            map["Radius.Card"] = skin.Values["CardRadius"];
            map["Font.Ui"] = skin.Values["UiFont"];
            return map;
        }

        internal void Apply(Prefs prefs)
        {
            Apply(prefs,ContrastColors.Current());
        }

        internal void Apply(Prefs prefs,ContrastColors contrast)
        {
            if (prefs.Theme == "Light") prefs.Theme = "Sleeve";
            if (prefs.Theme == "Dark") prefs.Theme = "Night";
            var extra = External.FirstOrDefault(s => s.Id == prefs.Theme);
            if (extra == null && !builtIn.ContainsKey(prefs.Theme) && prefs.Theme != "Auto")
                prefs.Theme = "Sleeve";
            if (contrast!=null) extra=null;
            SlotFontSize = extra == null ? 18 : (double)extra.Values["BodySize"];
            SlotHeight = extra == null ? 64 : (double)extra.Values["RowHeight"];
            Name = contrast!=null ? "Contrast" : prefs.Theme == "Auto" ? (Skin.SystemDark() ? "Night" : "Sleeve") : prefs.Theme;
            Palette = contrast!=null ? contrast.Map(builtIn["Sleeve"]) : extra == null ? builtIn[Name] : MapLegacy(extra);
            Animated = !Contrast && !prefs.ReducedMotion && SystemParameters.ClientAreaAnimation;
            foreach (var view in windows) view.Restyle();
        }

        internal void Attach(Surface s)
        {
            windows.Add(s);
            var layers = s.View.Resources.MergedDictionaries;
            layers.Add(Common);
            layers.Add(Styles);
            layers.Add(Palette);
            s.Restyle();
        }

        internal Brush Brush(string name) { return (Brush)Palette["Brush." + name]; }
        internal double Gap { get { return (double)Palette["Size.RowGap"]; } }
        internal double Width { get { return (double)Common["Size.PanelWidth"]; } }
        internal CornerRadius Radius(string key) { return (CornerRadius)Palette["Radius." + key]; }

        internal static Brush Lines(Color color, bool hatch, double step)
        {
            var drawing = new DrawingGroup();
            var pen = new Pen(new SolidColorBrush(color), hatch ? 1.6 : 1);
            using (var dc = drawing.Open())
            {
                dc.DrawLine(pen, new Point(0, hatch ? step : .5), new Point(step, hatch ? 0 : .5));
            }
            var b = new DrawingBrush(drawing) { ViewboxUnits = BrushMappingMode.Absolute,
                ViewportUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, step, step),
                Viewport = new Rect(0, 0, step, step), TileMode = TileMode.Tile };
            b.Freeze();
            return b;
        }
    }

    internal enum SurfaceKind { Panel, Menu, Bar, Toast, Dialog, Share, Tuning }

    internal sealed class Surface
    {
        internal readonly Window View;
        internal readonly SurfaceKind Kind;
        internal readonly Grid Body;
        internal readonly Border Shell;
        internal readonly Theme Theme;
        internal double Width;
        internal double HeightLimit = 760, WidthLimit = 1920;
        internal string InitialFocus;
        internal bool Interactive { get { return Kind != SurfaceKind.Bar && Kind != SurfaceKind.Toast; } }
        internal bool SystemChrome { get { return Kind == SurfaceKind.Menu || Kind == SurfaceKind.Toast; } }

        readonly string titleKey;
        internal void UpdateTitle()
        {
            View.Title=Lang.T(titleKey);
            View.Language=System.Windows.Markup.XmlLanguage.GetLanguage(Lang.English?"en-US":"zh-CN");
        }

        internal Surface(SurfaceKind kind, Theme theme, double width, string title)
        {
            Kind = kind;
            Theme = theme;
            Width = width;
            using (var stream = Asset.Get("Widget.xaml")) View = (Window)XamlReader.Load(stream);
            titleKey=title;
            UpdateTitle();
            Body = (Grid)View.FindName("Body");
            Shell = (Border)View.FindName("Shell");
            View.Width = Width + 16;
            theme.Attach(this);
        }

        internal void Restyle()
        {
            var layers = View.Resources.MergedDictionaries;
            var palette = Theme.Palette;
            if (layers[2] != palette) layers[2] = palette;
            Border shadow = (Border)View.FindName("Shadow");
            Border texture = (Border)View.FindName("Texture");
            Border wash = (Border)View.FindName("Wash");
            bool radio = !SystemChrome && Theme.Radio;
            bool night = !SystemChrome && Theme.Night;
            bool darkOs = Theme.DarkTaskbar();
            var radius = SystemChrome ? new CornerRadius(10) : Theme.Radius(Kind == SurfaceKind.Bar ? "Bar" : "Panel");
            Shell.CornerRadius = shadow.CornerRadius = texture.CornerRadius = wash.CornerRadius = radius;
            shadow.Background = radio ? Ui.Solid("#050805") : Ui.Solid(night ? "#08020D" : "#291C10");
            shadow.RenderTransform = radio ? new TranslateTransform(Kind == SurfaceKind.Bar ? 3 : 6, Kind == SurfaceKind.Bar ? 3 : 6) : null;
            shadow.Effect = radio ? null : new DropShadowEffect { Color = Colors.Black, Direction = 270, ShadowDepth = 2, Opacity = night ? .5 : .22, BlurRadius = 10 };
            shadow.Opacity = Theme.Contrast ? 0 : radio ? 1 : .65;
            wash.Background = texture.Background = null;
            if (SystemChrome)
            {
                View.FontFamily = new FontFamily("Segoe UI, Microsoft YaHei UI");
                var custom = View.Resources;
                custom["Brush.Text"] = Ui.Solid(darkOs ? "#F4F4F4" : "#202020");
                custom["Brush.Text2"] = Ui.Solid(darkOs ? "#BFC0C3" : "#626367");
                custom["Brush.Border"] = Ui.Solid(darkOs ? "#515257" : "#DDDEE1");
                custom["Brush.Focus"] = Ui.Solid(darkOs ? "#8AC7FF" : "#0B60C5");
                custom["Brush.FocusHalo"] = Ui.Solid(darkOs ? "#27272B" : "#FCFCFC");
                custom["Radius.Control"] = new CornerRadius(5);
                Shell.Background = Ui.Solid(darkOs ? "#28292C" : "#FCFCFD");
                if (Theme.Contrast)
                {
                    foreach (string key in new[]{"Text","Text2","Border","Focus","FocusHalo"})
                        custom["Brush."+key]=Theme.Brush(key);
                    Shell.Background=Theme.Brush("BgRaised");
                }
                Shell.BorderThickness = new Thickness(1);
                Shell.BorderBrush = (Brush)custom["Brush.Border"];
                return;
            }
            Shell.Background = Theme.Brush(Kind == SurfaceKind.Dialog || Kind == SurfaceKind.Bar || Kind == SurfaceKind.Panel ? "BgRaised" : "BgDesktopApp");
            if (Kind != SurfaceKind.Panel && Kind != SurfaceKind.Share && Kind != SurfaceKind.Tuning) return;
            if (night || Theme.Name == "Sleeve")
            {
                var c = night ? Color.FromArgb(44, 255,111,168) : Color.FromArgb(136,255,255,255);
                wash.Background = new RadialGradientBrush(c, Color.FromArgb(0,c.R,c.G,c.B)) {
                    GradientOrigin = new Point(1,0), Center = new Point(1,0), RadiusX = .72, RadiusY = .52 };
                if (night)
                    texture.Background = new RadialGradientBrush(Color.FromArgb(29,207,178,255),Color.FromArgb(0,207,178,255)) {
                        GradientOrigin = new Point(0,1), Center = new Point(0,1), RadiusX = .65, RadiusY = .44 };
                else texture.Background = Theme.Lines(Color.FromArgb(5,90,70,40),false,3);
            }
            if (radio) texture.Background = Theme.Lines(Color.FromArgb(9,212,255,63), false, 4);
        }

        internal string FocusId
        {
            get
            {
                var c = System.Windows.Input.Keyboard.FocusedElement as FrameworkElement;
                return c != null && c.IsDescendantOf(Body) ? System.Windows.Automation.AutomationProperties.GetAutomationId(c) : "";
            }
        }

        internal void Focus(string id)
        {
            if (!Interactive || !View.IsVisible || !View.IsActive) return;
            var all = Ui.Descendants(Body).OfType<Control>().Where(e => e.IsVisible && e.IsEnabled && e.Focusable);
            var target = all.FirstOrDefault(e => Ui.Id(e) == id) ?? all.FirstOrDefault(e => Ui.Id(e) == InitialFocus)
                        ?? all.FirstOrDefault(e => e.IsTabStop);
            if (target != null) target.Focus();
        }

        internal void Content(FrameworkElement element, string initial, bool keepFocus = true)
        {
            string focus = keepFocus ? FocusId : "";
            InitialFocus = initial;
            Body.Children.Clear();
            Body.Children.Add(element);
            Fit();
            if (Interactive && View.IsActive)
            {
                View.UpdateLayout();
                Focus(focus == "" ? initial : focus);
            }
        }

        internal void Fit()
        {
            double width = Math.Min(Width, WidthLimit);
            var frame = (FrameworkElement)View.Content;
            frame.Measure(new Size(width + 16, double.PositiveInfinity));
            if (Kind == SurfaceKind.Bar) width = Math.Min(width, Math.Ceiling(frame.DesiredSize.Width) - 16);
            double h = Math.Ceiling(frame.DesiredSize.Height);
            if (Kind == SurfaceKind.Share) h = Math.Min(672, Math.Max(224, h));
            if (Kind == SurfaceKind.Bar) h = 62;
            View.Width = Math.Max(80,width) + 16;
            View.Height = Math.Max(48, Math.Min(h, HeightLimit + 16));
            var size = new Size(View.Width, View.Height);
            frame.Measure(size);
            frame.Arrange(new Rect(size));
            frame.UpdateLayout();
        }
    }
}

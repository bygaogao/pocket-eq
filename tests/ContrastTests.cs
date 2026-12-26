using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Shapes;
using System.Linq;
using System.Globalization;

namespace PocketEQ
{
    internal static partial class Tests
    {
        // Check text-color pairs actually used by built-in surfaces. This does
        // not measure typography, monitor output or certify accessibility.
        static double Luminance(Color color)
        {
            Func<double,double> linear=c=>c<=.04045?c/12.92:Math.Pow((c+.055)/1.055,2.4);
            return .2126*linear(color.R/255d)+.7152*linear(color.G/255d)+.0722*linear(color.B/255d);
        }

        static void Readable(Theme theme,string label,string surface,double threshold=4.5)
        {
            var fg=((SolidColorBrush)theme.Brush(label)).Color;
            var bg=((SolidColorBrush)theme.Brush(surface)).Color;
            if (fg.A<255 || bg.A<255) return;
            double a=Luminance(fg),b=Luminance(bg);
            double ratio=(Math.Max(a,b)+.05)/(Math.Min(a,b)+.05);
            Assert(ratio>=threshold,theme.Name+" "+label+" on "+surface+" contrast "+ratio.ToString("F3",CultureInfo.InvariantCulture));
        }

        static void SelectedContrast(Theme style)
        {
            foreach (string background in new[]{"BgRaised","BgDesktopApp","BgSunken","SurfaceHover"})
                Readable(style,"SurfaceActive",background,3);
            foreach (string key in new[]{"TextOnActive","TextOnActive2"}) Readable(style,key,"SurfaceActive");
            Readable(style,"ActionText","ActionBg");
        }

        static void ContrastTests()
        {
            var bus=new TestDevices(); bus.Plug(A,2);
            var app=Make(bus);
            var prefs=app.Preferences;
            var style=app.Appearance;
            var panel=app.Main.Panel;
            app.Start(false,false); Wait(app);
            foreach(string id in new[]{"Night","Radio","Sleeve"})
            {
                prefs.Theme=id;
                style.Apply(prefs);
                foreach(var background in new[]{"BgRaised","BgDesktopApp","BgSunken"})
                    foreach(var key in new[]{"Text","Text2","Text3","Warn","Unknown","Danger","Ok","AccentText","BtnText"})
                        Readable(style,key,background);
                SelectedContrast(style);
                foreach(var key in new[]{"Ok","Warn","Unknown","Danger"}) Readable(style,key,key+"Soft");
            }
            string source=Asset.Text("Light.skin");
            var older=Skin.Parse("custom/Blue.skin",source);
            var matched=Skin.Parse("custom/Blended.skin",source.Replace("Canvas=#F4F7FD","Canvas=#257BFF")
                .Replace("Secondary=#43566F","Secondary=#000000").Replace("Text=#1A2433","Text=#000000")
                .Replace("Hover=#E8F1FF","Hover=#257BFF").Replace("Pale=#F5F9FF","Pale=#257BFF"));
            style.External.Add(older);
            style.External.Add(matched);
            foreach(string id in new[]{"custom/Iris.skin",older.Id,matched.Id})
            {
                prefs.Theme=id;
                style.Apply(prefs);
                Assert(style.Name==id,"preserve a valid v1 skin "+id);
                SelectedContrast(style);
            }
            Assert(((SolidColorBrush)matched.Values["Accent"]).Color==((SolidColorBrush)matched.Values["Canvas"]).Color,
                "runtime contrast correction preserves source skin values");
            prefs.Theme="Radio";
            prefs.ReducedMotion=false;
            foreach (bool dark in new[]{true,false})
            {
                var colors=dark ? new ContrastColors(Brushes.Black,Brushes.White,Brushes.Yellow,Brushes.Black) :
                    new ContrastColors(Brushes.White,Brushes.Black,Brushes.Navy,Brushes.White);
                style.Apply(prefs,colors);
                app.Redraw();
                Assert(style.Contrast && !style.Animated && prefs.Theme=="Radio","contrast mode temporarily replaces the visual theme");
                Readable(style,"Text","BgRaised");
                Readable(style,"TextOnActive","SurfaceActive");
                SelectedContrast(style);
                Readable(style,"BtnText","BtnBg");
                Assert(panel.Shell.Background==colors.Canvas && app.Tray.Menu.Shell.Background==colors.Canvas &&
                    ((Border)panel.View.FindName("Texture")).Background==null,"plain system surfaces through the popup stack");
                Capture(panel,dark?"85-Contrast-dark":"85-Contrast-light");
                Hit(panel,"settings");
                Assert(!Exists(panel,"theme-Night") && Words(panel).Contains("高对比度"),
                    "settings acknowledge the system override and offer no ineffective choices");
                Hit(panel,"back");
                Hit(panel,"power"); Capture(app.Dialogs.Dialog,dark?"86-Contrast-dark":"86-Contrast-light");
                Hit(app.Dialogs.Dialog,"keep");
                Hit(panel,"tune"); Hit(app.Tuner.Workspace,"tune-examples"); Wait(app);
                Hit(app.Tuner.Workspace,"example-Warm");
                Capture(app.Tuner.Workspace,dark?"87-Contrast-dark":"87-Contrast-light");
                Hit(app.Tuner.Workspace,"tune-close");
            }
            style.Apply(prefs,null);
            app.Redraw();
            Assert(!style.Contrast && style.Radio && ((Border)panel.View.FindName("Texture")).Background!=null,
                "leaving high contrast restores the personal appearance");
            Capture(panel,"88-Contrast-restored");
            app.Shutdown();
        }
    }
}

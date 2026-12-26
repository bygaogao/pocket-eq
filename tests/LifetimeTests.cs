using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Controls;
using System.Windows;
using System.Windows.Media;
using System.IO;

namespace PocketEQ
{
    internal static partial class Tests
    {
        static void LocalTypefaces()
        {
            var baseUri=Theme.Sans.BaseUri;
            Assert(baseUri!=null && baseUri.IsFile && baseUri==new Uri(Asset.Root),
                "load typefaces from this copy without registering them on the PC");
            var family=new FontFamily(baseUri,"./Fonts/#DM Sans 9pt");
            foreach(var weight in new[]{FontWeights.Normal,FontWeights.Medium,FontWeights.Bold,FontWeights.ExtraBold})
            {
                GlyphTypeface glyph;
                var typeface=new Typeface(family,FontStyles.Normal,weight,FontStretches.Normal);
                string style=weight==FontWeights.Normal?"Regular":weight.ToString();
                string file=Path.Combine(Asset.Root,"Fonts","DMSans-"+style+".ttf");
                Assert(typeface.TryGetGlyphTypeface(out glyph) && glyph.FontUri.IsFile && glyph.Weight==weight &&
                    string.Equals(Path.GetFullPath(file),glyph.FontUri.LocalPath,StringComparison.OrdinalIgnoreCase),
                    "app-local DM Sans "+style);
            }
        }

        // Sample whole visual trees that have been replaced. The presenter can
        // retain the current hidden view and draft. Older copies must be collectable.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static Dictionary<string,WeakReference> CaptureLifetime(Presenter app,VirtualDesktop desk,int pass)
        {
            var references=new Dictionary<string,WeakReference>();
            var home=app.Main.Panel;
            var editor=app.Tuner.Workspace;
            var share=app.Share.Sheet;
            app.Show(); Wait(app);
            references["home"]=new WeakReference(home.Body.Children[0]);
            references["slot"]=new WeakReference(Find<RadioButton>(home,"eq2"));
            references["bar"]=new WeakReference(Find<Button>(app.Mini.Bar,"mini1"));
            Hit(home,"settings");
            Hit(home,"language");
            Hit(home,"theme-"+new[]{"Night","Radio","Sleeve"}[pass%3]);
            references["settings"]=new WeakReference(home.Body.Children[0]);
            Hit(home,"back");
            Hit(home,"tune");
            Hit(editor,"tune-examples"); Wait(app);
            references["library"]=new WeakReference(Find<TextBox>(editor,"library-title"));
            Hit(editor,"example-"+new[]{"Live","Warm","Vocal"}[pass%3]);
            references["chart"]=new WeakReference(Find<ResponsePlot>(editor,"tune-curve"));
            references["parameter"]=new WeakReference(Find<TextBox>(editor,"tune-hz"));
            Hit(editor,"tune-listen");
            references["page"]=new WeakReference(desk.Player);
            desk.Player=null;
            Hit(editor,"tune-card");
            Hit(share,"copy-card");
            references["picture"]=new WeakReference(desk.Graphic);
            references["card"]=new WeakReference(Find<TextBox>(share,"title"));
            desk.Graphic=null;
            Hit(share,"share-close");
            Hit(editor,"tune-close");
            app.OpenMenu(); Wait(app);
            references["menu"]=new WeakReference(Find<Button>(app.Tray.Menu,"tray2"));
            app.DismissMenu();
            return references;
        }

        static void CollectAfterIdle()
        {
            for(int pass=0;pass<3;pass++)
            {
                IdleDispatcher(65);
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
            }
        }

        static void LifetimeTests()
        {
            LocalTypefaces();
            var bus=new TestDevices();
            bus.Plug(A,1);
            var desk=new VirtualDesktop();
            var app=Make(bus,desk);
            app.Preferences.Mini=true;
            app.Start(false,false); Wait(app);
            var observed=new List<Dictionary<string,WeakReference>>();
            try
            {
                for(int i=0;i<8;i++)
                {
                    var old=CaptureLifetime(app,desk,i);
                    if(i<6) observed.Add(old);
                    IdleDispatcher(30);
                }
                CollectAfterIdle();
                var retained=observed.SelectMany(x=>x.Where(p=>p.Value.IsAlive).Select(p=>p.Key))
                    .GroupBy(x=>x).Select(group=>group.Key+"="+group.Count()).ToArray();
                Console.WriteLine("Retained sampled components: "+string.Join(", ",retained));
                Assert(retained.Length==0,"previous views and audition buffers released");
                Assert(bus.Writes.Count==0 && desk.Opened==null,"opening and closing tools never switches the device");
                GC.KeepAlive(app);
            }
            finally { app.Shutdown(); Lang.English=false; }
        }
    }
}

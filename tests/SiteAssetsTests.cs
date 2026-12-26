using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Controls;

namespace PocketEQ
{
    internal static partial class Tests
    {
        // Reproducible screenshots, public QR cards and independent numerical
        // references for the website. No saved user aliases or library are read.
        static void SiteAssets()
        {
            string[] ids={"Vocal","Live","Warm"};
            var inputs=ids.Select(id=>Asset.Text("Example."+id+".txt")).ToArray();
            ExportResponses(ids,inputs);
            foreach (bool english in new[]{false,true})
            {
                var names=english?ids:new[]{"人声","现场","暖厚"};
                string lang=english?"en":"zh";
                string prefix="site-"+lang+"-";
                var prefs=new Prefs(temp) { English=english,Theme="Sleeve",ReducedMotion=true,Mini=true };
                for(int i=1;i<=3;i++) prefs.Name(A.Key,i,names[i-1]);
                var bus=new TestDevices();
                bus.Plug(A,1);
                var host=new VirtualDesktop();
                var app=Make(bus,host,prefs);
                var panel=app.Main.Panel;
                var tuner=app.Tuner.Workspace;
                var share=app.Share.Sheet;
                app.Start(false,false); Wait(app);
                Capture(panel,prefix+"main",2);
                Hit(panel,"eq2"); Wait(app);
                Capture(panel,prefix+"active",2);
                Capture(app.Mini.Bar,prefix+"mini",2);
                app.OpenMenu(); Wait(app); Capture(app.Tray.Menu,prefix+"tray",2);
                app.DismissMenu(); app.Show(); Wait(app);
                Hit(panel,"settings"); Hit(panel,"keyboard");
                Capture(panel,prefix+"shortcuts",2);
                Hit(panel,"keyboard-back"); Hit(panel,"back");
                foreach(var theme in new[]{"Night","Radio","Sleeve"})
                {
                    Hit(panel,"settings"); Hit(panel,"theme-"+theme); Hit(panel,"back");
                    Capture(panel,prefix+theme.ToLowerInvariant(),2);
                }
                Hit(panel,"tune"); Hit(tuner,"tune-examples"); Wait(app);
                Capture(tuner,prefix+"library",2);
                Hit(tuner,"library-set");
                app.Tuner.DropFiles(ids.Select(id=>Path.Combine(Asset.Root,id+".txt")).ToArray()); Wait(app);
                for(int i=1;i<=3;i++) Find<TextBox>(tuner,"set-title-"+i).Text=names[i-1];
                Capture(tuner,prefix+"set",2);
                Hit(tuner,"set-back");
                Hit(tuner,"example-Live");
                Hit(tuner,"tune-examples"); Wait(app);
                Hit(tuner,"compare-Warm");
                Capture(tuner,prefix+"editor",2);
                Hit(tuner,"tune-close");
                Hit(panel,"share");
                var poster=new Poster(app.Appearance.Common);
                for(int i=0;i<3;i++)
                {
                    var file=PeqFile.Parse(inputs[i]);
                    var card=poster.Render(names[i],"",null,file);
                    string path=Path.Combine(Asset.Root,prefix+ids[i]+".png");
                    File.WriteAllBytes(path,Poster.Encode(card));
                    Assert(PeqFile.Parse(ShareImage.ReadFile(path)).ToText()==file.ToText(),
                        "public example reproduces its own TXT "+lang+" "+ids[i]);
                    if (i==0)
                    {
                        var example=Path.Combine(temp,names[i]+".png");
                        File.Copy(path,example);
                        try
                        {
                            app.Share.FileInput(example); Wait(app);
                            Assert(Find<TextBlock>(share,"received-name").Text==names[i],
                                "preview shows the name of the example "+lang);
                            Capture(share,prefix+"share",2);
                        }
                        finally { File.Delete(example); }
                    }
                }
                Assert(host.Opened==null && bus.Writes.Count==1,"site captures use simulated states only");
                app.Shutdown();
            }
            Lang.English=false;
        }

        static void ExportResponses(string[] ids,string[] examples)
        {
            var inputs=ids.Select((s,n)=>new{ Id=s,Text=examples[n] }).ToList();
            inputs.Add(new{Id="Shelves",Text="Preamp: -4.125 dB\r\nFilter 1: ON LSC Fc 63.125 Hz Gain 2.75 dB Q .65\r\n"+
                "Filter 2: OFF PK Fc 170 Hz Gain -6 dB Q .4\r\nFilter 7: ON HSC Fc 8125 Hz Gain -3.2 dB Q 1.1\r\n"});
            inputs.Add(new{Id="Stacked",Text="Preamp: -3 dB\r\n"+string.Join("\r\n",
                Enumerable.Range(1,10).Select(n=>"Filter "+n+": ON PK Fc "+(n<8?1462+n:19052+n)+" Hz Gain 2 dB Q 20"))});
            inputs.Add(new{Id="LowLimit",Text="Preamp: -6 dB\r\nFilter 8: ON LSC Fc 20 Hz Gain 12 dB Q 20\r\n"});
            inputs.Add(new{Id="HighLimit",Text="Preamp: -6 dB\r\nFilter 2: ON HSC Fc 20000 Hz Gain 12 dB Q 20\r\n"});
            inputs.Add(new{Id="Edges",Text="Preamp: -1 dB\r\nFilter 3: ON LSC Fc 20 Hz Gain 3.5 dB Q .707\r\n"+
                "Filter 7: ON HSC Fc 19320 Hz Gain 10 dB Q 3.75\r\nFilter 10: ON PK Fc 19996 Hz Gain -1.23 dB Q 8\r\n"});
            var values=new List<string>{"name,hz,db,peak,min,preamp,fullPeak"};
            foreach(var input in inputs)
            {
                var model=new PeqResponse(PeqFile.Parse(input.Text));
                File.WriteAllText(Path.Combine(Asset.Root,input.Id+".txt"),input.Text);
                for(int n=0;n<=256;n++)
                {
                    double f=20*Math.Pow(1000,n/256.0);
                    values.Add(string.Format(CultureInfo.InvariantCulture,"{0},{1:R},{2:R},{3:R},{4:R},{5:R},{6:R}",
                        input.Id,f,model.At(f),model.Peak,model.Trough,model.SuggestedPreamp,model.FullPeak));
                }
            }
            File.WriteAllLines(Path.Combine(Asset.Root,"response.csv"),values);
        }
    }
}

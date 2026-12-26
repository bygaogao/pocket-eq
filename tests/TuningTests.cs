using System;
using System.Globalization;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace PocketEQ
{
    internal static partial class Tests
    {
        static void TuningTests()
        {
            ResponseTests();
            DraftTests();
            ParameterTests();
            PlotEditing();
            StudioEntry();
            ShowResponse();
            PreampField();
            BandEditor();
            DraftProtection();
            CardBridge();
            StudioLayout();
        }

        static void StudioLayout()
        {
            var bus=new TestDevices();
            var desktop=new VirtualDesktop { Text=Parameters };
            var app=Make(bus,desktop);
            var panel=app.Main.Panel;
            app.Start(false,false); Wait(app);
            Hit(panel,"tune");
            var studio=app.Tuner;
            var view=studio.Workspace;
            Hit(view,"tune-paste"); Wait(app);
            Hit(view,"tune-band-3");
            Find<TextBox>(view,"tune-gain").Text="7.2";
            var log=new System.Collections.Generic.List<string>();
            foreach(var spec in new[]{
                new{ Theme="Sleeve", W=900, H=800, Dpi=1.0 },
                new{ Theme="Night", W=1056, H=710, Dpi=1.25 },
                new{ Theme="Radio", W=880, H=656, Dpi=1.5 },
                new{ Theme="custom/Iris.skin", W=710, H=548, Dpi=1.0 },
                new{ Theme="Sleeve", W=580, H=512, Dpi=1.0 },
                new{ Theme="Night", W=410, H=510, Dpi=1.0 },
                new{ Theme="Sleeve", W=325, H=314, Dpi=1.0 },
                new{ Theme="Radio", W=324, H=225, Dpi=1.0 }
            })
            {
                app.Preferences.Theme=spec.Theme;
                view.WidthLimit=spec.W; view.HeightLimit=spec.H;
                app.SystemChanged();
                string label="58-"+spec.Theme.Replace("custom/","")+"-"+spec.W;
                Capture(view,label,spec.Dpi);
                var scroller=Ui.Descendants(view.Body).OfType<ScrollViewer>().First();
                if (spec.W>=760 && spec.H>=656 && scroller.ScrollableHeight>.5)
                    log.Add(label+" scrolls by "+scroller.ScrollableHeight+" DIP");
                foreach (string id in new[]{"tune-close","tune-new","tune-open","tune-paste","tune-examples","tune-undo","tune-redo","tune-save","tune-copy","tune-card","tune-listen","tune-preamp","tune-margin","tune-reset","tune-band-1","tune-band-10","tune-q","tune-hz","tune-gain","kind-HSC"})
                {
                    var c=Find<FrameworkElement>(view,id);
                    double x=c.TranslatePoint(new Point(),view.Body).X;
                    if (c.ActualWidth<22 || x<-.5 || x+c.ActualWidth>view.Body.ActualWidth+.5)
                        log.Add(label+" clipped "+id+" "+x+" / "+c.ActualWidth+" of "+view.Body.ActualWidth);
                }
                if (scroller.ViewportHeight<85) log.Add(label+" viewport "+scroller.ViewportHeight);
            }
            Assert(log.Count==0,"zoomed and compact editor fits without hidden controls: "+string.Join(", ",log));
            app.Shutdown();
        }

        static void CardBridge()
        {
            var bus=new TestDevices();
            bus.Plug(A,2);
            var desktop=new VirtualDesktop { Text=Parameters };
            var app=Make(bus,desktop);
            var file=app.Tuner.Workspace;
            var card=app.Share.Sheet;
            app.Start(false,false); Wait(app);
            Hit(app.Main.Panel,"share");
            Hit(card,"receive-tab"); Hit(card,"paste"); Wait(app);
            Assert(Exists(card,"edit-received") && bus.Writes.Count==0,"open a local copy from received parameters");
            Hit(card,"edit-received");
            Assert(app.Tuner.Open && !app.Share.Open && Find<TextBox>(file,"tune-hz").Text=="85",
                "a single active editor owns the received copy");
            Find<TextBox>(file,"tune-hz").Text="130";
            Hit(file,"tune-close");
            Hit(card,"copy-txt");
            Assert(desktop.Text==PeqFile.Parse(Parameters).ToText(),"returning leaves the received original unchanged");
            Hit(card,"share-close"); Hit(app.Main.Panel,"tune");
            Find<TextBox>(file,"tune-gain").Text="invalid";
            Assert(!Find<Button>(file,"tune-card").IsEnabled,"invalid fields cannot reach card output");
            Find<TextBox>(file,"tune-gain").Text="3";
            Hit(file,"tune-card");
            Assert(!app.Tuner.Open && app.Share.Open && Find<Button>(card,"save-png").IsEnabled,
                "make a new card only from the current editable copy");
            Hit(card,"copy-card");
            Assert(ShareImage.Read(desktop.Graphic).Contains("ON LSC Fc 130 Hz Gain 3 dB"), "the QR code contains the edited filter");
            Find<TextBox>(card,"title").Text="暖色";
            Find<TextBox>(card,"note").Text="保留这句";
            Hit(card,"edit-outgoing");
            Assert(!app.Tuner.Confirming && app.Tuner.Unsaved && Words(file).Contains("暖色"),
                "editing the same card preserves draft history");
            Hit(file,"tune-card");
            Assert(Find<TextBox>(card,"title").Text=="暖色" && Find<TextBox>(card,"note").Text=="保留这句",
                "the title and note follow an explicit round trip");
            Find<TextBox>(card,"title").Text="晚场";
            Find<TextBox>(card,"note").Text="关窗后也保留";
            Hit(card,"share-close");
            Assert(app.Tuner.Open && !app.Share.Open,"return from card to the source draft");
            Hit(file,"tune-card");
            Assert(Find<TextBox>(card,"title").Text=="晚场" && Find<TextBox>(card,"note").Text=="关窗后也保留",
                "closing the card and reopening it preserves its new caption");
            desktop.Text=Parameters;
            Hit(card,"paste-file"); Wait(app);
            Find<TextBox>(card,"title").Text="另一份卡片";
            Hit(card,"share-close"); Hit(file,"tune-card");
            Assert(Find<TextBox>(card,"title").Text=="晚场" && Find<TextBox>(card,"note").Text=="关窗后也保留",
                "an unrelated card never renames the source draft");
            Hit(card,"share-close");
            Hit(file,"tune-close");
            Hit(app.Main.Panel,"share");
            Hit(card,"receive-tab"); Hit(card,"another");
            desktop.Text=CodeExample;
            Hit(card,"paste"); Wait(app);
            Assert(!Exists(card,"edit-received") && desktop.Opened==null && bus.Writes.Count==0,
                "official references have no invented filters and the entire workflow is offline");
            app.Shutdown();
        }

        static void DraftProtection()
        {
            var bus=new TestDevices();
            bus.Plug(A,1);
            var host=new VirtualDesktop { Text=Parameters };
            var app=Make(bus,host);
            var view=app.Tuner.Workspace;
            app.Start(false,false); Wait(app);
            Hit(app.Main.Panel,"tune");
            Find<TextBox>(view,"tune-gain").Text="1.25";
            Hit(view,"tune-close");
            Hit(app.Main.Panel,"tune");
            Assert(Find<TextBox>(view,"tune-gain").Text=="1.25","collapsing the editor preserves the draft");
            Hit(view,"tune-paste"); Wait(app);
            Assert(Exists(view,"tune-keep") && Find<Button>(view,"tune-keep").IsDefault && !Find<Button>(view,"tune-copy").IsEnabled,
                "a valid new file waits for a deliberate choice before replacing unsaved edits");
            Capture(view,"57-Replace");
            Hit(view,"tune-keep");
            Assert(Find<TextBox>(view,"tune-gain").Text=="1.25" && !Exists(view,"tune-discard"),
                "keep editing returns to the intact draft");
            Hit(view,"tune-paste"); Wait(app);
            host.CancelSave=true;
            Hit(view,"tune-save-first");
            Assert(Exists(view,"tune-keep") && host.SavedFile==null, "cancelling Save As never discards the draft");
            host.CancelSave=false;
            Hit(view,"tune-save-first");
            Assert(!Exists(view,"tune-keep") && System.Text.Encoding.ASCII.GetString(host.SavedFile).Contains("Gain 1.25 dB") &&
                Find<TextBox>(view,"tune-gain").Text=="2.5", "save the old values before replacing the editor with new ones");
            Hit(view,"tune-new");
            Assert(!Exists(view,"tune-discard"),"no confirmation when a clean file is replaced");
            Find<TextBox>(view,"tune-gain").Text="1.5";
            Hit(view,"tune-new");
            Hit(view,"tune-discard");
            Assert(Find<TextBox>(view,"tune-gain").Text=="0" && !Find<Button>(view,"tune-undo").IsEnabled,
                "explicit discard starts a clean undo history");
            Find<TextBox>(view,"tune-hz").Text="800";
            Hit(view,"tune-close");
            app.OpenMenu(); Wait(app);
            Hit(app.Tray.Menu,"tray-quit");
            Assert(Words(app.Dialogs.Dialog).Contains("未保存") && Exists(app.Dialogs.Dialog,"return-tuning"),
                "quitting warns about a hidden draft");
            Hit(app.Dialogs.Dialog,"return-tuning");
            Assert(app.Tuner.Open && app.Dialogs.Kind==DialogKind.None && Find<TextBox>(view,"tune-hz").Text=="800" && bus.Writes.Count==0,
                "return from exit to the unsaved document");
            app.Shutdown();
        }

        static void BandEditor()
        {
            var bus=new TestDevices();
            bus.Plug(A,1);
            var desktop = new VirtualDesktop { Text=Parameters };
            var client=Make(bus,desktop);
            client.Start(false,false); Wait(client);
            var view=client.Tuner.Workspace;
            Hit(client.Main.Panel,"tune");
            Capture(view,"53-New-blank");
            Hit(view,"tune-paste"); Wait(client);
            Capture(view,"54-Opened");
            Hit(view,"tune-band-2");
            Assert(Find<TextBox>(view,"tune-hz").Text=="320" && Find<TextBox>(view,"tune-gain").Text=="-1.7" &&
                Find<TextBox>(view,"tune-q").Text=="1","selecting a band populates its precise values");
            Find<TextBox>(view,"tune-hz").Text="540";
            Find<TextBox>(view,"tune-gain").Text="-3.2";
            Find<TextBox>(view,"tune-q").Text=".825";
            Hit(view,"kind-HSC");
            Hit(view,"tune-copy");
            Assert(desktop.Text.Contains("Filter 2: ON HSC Fc 540 Hz Gain -3.2 dB Q 0.825"),
                "editable values and type appear in the canonical TXT");
            Capture(view,"55-Changed");
            Hit(view,"tune-band-10");
            Assert(!Find<TextBox>(view,"tune-hz").IsEnabled && !Find<ToggleButton>(view,"band-enabled").IsChecked.Value,
                "selecting a disabled band leaves it off");
            Hit(view,"band-enabled");
            Hit(view,"kind-LSC");
            Find<TextBox>(view,"tune-hz").Text="110";
            Find<TextBox>(view,"tune-gain").Text="2.5";
            Hit(view,"tune-copy");
            Assert(desktop.Text.Contains("Filter 10: ON LSC Fc 110 Hz Gain 2.5 dB Q 0.707"),"enabled tenth band retains its Q");
            Find<TextBox>(view,"tune-q").Text="48";
            Assert(!Find<Button>(view,"tune-save").IsEnabled && Words(view).Contains("Q 值范围"),
                "out-of-range Q is visible and cannot be exported");
            Capture(view,"56-Invalid");
            Find<TextBox>(view,"tune-q").Text="1";
            Hit(view,"band-enabled"); Hit(view,"tune-copy");
            Assert(desktop.Text.Contains("10: OFF LSC Fc 110 Hz Gain 2.5 dB Q 1"), "turning off keeps edits for later");
            Hit(view,"tune-reset"); Hit(view,"tune-copy");
            Assert(desktop.Text==PeqFile.Parse(Parameters).ToText(), "one click restores all original filter values");
            Hit(view,"tune-undo"); Hit(view,"tune-copy");
            Assert(desktop.Text.Contains("10: OFF LSC Fc 110 Hz Gain 2.5 dB Q 1") && bus.Writes.Count==0,
                "reset itself is undoable and the local workspace never issues an EQ switch");
            client.Shutdown();
        }

        static void PreampField()
        {
            var bus = new TestDevices();
            bus.Plug(A,3);
            var host = new VirtualDesktop();
            var app=Make(bus,host);
            app.Start(false,false); Wait(app);
            Hit(app.Main.Panel,"tune");
            var sheet=app.Tuner.Workspace;
            var edit=Find<TextBox>(sheet,"tune-preamp");
            edit.Text="-";
            Assert(Words(sheet).Contains("前级范围") && !Find<Button>(sheet,"tune-save").IsEnabled &&
                !Find<Button>(sheet,"tune-copy").IsEnabled, "incomplete gain entry blocks export, including stale parameters");
            edit.Text="-5.25";
            Hit(sheet,"tune-copy");
            Assert(PeqFile.Parse(host.Text).Preamp==-5.25 && !Words(sheet).Contains("前级范围"),
                "a valid preamp edit recovers without rounding to slider ticks");
            Find<Slider>(sheet,"tune-preamp-slider").Value=-3.4;
            Hit(sheet,"tune-copy");
            Assert(PeqFile.Parse(host.Text).Preamp==-3.4 && edit.Text=="-3.4" && bus.Writes.Count==0,
                "preamp slider, number and exported file agree without a device write");
            app.Shutdown();
        }

        static void ShowResponse()
        {
            var bus=new TestDevices();
            var host=new VirtualDesktop { Text="Preamp: -2 dB\nFilter 1: ON PK Fc 1000 Hz Gain 6 dB Q 2" };
            var app=Make(bus,host);
            app.Start(false,false); Wait(app);
            Hit(app.Main.Panel,"tune");
            var sheet=app.Tuner.Workspace;
            Hit(sheet,"tune-paste"); Wait(app);
            Capture(sheet,"51-Boost");
            Assert(Exists(sheet,"tune-curve") && Words(sheet).Contains("48 kHz") && Words(sheet).Contains("+4.0 dB") &&
                Words(sheet).Contains("可能削波"), "display local response and an explicit estimated peak warning");
            Hit(sheet,"tune-margin"); Hit(sheet,"tune-copy");
            Capture(sheet,"52-Margin");
            Assert(PeqFile.Parse(host.Text).Preamp==-7 && Words(sheet).Contains("-1.0 dB") && !Words(sheet).Contains("可能削波"),
                "the user can attenuate a local copy for one dB of estimated headroom");
            Assert(Find<Button>(sheet,"tune-original").IsEnabled && bus.Writes.Count==0, "comparison is available after adjustment without touching USB");
            Hit(sheet,"tune-original");
            Hit(sheet,"tune-undo"); Hit(sheet,"tune-copy");
            Assert(PeqFile.Parse(host.Text).Preamp==-2 && !Find<Button>(sheet,"tune-original").IsEnabled,
                "undo restores the source response");
            Hit(sheet,"tune-redo"); Hit(sheet,"tune-copy");
            Assert(PeqFile.Parse(host.Text).Preamp==-7, "redo restores the attenuated copy");
            Hit(sheet,"tune-undo");
            host.Text="Preamp: -1 dB\n"+
                string.Join("\n",Enumerable.Range(1,10).Select(n=>"Filter "+n+": ON PK Fc 19987 Hz Gain 12 dB Q 20"));
            Hit(sheet,"tune-paste"); Wait(app);
            Assert(!Find<Button>(sheet,"tune-margin").IsEnabled && Words(sheet).Contains("降低频段增益"),
                "never offer an impossible margin even with the largest supported attenuation");
            Capture(sheet,"52-Extreme");
            app.Shutdown();
        }

        static void StudioEntry()
        {
            var bus=new TestDevices();
            var desktop=new VirtualDesktop();
            var app=Make(bus,desktop);
            app.Start(false,false); Wait(app);
            var panel=app.Main.Panel;
            Hit(panel,"tune");
            var view=app.Tuner.Workspace;
            Assert(app.Modal && app.Tuner.Open && !app.Share.Open && Words(view).Contains("调音台") &&
                Words(view).Contains("本地") && desktop.Opened==null,
                "local editor opens even with no USB device and does not open the browser");
            desktop.Text=Parameters;
            Hit(view,"tune-paste"); Wait(app);
            Assert(Words(view).Contains("4 段"),
                "paste a parameter file in the offline workspace");
            Hit(view,"tune-save");
            Assert(desktop.SavedExtension=="txt" && System.Text.Encoding.ASCII.GetString(desktop.SavedFile)==PeqFile.Parse(Parameters).ToText(),
                "editor exports exact normalized TXT and leaves source alone");
            desktop.Text=CodeExample;
            Hit(view,"tune-paste"); Wait(app);
            Assert(Words(view).Contains("分享中心") && desktop.Opened==null, "a reference has no editable filter data");
            Hit(view,"tune-copy");
            Assert(desktop.Text==PeqFile.Parse(Parameters).ToText(),"failed replacement preserves the known draft");
            foreach(string name in new[]{"Vocal","Live","Warm"})
            {
                Hit(view,"tune-examples"); Hit(view,"example-"+name);
                Hit(view,"tune-copy");
                Assert(desktop.Text==PeqFile.Parse(Asset.Text("Example."+name+".txt")).ToText(),
                    "the same example TXT opens in the web and desktop tools "+name);
            }
            Hit(view,"tune-new");
            Hit(view,"tune-copy");
            Assert(PeqFile.Parse(desktop.Text).Count==1 && PeqFile.Parse(desktop.Text).Curve(100).All(y=>Math.Abs(y)<.00001),
                "start a neutral local document with one enabled band");
            Hit(view,"tune-close");
            Assert(!app.Modal && app.PanelOpen && bus.Writes.Count==0, "close editor to return to the original panel");
            app.Shutdown();
        }

        static void ParameterTests()
        {
            var draft=new TuningDraft(PeqFile.Parse("Preamp: -4 dB\nFilter 1: ON PK Fc 1000 Hz Gain 1 dB Q 1"));
            Throws<ArgumentOutOfRangeException>(()=>draft.SetValue(Parameter.Frequency,20001),"upper frequency limit");
            Throws<ArgumentOutOfRangeException>(()=>draft.SetValue(Parameter.Frequency,19),"lower frequency limit");
            Throws<ArgumentOutOfRangeException>(()=>draft.SetValue(Parameter.Preamp,-30.1),"preamp limit");
            Throws<ArgumentOutOfRangeException>(()=>draft.SetValue(Parameter.Gain,12.1),"band gain limit");
            Throws<ArgumentOutOfRangeException>(()=>draft.SetValue(Parameter.Q,.099),"minimum Q");
            Throws<ArgumentOutOfRangeException>(()=>draft.SetValue(Parameter.Q,20.1),"maximum Q");
            Throws<ArgumentOutOfRangeException>(()=>draft.SetValue(Parameter.Gain,double.NaN),"NaN rejected");
            Throws<ArgumentOutOfRangeException>(()=>draft.SetValue(Parameter.Frequency,double.PositiveInfinity),"infinite frequency rejected");
            Throws<ArgumentException>(()=>draft.SetKind("LP"),"limit the editor to exportable filters");
            Assert(!draft.Dirty && !draft.CanUndo, "invalid edits never replace valid data");
            Near(ParameterSpec.Gain.Parse("−3．5"),-3.5,0,"local numeric controls accept a pasted minus and full-width dot");
            Near(ParameterSpec.Frequency.Parse("19997.00381742"),19997.00381742,1e-9,"keep permitted fractional frequencies");
            const string precise="2760.55757251";
            double hz;
            Assert(ParameterSpec.Frequency.TryRead(precise,out hz) && ParameterSpec.Format(hz)==precise,
                "legal eight-decimal values survive .NET Framework parser rounding");
            draft.SetValue(Parameter.Frequency,hz);
            Assert(PeqFile.Parse(draft.Export().ToText()).ToText().Contains("Fc "+precise+" Hz"),
                "editor and TXT agree on the full fractional value");
            draft.Undo();
            Throws<ArgumentOutOfRangeException>(()=>draft.SetValue(Parameter.Frequency,1000.000000001),
                "avoid silently dropping a ninth decimal on direct edits");
            foreach(string bad in new[]{"3,000","1e2","+","NaN","Infinity","1.123456789"})
            {
                double parsed;
                Assert(!ParameterSpec.Gain.TryRead(bad,out parsed), "ambiguous or incomplete number is not committed: "+bad);
            }
            draft.BeginGesture();
            for(int i=0;i<=120;i++) draft.SetValue(Parameter.Gain,i/10.0);
            draft.EndGesture();
            Assert(draft.Band(1).Gain==12 && draft.CanUndo,"a continuous slider drag previews its last position");
            draft.Undo();
            Assert(!draft.Dirty && !draft.CanUndo && draft.CanRedo,"undo returns directly to the value before the drag");
            draft.BeginGesture();
            draft.SetValue(Parameter.Gain,-1); draft.SetValue(Parameter.Gain,1);
            draft.EndGesture();
            Assert(!draft.CanUndo && draft.CanRedo && !draft.Dirty, "dragging back to the origin preserves the redo branch");
            draft.Redo();
            Assert(draft.Band(1).Gain==12,"redo restores the last slider position");
        }

        static void DraftTests()
        {
            const string raw="Preamp: -4.25 dB\r\n"+
                "Filter 2: ON LSC Fc 94.5 Hz Gain 1.4 dB Q 0.70710678\r\n"+
                "Filter 10: OFF HSC Fc 8265 Hz Gain -2.0 dB Q 1.22";
            var input=PeqFile.Parse(raw);
            string baseline=input.ToText();
            var draft=new TuningDraft(input);
            Assert(!draft.Dirty && draft.Selected==2 && !draft.CanUndo && draft.CanExport, "start at the first enabled band of a sparse file");
            input.Filters[0].Gain=11;
            Assert(draft.Export().ToText()==baseline && draft.Export().Filters.Count==10, "editing owns a detached ten-slot copy");
            draft.Select(10);
            draft.Toggle(10);
            Assert(draft.Dirty && draft.Export().Count==2 && draft.Export().ToText().Contains("10: ON HSC Fc 8265 Hz Gain -2.0 dB Q 1.22"),
                "enabling a dormant slot preserves its kind and exact parameters");
            draft.SetKind("PK");
            draft.SetValue(Parameter.Frequency,8000);
            draft.SetValue(Parameter.Gain,2.3);
            draft.SetValue(Parameter.Q,.77);
            draft.SetValue(Parameter.Preamp,-5.25);
            string edited=draft.Export().ToText();
            Assert(edited.Contains("Preamp: -5.25 dB") && edited.Contains("Filter 10: ON PK Fc 8000 Hz Gain 2.3 dB Q 0.77") &&
                edited.Contains("Q 0.70710678") && draft.Original.ToText()==baseline, "changing one band leaves unrelated precision and the original intact");
            draft.MarkSaved();
            draft.Reset();
            Assert(draft.Dirty && draft.Export().ToText()==baseline,"reset goes back to the imported source");
            draft.Undo();
            Assert(!draft.Dirty && draft.Export().ToText()==edited && draft.CanRedo, "undo reset returns to the saved copy");
            draft.Redo();
            Assert(draft.Export().ToText()==baseline && draft.CanUndo, "redo replays the exact file");
            draft.Undo(); draft.Undo();
            Assert(draft.Preamp==-4.25 && draft.Dirty, "undo is one edit at a time");
            draft.SetValue(Parameter.Preamp,-8);
            Assert(!draft.CanRedo && draft.Selected==10, "a new change replaces the redo branch");
            draft.Toggle(2); draft.Toggle(10);
            Assert(!draft.CanExport,"do not export a preset with all bands disabled");
            Throws<InvalidOperationException>(()=>draft.Export(),"all-off cannot be handed to the card exporter");
            draft.Undo();
            Assert(draft.CanExport && draft.Export().Count==1, "undo all-off restores the last band");
        }

        static void Near(double actual, double expected, double tolerance, string message)
        {
            Assert(Math.Abs(actual-expected)<=tolerance,message+" ("+actual.ToString("F5",CultureInfo.InvariantCulture)+")");
        }

        static void ResponseTests()
        {
            const string one="Preamp: -3 dB\r\nFilter 1: ON PK Fc 1057 Hz Gain 6.0 dB Q 20\r\n";
            var peq=PeqFile.Parse(one);
            var plot=new PeqResponse(peq);
            Near(plot.At(1057),3,.000001,"PK adds the specified gain at center");
            Near(plot.Peak,3,.00001,"find the peak even between graph pixels at high Q");
            Near(plot.SuggestedPreamp,-7,.0001,"one decibel of simulated headroom");
            Near(peq.Preamp,-3,0,"analysis never changes a parameter");
            foreach (string type in new[]{"LSC","HSC"})
            {
                var shelf=new PeqResponse(PeqFile.Parse(one.Replace("PK",type).Replace("Q 20","Q .707")));
                Near(shelf.At(1057),0,.00001,"shelf midpoint is half the band gain plus preamp "+type);
                Near(shelf.At(type=="LSC"?20:20000),3,.001,"shelf boosted end "+type);
                Near(shelf.At(type=="LSC"?20000:20),-3,.001,"shelf unaffected end "+type);
                string edge="Preamp: -6 dB\nFilter 1: ON "+type+" Fc "+(type=="LSC"?20:20000)+" Hz Gain 12 dB Q ";
                var border=new PeqResponse(PeqFile.Parse(edge+"0.707"));
                Near(border.Peak,0,.0001,"keep the visible peak inside the graph "+type);
                Near(border.FullPeak,6,.0001,"include the shelf plateau in the estimated peak "+type);
                Near(border.SuggestedPreamp,-13,.0001,"allow for both ends of the digital spectrum "+type);
                var ringing=new PeqResponse(PeqFile.Parse(edge+"20"));
                Near(ringing.Peak,0,.0001,"off-screen resonance is not a point inside the graph "+type);
                Near(ringing.FullPeak,29.52047,.001,"refine the resonance outside the plot "+type);
                Near(ringing.SuggestedPreamp,-30,0,"clamp the suggested preamp for an off-screen resonance "+type);
                Assert(!ringing.CanReserveMargin,"an out-of-band peak can exceed available preamp attenuation "+type);
                Assert(ringing.Trace(33).All(p=>p.Hz>=20 && p.Hz<=20000),"no off-screen plot knots "+type);
            }
            var inverse=PeqFile.Parse(one+"Filter 2: ON PK Fc 1057 Hz Gain -6.0 dB Q 20\r\nFilter 3: OFF PK Fc 1000 Hz Gain 12 dB Q .1");
            var flat=new PeqResponse(inverse);
            Near(flat.Peak,-3,.000001,"inverse bells cancel, disabled bands are ignored");
            Near(flat.SuggestedPreamp,-3,.000001,"never increase an already sufficient preamp");
            Throws<ArgumentOutOfRangeException>(()=>plot.At(double.NaN),"reject nonfinite cursor position");
            Throws<ArgumentOutOfRangeException>(()=>plot.At(24000),"response limited to the displayed range");
            var narrow = new PeqResponse(PeqFile.Parse("Preamp: -1 dB\n"+
                string.Join("\n",Enumerable.Range(1,10).Select(n=>"Filter "+n+": ON PK Fc 19987 Hz Gain 12 dB Q 20"))));
            Near(narrow.Peak,119,.001,"ten overlapping high-Q bands close to the upper plot edge");
            Near(narrow.SuggestedPreamp,-30,0,"never propose attenuation beyond the supported preamp");
        }
    }
}

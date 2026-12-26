using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace PocketEQ
{
    internal static partial class Tests
    {
        static void PlotEditing()
        {
            var cut=new PeqResponse(PeqFile.Parse("Preamp: -1 dB\n"+
                string.Join("\n",Enumerable.Range(1,10).Select(n=>"Filter "+n+": ON PK Fc 19855 Hz Gain -12 dB Q 20"))));
            Near(cut.Trough,-121,.0001,"a narrow cut fits the vertical axis even between samples");
            var line=cut.Trace(400);
            Assert(line.Any(pt=>Math.Abs(pt.Hz-19855)<.001 && Math.Abs(pt.Db+121)<.0001) &&
                line.Zip(line.Skip(1),(a,b)=>a.Hz<b.Hz).All(v=>v) && line[0].Hz==20 && line.Last().Hz==20000,
                "the drawn line includes the exact marker in strict frequency order");
            var bus=new TestDevices();
            var host=new VirtualDesktop { Text=
                "Preamp: -3.2 dB\nFilter 1: ON LSC Fc 90 Hz Gain 2 dB Q .7\n"+
                "Filter 3: ON PK Fc 1100.12345678 Hz Gain -1.06666666 dB Q 2.125\n"+
                "Filter 8: OFF HSC Fc 9000 Hz Gain 3 dB Q .7" };
            string source=PeqFile.Parse(host.Text).ToText();
            var client=Make(bus,host);
            client.Start(false,false); Wait(client);
            Hit(client.Main.Panel,"tune");
            var w=client.Tuner.Workspace;
            Hit(w,"tune-paste"); Wait(client);
            Capture(w,"78-Before-drag");
            var graph=Find<ResponsePlot>(w,"tune-curve");
            Assert(!graph.BeginAdjustment(new Point(0,0),false) && !graph.BeginAdjustment(graph.Marker(8),false),
                "off-band and background clicks cannot edit parameters");
            Point anchor=graph.Marker(3);
            Assert(graph.BeginAdjustment(anchor,false),"grab the visible third marker");
            graph.AdjustTo(anchor+new Vector(1,1)); graph.FinishAdjustment(false);
            Assert(!client.Tuner.Unsaved && !Find<Button>(w,"tune-undo").IsEnabled &&
                Find<TextBox>(w,"tune-hz").Text=="1100.12345678", "click selects a marker without rounding or dirtying it");
            graph.BeginAdjustment(anchor,false);
            graph.AdjustTo(anchor+new Vector(0,-12));
            Assert(Find<TextBox>(w,"tune-hz").Text=="1100.12345678","vertical adjustment preserves exact frequency");
            graph.FinishAdjustment(true);
            Assert(!client.Tuner.Unsaved && !Find<Button>(w,"tune-undo").IsEnabled,"cancel leaves no history entry");
            graph.BeginAdjustment(anchor,false);
            graph.AdjustTo(anchor+new Vector(30,0));
            Assert(Find<TextBox>(w,"tune-gain").Text=="-1.06666666","horizontal adjustment preserves original gain");
            graph.FinishAdjustment(true);
            var durations=new List<double>();
            graph.BeginAdjustment(anchor,false);
            var stationary=Find<Button>(w,"tune-band-1");
            var moving=Find<Button>(w,"tune-band-3");
            var firstHint=stationary.ToolTip;
            var selectedHint=AutomationProperties.GetName(moving);
            var inputGc=GC.CollectionCount(0);
            for(int i=1; i<=96; i++)
            {
                var lap=Stopwatch.StartNew();
                graph.AdjustTo(anchor+new Vector(i,-i/4.0));
                durations.Add(lap.Elapsed.TotalMilliseconds);
            }
            int collections=GC.CollectionCount(0)-inputGc;
            bool retained=ReferenceEquals(stationary.ToolTip,firstHint);
            Assert(moving.IsTabStop && !stationary.IsTabStop && selectedHint!=AutomationProperties.GetName(moving),
                "the selected row keeps its keyboard stop and announces live values");
            Capture(w,"79-Drag");
            graph.FinishAdjustment(false);
            Hit(w,"tune-copy");
            var after=PeqFile.Parse(host.Text);
            var band=after.Filters.Single(f=>f.Index==3);
            Assert(band.Hz>2000 && band.Gain>0 && band.Q==2.125 && after.Preamp==-3.2 && !after.Filters.Single(f=>f.Index==8).On,
                "a two-axis drag edits only the selected frequency and gain");
            Assert(!graph.Adjusting,"end stops the pointer interaction");
            Hit(w,"tune-undo"); Hit(w,"tune-copy");
            Assert(selectedHint==AutomationProperties.GetName(moving),"undo restores all eight digits in the accessible label");
            Assert(host.Text==source && !client.Tuner.Unsaved && !Find<Button>(w,"tune-undo").IsEnabled,
                "a continuous plot gesture is one undo step");
            graph.BeginAdjustment(anchor,true);
            graph.AdjustTo(anchor+new Vector(96,-24));
            double fine=ParameterSpec.Frequency.Parse(Find<TextBox>(w,"tune-hz").Text);
            Assert(fine>1100 && fine<band.Hz,"Shift starts a fine adjustment");
            graph.FinishAdjustment(true);
            Assert(Find<Button>(w,"tune-redo").IsEnabled,"cancel preserves the redo branch");
            graph.BeginAdjustment(anchor,false);
            graph.AdjustTo(new Point(-10000,-10000));
            Assert(Find<TextBox>(w,"tune-hz").Text=="20" && Find<TextBox>(w,"tune-gain").Text=="12",
                "dragging past the upper left edge clamps both fields");
            graph.AdjustTo(new Point(10000,10000));
            Assert(Find<TextBox>(w,"tune-hz").Text=="20000" && Find<TextBox>(w,"tune-gain").Text=="-12",
                "dragging past the lower right edge clamps both fields");
            graph.AdjustTo(anchor); graph.FinishAdjustment(false);
            Assert(!client.Tuner.Unsaved && Find<Button>(w,"tune-redo").IsEnabled,
                "a round trip to the anchor retains exact imported precision");
            Find<TextBox>(w,"tune-hz").Text="x";
            Assert(!stationary.IsEnabled && !moving.IsEnabled,"invalid input also blocks selection of untouched bands");
            Assert(!graph.BeginAdjustment(anchor,false),"a graph edit cannot mask a pending invalid number");
            Hit(w,"tune-undo");
            Assert(stationary.IsEnabled && moving.IsEnabled,"validating a field restores every row");
            Hit(w,"tune-close");
            Hit(client.Main.Panel,"share");
            Hit(client.Share.Sheet,"receive-tab");
            Hit(client.Share.Sheet,"paste"); Wait(client);
            var receipt=Find<ResponsePlot>(client.Share.Sheet,"received-plot");
            Capture(client.Share.Sheet,"79-Read-only");
            Assert(!receipt.BeginAdjustment(receipt.Marker(3),false) && bus.Writes.Count==0 && host.Opened==null,
                "received charts are read-only and no graph action changes the device");
            client.Shutdown();
            Console.WriteLine("Elapsed plot input handling, no compositing, ms: p50 {0:F2}, p95 {1:F2}",
                durations.OrderBy(v=>v).ElementAt(47),durations.OrderBy(v=>v).ElementAt(91));
            Console.WriteLine("Generation 0 collections during input: "+collections);
            Assert(retained,"a drag does not rebuild the nine unrelated row hints");
        }
    }
}

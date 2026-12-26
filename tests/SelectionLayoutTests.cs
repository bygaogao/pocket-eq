using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace PocketEQ
{
    internal static partial class Tests
    {
        static double[] LabelBounds(Surface view,params string[] ids)
        {
            view.Fit();
            return ids.SelectMany(id=>{
                var button=Find<Button>(view,id);
                var title=Ui.Descendants(button).OfType<TextBlock>().First();
                return new[]{button.TranslatePoint(new Point(),view.Body).X,button.ActualWidth,
                    title.TranslatePoint(new Point(),view.Body).X,title.ActualWidth};
            }).ToArray();
        }

        static void FixedTabs(Presenter app)
        {
            var home=app.Main.Panel;
            Hit(home,"share");
            var sheet=app.Share.Sheet;
            var tabs=LabelBounds(sheet,"send-tab","receive-tab");
            Hit(sheet,"receive-tab");
            Assert(tabs.SequenceEqual(LabelBounds(sheet,"send-tab","receive-tab")) &&
                AutomationProperties.GetItemStatus(Find<Button>(sheet,"receive-tab"))=="已选",
                "highlighting a sharing tab never pushes its label or neighbour");
            Hit(sheet,"share-close");
            Hit(home,"tune");
            var tuner=app.Tuner.Workspace;
            Find<TextBox>(tuner,"tune-gain").Text="2";
            var width=LabelBounds(tuner,"tune-original");
            Hit(tuner,"tune-original");
            Assert(width.SequenceEqual(LabelBounds(tuner,"tune-original")) &&
                AutomationProperties.GetItemStatus(Find<Button>(tuner,"tune-original"))=="未对照",
                "the overlay control has the same label and width in both states");
            Hit(tuner,"tune-close");
            Hit(home,"settings");
            Find<Expander>(home,"extra-skins").IsExpanded=true;
            const string skin="skin-custom/Iris.skin";
            var previous=Ui.Descendants(Find<Button>(home,skin)).OfType<TextBlock>().First().Text;
            Hit(home,skin);
            var current=Find<Button>(home,skin);
            Assert(Ui.Descendants(current).OfType<TextBlock>().First().Text==previous &&
                AutomationProperties.GetItemStatus(current)=="已选","selecting a local skin preserves its full title");
            Capture(home,"96-Custom-appearance");
            Hit(home,"back");
        }

        // Compare measured control and text positions, not just the outer window.
        static double[] QuickGeometry(Surface bar,string stage)
        {
            bar.Fit();
            var numbers=new System.Collections.Generic.List<double>{bar.View.Width};
            double first=Find<Button>(bar,"mini1").ActualWidth;
            for(int i=1;i<=3;i++)
            {
                var button=Find<Button>(bar,"mini"+i);
                var title=Ui.Descendants(button).OfType<TextBlock>().Single();
                Point start=button.TranslatePoint(new Point(),bar.Body);
                Point center=title.TranslatePoint(new Point(title.ActualWidth/2,title.ActualHeight/2),bar.Body);
                Assert(Math.Abs(center.X-start.X-button.ActualWidth/2)<=.75,stage+" centered label "+i);
                Assert(Math.Abs(button.ActualWidth-first)<=.5 && start.X+button.ActualWidth<=bar.Body.ActualWidth+.5,
                    stage+" equal, visible targets "+i);
                Assert(!Ui.Descendants(button).OfType<System.Windows.Shapes.Path>().Any() &&
                    !title.Text.Contains("✓"),stage+" plain text only in the switch target "+i);
                numbers.AddRange(new[]{start.X,start.Y,button.ActualWidth,button.ActualHeight,
                    center.X,center.Y,title.ActualWidth,title.ActualHeight});
            }
            return numbers.ToArray();
        }

        static double[] PanelGeometry(Surface panel)
        {
            panel.Fit();
            return Enumerable.Range(1,3).SelectMany(i=>{
                var row=Find<RadioButton>(panel,"eq"+i);
                var title=Ui.Descendants(row).OfType<TextBlock>().Last();
                var text=title.TranslatePoint(new Point(),panel.Body);
                var box=row.TranslatePoint(new Point(),panel.Body);
                return new[]{box.X,box.Y,row.ActualHeight,text.X,text.Y,title.ActualWidth,title.ActualHeight};
            }).ToArray();
        }

        static double[] TrayGeometry(Surface menu)
        {
            menu.Fit();
            var numbers=new System.Collections.Generic.List<double>{menu.View.Width,menu.View.Height};
            foreach(var key in new[]{"tray1","tray2","tray3","tray-bar","tray-settings","tray-quit"})
            {
                var button=Find<Button>(menu,key);
                var origin=button.TranslatePoint(new Point(),menu.Body);
                numbers.AddRange(new[]{origin.X,origin.Y,button.ActualWidth,button.ActualHeight});
                if (key.Length!=5) continue;
                var label=Ui.Descendants(button).OfType<TextBlock>().Last();
                var center=label.TranslatePoint(new Point(label.ActualWidth/2,label.ActualHeight/2),menu.Body);
                numbers.AddRange(new[]{center.X,center.Y,label.ActualWidth});
            }
            return numbers.ToArray();
        }

        static void SelectionLayout()
        {
            var bus=new TestDevices();
            bus.Plug(A,1);
            var prefs=new Prefs(Path.Combine(temp,"selection-layout")) {
                ReducedMotion=true,Mini=true,Theme="Sleeve" };
            var app=Make(bus,new VirtualDesktop(),prefs);
            var bar=app.Mini.Bar;
            var panel=app.Main.Panel;
            app.Start(false,false); Wait(app);
            var labels=new[]{
                new[]{"人声","现场","暖厚"},new[]{"Vocal","Live","Warm"},
                new[]{"近","Live at 10","电影原声带"},new[]{"录音室现场长名称1","录音室现场长名称2","录音室现场长名称3"},
                new[]{"甲","甲","乙"},new[]{"","B","电影原声带"},new[]{"人声","现场","暖厚"}
            };
            var skins=new[]{"Sleeve","Night","Radio","custom/Iris.skin","Sleeve","Night","Sleeve"};
            var limits=new[]{600,400,360,310,298,240,216};
            for(int n=0;n<labels.Length;n++)
            {
                for(int i=0;i<3;i++) prefs.Name(A.Key,i+1,labels[n][i]);
                prefs.Theme=skins[n];
                bar.WidthLimit=limits[n];
                app.Appearance.Apply(prefs);
                app.Redraw();
                string id=skins[n]+" "+limits[n]+" ";
                var before=QuickGeometry(bar,id+"before");
                var rows=PanelGeometry(panel);
                var tray=TrayGeometry(app.Tray.Menu);
                if(n==0) Capture(bar,"94-Mini-EQ1",3);
                for(int k=0;k<3;k++)
                {
                    int target=app.Text.Mode%3+1;
                    Hit(bar,"mini"+target);
                    var pending=QuickGeometry(bar,id+"pending");
                    Assert(before.SequenceEqual(pending),id+"pending holds every button and label position");
                    var interim=PanelGeometry(panel);
                    var waitingTray=TrayGeometry(app.Tray.Menu);
                    Assert(tray.SequenceEqual(waitingTray),id+"tray holds slot text and all command positions "+
                        string.Join(" ",tray)+" / "+string.Join(" ",waitingTray));
                    Assert(!Find<Button>(app.Tray.Menu,"tray-power").IsEnabled,
                        id+"the power action stays visible and unavailable during a switch");
                    Assert(rows.SequenceEqual(interim),id+"panel positions unchanged while waiting "+
                        string.Join(" ",rows)+" / "+string.Join(" ",interim));
                    Assert(AutomationProperties.GetItemStatus(Find<Button>(bar,"mini"+target))==Lang.T("等待确认") &&
                        !Enumerable.Range(1,3).Any(i=>Find<RadioButton>(panel,"eq"+i).IsChecked==true),
                        id+"a pending command has no confirmed fill");
                    if(n==0 && k==0) Capture(bar,"95-Mini-pending",3);
                    Wait(app);
                    var selected=QuickGeometry(bar,id+"confirmed");
                    Assert(tray.SequenceEqual(TrayGeometry(app.Tray.Menu)) &&
                        Find<Button>(app.Tray.Menu,"tray-power").IsEnabled,id+"stable tray after confirmation");
                    Assert(before.SequenceEqual(selected),id+"selection holds every button and label position");
                    Assert(rows.SequenceEqual(PanelGeometry(panel)),id+"readback holds every panel label");
                    Assert(Find<RadioButton>(panel,"eq"+target).IsChecked==true &&
                        AutomationProperties.GetItemStatus(Find<Button>(bar,"mini"+target))==Lang.T("正在使用"),
                        id+"selection is still available to assistive technology");
                    Assert(!Words(panel).Contains("正在使用") && !Words(panel).Contains("已生效"),
                        id+"no redundant visible badge on the highlighted slot");
                    if(n==0 && k<2) Capture(bar,"94-Mini-EQ"+target,3);
                    if(n==0) Capture(panel,"94-Panel-EQ"+target);
                }
            }
            Assert(bus.Writes.Count==labels.Length*3,"visual changes never introduce extra selections");
            FixedTabs(app);
            Assert(bus.Writes.Count==labels.Length*3,"switching tools never changes the device");
            app.Shutdown();
        }
    }
}

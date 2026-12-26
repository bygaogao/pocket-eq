using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Bounds=System.Drawing.Rectangle;
using Pixel=System.Drawing.Point;
using Physical=System.Drawing.Size;

namespace PocketEQ
{
    internal static partial class Tests
    {
        static void LayoutTests()
        {
            var bus=new TestDevices();
            var app=Make(bus);
            app.Start(false,false);Wait(app);
            Capture(app.Main.Panel,"01-no-qr");
            var first=new Unit(A.Path,"PCIROOT(0)#PCI(1400)#USBROOT(0)#USB(4)#USB(2)#USBMI(0)\0OTHER#USB(3)");
            var second=new Unit(B.Path,"PCIROOT(1)#USBROOT(0)#USB(6)");
            Assert(first.Port=="4.2" && second.Port=="6" && first.Key==A.Key && second.Key==B.Key && B.Port=="","optional USB port label does not change identity");
            bus.Plug(first,1);
            bus.Plug(second,2);
            app.Poll();Wait(app);
            Assert(app.Session.Status==Connection.Choose && !Exists(app.Main.Panel,"eq1"),"never guess first of two");
            Hit(app.Main.Panel,"choose");
            Capture(app.Main.Panel,"23-Devices");
            Assert(Words(app.Main.Panel).Contains("USB 4.2") && Words(app.Main.Panel).Contains("USB 6") && bus.Reads==0, "distinct device ports without polling unselected units");
            Hit(app.Main.Panel,"control-"+A.Key); Wait(app);
            Assert(app.Text.Key==A.Key && bus.Writes.Count==0,"first multiple selection is read-only");
            string name = "十二个汉字用来测试长名称";
            foreach(int i in new[]{1,2,3}) app.Preferences.Name(A.Key,i,name);
            foreach (string version in new[]{"Sleeve","Night","Radio","custom/Iris.skin"})
            {
                app.Preferences.Theme=version;
                app.Appearance.Apply(app.Preferences);
                app.Redraw();
                Assert(app.Appearance.Name==version,"requested skin "+version);
                foreach(double scale in new[]{1,1.25,1.5})
                {
                    string suffix=version.Replace('/','-')+"-"+(int)(scale*100);
                    var panel=app.Main.Panel;
                    panel.WidthLimit=Math.Floor(1024 / scale)-16;
                    panel.HeightLimit=Math.Floor(640/scale)-60;
                    app.Main.Draw();
                    Capture(panel,"Long-"+suffix,scale);
                    Capture(app.Mini.Bar,"Widget-"+suffix,scale);
                    Assert(app.Main.Scroller.ScrollableHeight < .5, "three quick rows fully visible without scrolling "+suffix+" excess="+app.Main.Scroller.ScrollableHeight);
                    Assert(panel.View.Width==384 && app.Mini.Bar.View.Height==62,"368 by design and 46 high bar with 8 DIP perimeter "+suffix);
                    Assert(Find<Button>(panel,"hide").ActualWidth>=34 && Find<Button>(panel,"devices").ActualHeight==40,"header targets "+suffix);
                    Assert(Find<Button>(panel,"settings").ActualHeight>=34 && Find<Button>(panel,"share").ActualHeight>=34,"sticky actions "+suffix);
                    for (int i=1;i<=3;i++)
                    {
                        var slot=Find<RadioButton>(panel,"eq"+i);
                        var label=Ui.Descendants(slot).OfType<TextBlock>().First(t=>t.Text.Contains(name));
                        var mini=Find<Button>(app.Mini.Bar,"mini"+i);
                        bool iris=version=="custom/Iris.skin";
                        if (iris) Assert(Math.Abs(label.FontSize-14)<0.1 && Math.Abs(slot.ActualHeight-44)<1.2,"legacy font and row height "+suffix);
                        Assert(slot.ActualHeight>=(iris ? 42 : 60) && slot.ActualWidth>=224 && label.TextTrimming==TextTrimming.CharacterEllipsis && (string)slot.ToolTip!=null,"large row with ellipsis "+i+" "+suffix);
                        Assert(!mini.Focusable && mini.ActualWidth<=123 && mini.ToolTip.ToString().Contains(name),"nonfocusing bounded mini target "+i+" "+suffix);
                    }
                    Assert(Ui.Descendants(panel.Body).OfType<RadioButton>().Count(b=>b.IsTabStop)==1,"one tab stop on the three confirmed rows "+suffix);
                    Hit(panel,"settings");
                    panel.Fit();
                    Assert(Find<System.Windows.Controls.Primitives.ToggleButton>(panel,"autostart").ActualWidth>260 &&
                        Find<Button>(panel,"rename2").ActualWidth>260, "settings use complete rows as click targets "+suffix);
                    Assert(app.Main.Scroller.ScrollableHeight>0 && Exists(panel,"quit"),"scrollable settings at small screen "+suffix);
                    app.Main.Scroller.ScrollToEnd();
                    panel.Fit();
                    var back = Find<Button>(panel,"back");
                    Assert(back.TranslatePoint(new Point(0,0),panel.Body).Y>=0 &&
                           back.TranslatePoint(new Point(0,back.ActualHeight),panel.Body).Y<=app.Main.Scroller.TranslatePoint(new Point(0,0),panel.Body).Y+1,
                        "return from settings stays visible when scrolled "+suffix);
                    if (scale==1.5) Capture(panel,"Settings-bottom-"+suffix,scale);
                    Hit(panel,"back");
                    Hit(panel,"share");
                    app.Share.Sheet.HeightLimit=panel.HeightLimit;
                    Capture(app.Share.Sheet,"Share-"+suffix,scale);
                    Assert(Exists(app.Share.Sheet,"share-close") && Exists(app.Share.Sheet,"home-export") &&
                        !Words(app.Share.Sheet).Contains("确认写入"),"source action without boilerplate in the maker "+suffix);
                    Hit(app.Share.Sheet,"share-close");
                }
            }
            app.Preferences.Theme="Sleeve";
            app.Appearance.Apply(app.Preferences);
            bus.Slots[A.Key]=3;
            app.Poll(); Wait(app);
            foreach (double scale in new[] {1.75,2.0,2.5,3.0})
            {
                var bar=app.Mini.Bar;
                bar.WidthLimit=Math.Floor(1024/scale)-16;
                app.Mini.Draw();
                Capture(bar,"Widget-Narrow-"+(int)(scale*100),scale);
                var last=Find<Button>(bar,"mini3");
                double right=last.TranslatePoint(new Point(last.ActualWidth,0),bar.Body).X;
                Assert(right<=bar.Body.ActualWidth-3 && last.ActualWidth>=58,
                    "complete last mini target at "+scale+" right="+right+" available="+bar.Body.ActualWidth);
            }
            Assert(bus.Writes.Count==0,"layout and skin changes never touch presets");
            app.Shutdown();

            foreach(var scale in new[]{1.0,1.25,1.5})
            foreach(int left in new[]{0,-1920,1920})
            foreach(string edge in new[]{"top","bottom","left","right"})
            {
                var monitor = new Bounds(left,0,1920,1080);
                var work=monitor;
                if (edge=="left") work.X+=60;
                if (edge=="top") work.Y+=60;
                if (edge=="left" || edge=="right") work.Width-=60; else work.Height-=60;
                var icon=new Pixel(edge=="left"?left+30:left+1885,edge=="top"?30:1050);
                var size=new Physical((int)(384*scale),(int)(400*scale));
                var p=Placement.Flyout(monitor,work,icon,size,false);
                var menu=Placement.Flyout(monitor,work,icon,size,true);
                Assert(work.Contains(new Bounds(p,size)) && work.Contains(new Bounds(menu,size)),
                    "tray and panel contained "+scale+" "+edge+" "+left);
                Assert(edge=="top"?p.Y==work.Top:edge=="bottom"?p.Y+size.Height==work.Bottom:
                    edge=="left"?p.X==work.Left:p.X+size.Width==work.Right,"flyout faces away from taskbar "+scale+" "+edge+" "+left);
                var bar=Placement.Bar(work,size,-20000,99999,scale);
                Assert(work.Contains(new Bounds(bar,size)),"recover offscreen bar "+scale+" "+edge+" "+left);
            }
        }
    }
}

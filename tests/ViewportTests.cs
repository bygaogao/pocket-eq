using System;
using System.Globalization;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace PocketEQ
{
    internal static partial class Tests
    {
        // Full horizontal hit targets and labels at the compact layout transitions.
        // The vertical axis can scroll. A visually abbreviated title is allowed
        // for parameters and user names but never for an action.
        static void InspectWidth(Surface page,string id,List<string> failures)
        {
            page.Fit();
            double width=page.Body.ActualWidth;
            foreach(var button in Ui.Descendants(page.Body).OfType<ButtonBase>())
            {
                string key=Ui.Id(button);
                if (key=="" || button.Visibility!=Visibility.Visible || button.ActualHeight<1) continue;
                double x=button.TranslatePoint(new Point(),page.Body).X;
                if (x<-.75 || x+button.ActualWidth>width+.75 || button.ActualWidth<22)
                    failures.Add(id+" "+key+" button ["+Math.Round(x)+" … "+Math.Round(x+button.ActualWidth)+"] of "+width);
                for(var parent=VisualTreeHelper.GetParent(button);parent!=null;parent=VisualTreeHelper.GetParent(parent))
                {
                    var area=parent as ScrollContentPresenter;
                    if (area!=null && area.ActualWidth>0)
                    {
                        double offset=button.TranslatePoint(new Point(),area).X;
                        if (offset<-1 || offset+button.ActualWidth>area.ActualWidth+1)
                            failures.Add(id+" "+key+" leaves scroll viewport "+area.ActualWidth);
                    }
                    if (parent==page.Body) break;
                }
                if (key.StartsWith("eq") || key.StartsWith("mini") || key.StartsWith("tune-band") ||
                    key=="devices" || key=="tune-reference-clear" || key.StartsWith("favorite-")) continue;
                foreach (var text in Ui.Descendants(button).OfType<TextBlock>())
                {
                    if (text.Text.Length==0 || text.Visibility!=Visibility.Visible || text.TextWrapping!=TextWrapping.NoWrap) continue;
                    var face=new Typeface(text.FontFamily,text.FontStyle,text.FontWeight,text.FontStretch);
                    var line=new FormattedText(text.Text,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
                        face,text.FontSize,Brushes.Black,1);
                    double from=text.TranslatePoint(new Point(),page.Body).X;
                    if (from<-1 || from+line.Width>width+1.6 || line.Width>text.ActualWidth+1.6)
                        failures.Add(id+" "+key+" "+text.Text+" needs "+Math.Ceiling(line.Width)+" in "+text.ActualWidth);
                }
            }
            Assert(page.View.Width<=page.WidthLimit+16.5,id+" within horizontal limit");
        }

        static void ViewportTests(bool full=true)
        {
            var log=new List<string>();
            foreach (bool english in new[]{false,true})
            foreach (int width in full ? new[]{324,360,386,410,449,450,512,573,574,703,704,840} : new[]{324,574})
            {
                string id=(english?"en":"zh")+"-"+width+"-";
                var bus=new TestDevices();
                var desktop=new VirtualDesktop { Text=Parameters };
                var prefs=new Prefs(temp) { English=english, ReducedMotion=true, Theme=width==410||width==575?"Radio":"Sleeve" };
                var client=Make(bus,desktop,prefs);
                foreach (var page in client.Windows)
                {
                    page.WidthLimit=width;
                    page.HeightLimit=width<450?364:570;
                }
                client.Start(false,false); Wait(client);
                var home=client.Main.Panel;
                var file=client.Tuner.Workspace;
                var sheet=client.Share.Sheet;
                InspectWidth(home,id+"offline",log);
                bus.Plug(A,1);
                client.Poll(); Wait(client);
                Hit(home,"eq2"); Wait(client);
                InspectWidth(home,id+"active",log);
                client.OpenMenu(); Wait(client);
                var tray=client.Tray.Menu;
                InspectWidth(tray,id+"tray",log);
                var scroll=Ui.Descendants(tray.Body).OfType<ScrollViewer>().First();
                Assert(scroll.ScrollableHeight<.75,id+"all ten tray commands visible without scrolling");
                scroll.ScrollToEnd(); tray.Fit();
                var quit=Find<Button>(tray,"tray-quit");
                double bottom=quit.TranslatePoint(new Point(0,quit.ActualHeight),tray.Body).Y;
                Assert(quit.ActualHeight>=30 && bottom>=30 && bottom<=tray.Body.ActualHeight+1,
                    id+"tray menu keeps exit reachable in a short work area");
                if (width==324) Capture(tray,"90-"+id+"tray");
                client.DismissMenu();
                client.Show(); Wait(client);
                Hit(home,"power"); InspectWidth(client.Dialogs.Dialog,id+"confirm",log);
                Hit(client.Dialogs.Dialog,"keep");
                Hit(home,"settings"); InspectWidth(home,id+"settings",log);
                Hit(home,"keyboard"); InspectWidth(home,id+"keyboard",log);
                Hit(home,"keyboard-back"); Hit(home,"back");
                Hit(home,"tune"); Hit(file,"tune-paste"); Wait(client);
                InspectWidth(file,id+"editor",log);
                if (width==324) Capture(file,"90-"+id+"editor");
                Find<TextBox>(file,"tune-preamp").Text="-5";
                Hit(file,"tune-new");
                InspectWidth(file,id+"unsaved",log);
                Hit(file,"tune-keep");
                Hit(file,"tune-examples"); Wait(client);
                InspectWidth(file,id+"library",log);
                Hit(file,"library-set");
                InspectWidth(file,id+"set-empty",log);
                Hit(file,"set-draft");
                Find<TextBox>(file,"set-title-1").Text="Twelve notes";
                InspectWidth(file,id+"set",log);
                if (width==324) Capture(file,"90-"+id+"set");
                Hit(file,"set-back");
                Hit(file,"library-back");
                Hit(file,"tune-card");
                InspectWidth(sheet,id+"send",log);
                if (width==324) Capture(sheet,"90-"+id+"send");
                Hit(sheet,"send-official");
                InspectWidth(sheet,id+"official",log);
                Hit(sheet,"receive-tab");
                InspectWidth(sheet,id+"receive",log);
                if (width==324) Capture(sheet,"90-"+id+"receive");
                Hit(sheet,"paste"); Wait(client);
                InspectWidth(sheet,id+"table",log);
                Ui.Descendants(sheet.Body).OfType<ScrollViewer>().First().ScrollToEnd();
                if (width==324) Capture(sheet,"90-"+id+"table");
                Hit(sheet,"another");
                desktop.Text=CodeExample;
                Hit(sheet,"paste"); Wait(client);
                InspectWidth(sheet,id+"code",log);
                if (width==324) Capture(sheet,"90-"+id+"code");
                client.Shutdown();
                File.WriteAllLines(Path.Combine(Asset.Root,"viewport.txt"),log);
            }
            Lang.English=false;
            Assert(log.Count==0,"no horizontally cropped actions: "+string.Join(", ",log.Take(6)));
        }
    }
}

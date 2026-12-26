using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Controls;
using System.Windows.Threading;

namespace PocketEQ
{
    internal static partial class Tests
    {
        [DllImport("user32.dll")]
        static extern int GetGuiResources(IntPtr process, int flag);

        // Run only in Check.exe. All windows are unshown. The USB, startup,
        // file dialog and clipboard adapters are the same doubles as in ClientTests.
        static int Soak(int seconds,bool idle=false)
        {
            if (seconds<1 || seconds>28800) throw new ArgumentOutOfRangeException("seconds");
            var bus=new TestDevices();
            bus.Plug(A,1);
            var desk=new VirtualDesktop();
            var app=Make(bus,desk);
            app.Preferences.Mini=!idle;
            var watch=Stopwatch.StartNew();
            int cycle=0, writes=0, updates=0;
            var path=Path.Combine(Asset.Root,(idle?"idle-":"soak-")+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss",CultureInfo.InvariantCulture)+".csv");
            using (var output=new StreamWriter(path,false))
            using (var proc=Process.GetCurrentProcess())
            {
                output.AutoFlush=true;
                output.WriteLine("utc,seconds,cycle,case,work_ms,read_calls,total_selections,private_bytes,working_bytes,managed_bytes,handles,gdi,user,cpu_ms,forced_gc");
                app.Start(idle);
                try
                {
                    Wait(app);
                    if (idle) app.Updated+=()=>updates++;
                    do
                    {
                        Wait(app);
                        cycle++;
                        var work=Stopwatch.StartNew();
                        string scenario=idle ? "idle" : SoakCycle(app,bus,desk,cycle);
                        work.Stop();
                        writes+=bus.Writes.Count;
                        bus.Writes.Clear();
                        // Keep the real two-second UI timer alive. Returning to the
                        // dispatcher between actions drains pending layout callbacks.
                        var remaining=(long)seconds*1000-watch.ElapsedMilliseconds;
                        if (remaining>0) IdleDispatcher((int)Math.Min(remaining,Math.Max(50,10000-work.ElapsedMilliseconds)));
                        Wait(app);
                        if (bus.Writes.Count!=0) throw new Exception("Unrequested selection on idle");
                        if (idle && (writes!=0 || updates!=0 || app.Text.Mode!=1 ||
                            app.PanelOpen || app.MenuOpen || app.ToastOpen || app.BarOpen || app.Modal))
                            throw new Exception("Idle polling redrew the UI, changed a slot or exposed a window");
                        bool measure=cycle%24==0 || watch.Elapsed.TotalSeconds>=seconds;
                        if (measure)
                        {
                            GC.Collect();
                            GC.WaitForPendingFinalizers();
                            GC.Collect();
                        }
                        proc.Refresh();
                        output.WriteLine(string.Join(",",new object[] {
                            DateTime.UtcNow.ToString("o",CultureInfo.InvariantCulture), (long)watch.Elapsed.TotalSeconds,
                            cycle,scenario,work.ElapsedMilliseconds,bus.Reads,writes,proc.PrivateMemorySize64,proc.WorkingSet64,
                            GC.GetTotalMemory(false),proc.HandleCount,GetGuiResources(proc.Handle,0),
                            GetGuiResources(proc.Handle,1),(long)proc.TotalProcessorTime.TotalMilliseconds,measure?1:0
                        }));
                        if (measure && proc.PrivateMemorySize64>768L*1024*1024)
                            throw new Exception("Test memory limit reached");
                    } while (watch.Elapsed.TotalSeconds<seconds);
                }
                finally { app.Shutdown(); }
            }
            if (idle && seconds>=10 && bus.Reads<=1) throw new Exception("No periodic reads");
            Console.WriteLine("PASS "+cycle+(idle?" idle":" offscreen")+" cycles in "+(long)watch.Elapsed.TotalSeconds+
                " seconds, "+bus.Reads+" simulated I/O calls, "+writes+" requested selections");
            return 0;
        }

        static void IdleDispatcher(int ms)
        {
            var frame=new DispatcherFrame();
            var timer=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(ms) };
            timer.Tick+=(s,e)=>{ timer.Stop(); frame.Continue=false; };
            timer.Start();
            Dispatcher.PushFrame(frame);
        }

        static string SoakCycle(Presenter app,TestDevices bus,VirtualDesktop desk,int iteration)
        {
            app.Show(); Wait(app);
            var home=app.Main.Panel;
            int current=app.Text.Mode;
            if (current<1 || current>3 || app.Session.Key!=A.Key) throw new Exception("Unexpected device state");
            int next=current%3+1;
            Hit(home,"eq"+next); Wait(app);
            Hit(home,"compare"); Wait(app);
            if (app.Text.Mode!=current || app.Session.PreviousSlot!=next) throw new Exception("Comparison drift");
            string scenario;
            int round=(iteration-1)/8;
            switch ((iteration-1)%8)
            {
                case 0:
                    scenario="tray";
                    app.OpenMenu(); Wait(app);
                    Hit(app.Tray.Menu,"tray"+next); Wait(app);
                    app.DismissMenu();
                    break;
                case 1:
                    scenario="theme";
                    Hit(home,"settings");
                    Hit(home,"theme-"+new[]{"Night","Radio","Sleeve"}[round%3]);
                    Hit(home,"language");
                    if (app.Preferences.English!=(round%2==0) || Lang.English!=app.Preferences.English)
                        throw new Exception("The selected language was lost");
                    Hit(home,"back");
                    Hit(app.Mini.Bar,"mini"+next); Wait(app);
                    break;
                case 2:
                    scenario="sleep";
                    app.Session.PowerChanged(true);
                    app.Poll();
                    if (app.Session.CanSelect || app.Session.CanCompare) throw new Exception("Retained state on suspend");
                    app.Session.PowerChanged(false); Wait(app);
                    if (app.Session.CanCompare) throw new Exception("Reused comparison on wake");
                    Hit(home,"eq"+next); Wait(app);
                    break;
                case 3:
                    scenario="reconnect";
                    bus.Online.Clear(); app.Poll(); Wait(app);
                    if (app.Session.CanSelect) throw new Exception("Disconnected slot still active");
                    bus.Plug(A,current);
                    app.Poll(); Wait(app);
                    if (app.Session.CanCompare) throw new Exception("Reused comparison on reconnect");
                    Hit(home,"eq"+next); Wait(app);
                    break;
                case 4:
                    scenario="timeout";
                    bus.LostReply=true;
                    Hit(home,"eq"+next); Wait(app);
                    bus.LostReply=false;
                    if (app.Session.CanCompare || app.Session.CanSelect) throw new Exception("Unconfirmed result trusted");
                    Hit(home,"retry"); Wait(app);
                    break;
                case 5:
                    scenario="card";
                    Hit(home,"tune");
                    var editor=app.Tuner.Workspace;
                    desk.Text=Asset.Text("Example."+new[]{"Vocal","Live","Warm"}[round%3]+".txt");
                    Hit(editor,"tune-paste"); Wait(app);
                    Find<TextBox>(editor,"tune-preamp").Text="-8.5";
                    Hit(editor,"tune-save");
                    Hit(editor,"tune-card");
                    Hit(app.Share.Sheet,"copy-card");
                    var decoded=PeqFile.Parse(ShareImage.Read(desk.Graphic));
                    if (decoded.ToText()!=System.Text.Encoding.ASCII.GetString(desk.SavedFile) || decoded.Preamp!=-8.5)
                        throw new Exception("Card and export differ");
                    Hit(app.Share.Sheet,"share-close");
                    Hit(editor,"tune-close");
                    desk.Graphic=null;
                    Hit(home,"eq"+next); Wait(app);
                    break;
                case 6:
                    scenario="audition";
                    desk.Text=Asset.Text("Example.Vocal.txt");
                    app.Actions.Paste(); Wait(app);
                    Hit(app.Share.Sheet,"edit-received");
                    var studio=app.Tuner.Workspace;
                    Find<TextBox>(studio,"tune-preamp").Text="-8.75";
                    Hit(studio,"tune-examples"); Wait(app);
                    Hit(studio,"compare-Warm");
                    Hit(studio,"tune-listen");
                    var bank=ListeningInputs(desk.Player);
                    desk.Player=null;
                    if (!app.Tuner.Unsaved || PeqFile.Parse(bank[0]).Preamp!=-8.75 ||
                        bank[1]!=PeqFile.Parse(desk.Text).ToText() ||
                        bank[2]!=PeqFile.Parse(Asset.Text("Example.Warm.txt")).ToText())
                        throw new Exception("Audition does not match current draft");
                    Hit(studio,"tune-undo");
                    if (app.Tuner.Unsaved) throw new Exception("Undo did not restore the original");
                    Hit(studio,"tune-close");
                    Hit(app.Share.Sheet,"share-close");
                    Hit(home,"eq"+next); Wait(app);
                    break;
                default:
                    scenario="layout";
                    bool small=round%3==0;
                    foreach(var page in app.Windows)
                    {
                        page.WidthLimit=small?324:round%3==1?574:960;
                        page.HeightLimit=small?364:840;
                    }
                    app.SystemChanged();
                    Hit(home,"edit"+next);
                    string alias=round%2==0 ? "Evening "+next : "夜曲 "+next;
                    Find<TextBox>(app.Dialogs.Dialog,"alias").Text=alias;
                    Hit(app.Dialogs.Dialog,"save");
                    if (app.Preferences.Name(A.Key,next)!=alias) throw new Exception("Alias did not survive redraw");
                    Hit(home,"eq"+next); Wait(app);
                    break;
            }
            if (desk.Opened!=null || app.Modal || app.Windows.Any(x=>x.View.IsVisible))
                throw new Exception("Unexpected external action or open window");
            if (app.Text.Mode!=next || app.Session.Status!=Connection.Ready || !bus.Writes.SequenceEqual(
                new[]{A.Key+":"+next,A.Key+":"+current,A.Key+":"+next}))
                throw new Exception("Unexpected command sequence on "+scenario);
            app.Hide();
            return scenario;
        }
    }
}

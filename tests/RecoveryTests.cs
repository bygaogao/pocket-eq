using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Windows.Controls;

namespace PocketEQ
{
    internal static partial class Tests
    {
        static void RecoveryTests()
        {
            var errors = new List<string>();
            foreach (Action test in new Action[] {
                StaleRecall, FailedReplacement, ReceiveReplacement, CodeBoundaries, HomeLinks,
                ScanAfterBusy, SkinRefresh, MissingQrLibrary
            })
            {
                try { test(); }
                catch (Exception e) { errors.Add(test.Method.Name + " - " + e.Message); }
            }
            if (errors.Count != 0) throw new Exception(string.Join(Environment.NewLine, errors));
        }

        static void StaleRecall()
        {
            string location = Path.Combine(temp, "member");
            string saved = Path.Combine(location, "preferences.v1");
            var bus = new TestDevices();
            bus.Plug(A,2);
            var app = Make(bus,null,new Prefs(location));
            app.Start(false,false); Wait(app);
            Assert(new Prefs(location).Recall(A.Key)==2, "fixture records EQ2 before a failed external save");
            // Hold the destination itself. A writer may choose a different
            // temporary name or skip creating a temporary file entirely.
            using (var locked = new FileStream(saved,FileMode.Open,FileAccess.Read,FileShare.None))
            {
                bus.Slots[A.Key]=4;
                app.Poll(); Wait(app);
                Hit(app.Main.Panel,"power");
                Hit(app.Dialogs.Dialog,"off-confirm"); Wait(app);
                Assert(app.Text.Mode==0 && Words(app.Main.Panel).Contains("未保存"),"external bypass with a failed preference save");
                app.Shutdown();
            }
            Assert(new Prefs(location).Recall(A.Key)==2 && !Directory.EnumerateFiles(location,"*.part").Any(),
                "the original stale preference is still on disk, with no partial replacement");
            var restart = Make(bus,null,new Prefs(location));
            restart.Start(false,false); Wait(restart);
            Hit(restart.Main.Panel,"enable"); Wait(restart);
            Assert(restart.Dialogs.Kind==DialogKind.Enable && bus.Writes.SequenceEqual(new[]{A.Key+":0"}),
                "cold bypass must ask instead of writing stale EQ2, actual writes = " + string.Join(", ",bus.Writes.Select(w=>w.Split(':')[1])));
            Hit(restart.Dialogs.Dialog,"cancel");
            restart.OpenMenu(); Wait(restart);
            Hit(restart.Tray.Menu,"tray-power"); Wait(restart);
            Assert(restart.Dialogs.Kind==DialogKind.Enable && bus.Writes.Count==1,"tray confirms unknown restore target");
            Hit(restart.Dialogs.Dialog,"cancel");
            restart.OpenMenu(); Wait(restart);
            if (!restart.BarOpen) Hit(restart.Tray.Menu,"tray-bar");
            Hit(restart.Mini.Bar,"mini-action"); Wait(restart);
            Assert(restart.Dialogs.Kind==DialogKind.Enable && bus.Writes.Count==1,"desktop bar confirms unknown restore target");
            Hit(restart.Dialogs.Dialog,"enable3"); Wait(restart);
            Assert(restart.Text.Mode==3 && bus.Writes.Count==2,"only the chosen slot is sent after restart");
            restart.Shutdown();
        }

        static void FailedReplacement()
        {
            var desktop = new VirtualDesktop { Text=Parameters };
            var app = Make(new TestDevices(),desktop);
            var share = app.Share;
            var view = share.Sheet;
            share.Show();
            Hit(view,"paste-file"); Wait(app);
            Hit(view,"choose-txt");
            Assert(Find<Button>(view,"save-png").IsEnabled,"cancelling file selection keeps the draft");
            desktop.DenyPaste=true;
            Hit(view,"paste-file"); Wait(app);
            Assert(!Exists(view,"save-png") && !Exists(view,"copy-card") && !Exists(view,"send-save-txt") &&
                !Exists(view,"send-copy-txt") && Words(view).Contains("剪贴板"),
                "clipboard error drops old image and TXT actions");
            desktop.DenyPaste=false;
            Hit(view,"paste-file"); Wait(app);
            Assert(Find<Button>(view,"copy-card").IsEnabled,"a fresh paste recovers the card");
            share.DropFiles(new[]{"one.txt","two.txt"});
            Assert(!Exists(view,"save-png") && !Exists(view,"send-save-txt") && Words(view).Contains("一个文件"),
                "multi-file drop retires an earlier draft");
            Hit(view,"paste-file");
            share.DropFiles(new[]{"one.txt","two.txt"});
            Assert(!share.Loading && !Exists(view,"save-png"),"multi-file drop cancels the previous pending read");
            app.Shutdown();
        }

        static void ReceiveReplacement()
        {
            var desktop = new VirtualDesktop { Text="bad code" };
            var app = Make(new TestDevices(),desktop);
            var share = app.Share;
            var view = share.Sheet;
            share.Show();
            Hit(view,"receive-tab");
            Find<TextBox>(view,"receive-input").Text="12345678";
            Hit(view,"paste"); Wait(app);
            Assert(Find<TextBox>(view,"receive-input").Text!="12345678" && !Exists(view,"copy-reference"),
                "failed paste cannot resubmit an earlier typed code");
            Find<TextBox>(view,"receive-input").Text="1234";
            Hit(view,"decode"); Wait(app);
            Assert(Find<TextBox>(view,"receive-input").Text=="1234","invalid manual input remains editable");
            share.FileInput("not-an-image.gif"); Wait(app);
            Assert(Find<TextBox>(view,"receive-input").Text=="" && !Exists(view,"save-txt"),
                "failed file replacement clears the previous input");
            app.Shutdown();
        }

        static void CodeBoundaries()
        {
            var ambiguous = new[] {
                "7K3M-9QXA-AAA1","分享码 7K3M-9QXA-AAA1","x-7K3M-9QXA",
                "分享码 1234-5678 另一个 demo-abcd","分享码 12345678 另一个 87654321 "+Product.Home,
                "分享码 12345678 "+LinkExample+"?code=87654321"
            };
            var accepted = ambiguous.Where(x=>OfficialShare.Parse(x).Valid).ToList();
            Assert(accepted.Count==0,"reject whole ambiguous references, accepted "+string.Join(" | ",accepted));
            Assert(OfficialShare.Parse("分享码 demo-8X27，DEMO8X27").Code==CodeExample,"duplicate code formats agree");
            Assert(OfficialShare.Parse("分享码 "+CodeExample+" "+Product.Home).Code==CodeExample,"pasted code with the official home page");
            Assert(OfficialShare.Parse("分享码："+CodeExample+" "+LinkExample+"?code="+CodeExample).Valid,"matching link and body code");
            Assert(OfficialShare.Parse(LinkExample+"/12345678?lang=zh").Link.Length!=0,"no accidental code from a URL path");
        }

        static void HomeLinks()
        {
            var message = "分享码 12345678 "+Product.Home+"?lang=zh";
            var data = new ShareData(new PresetSource("",message));
            Assert(!data.IsLink && data.Raw=="12345678","home page must not replace the share code in the QR, got "+data.Raw);
            foreach (string url in new[] { Product.Home+"?lang=zh",Product.Community+"?lang=zh",Product.Community+"/SHARES",Product.Community+"/Likes/" })
                Assert(!OfficialShare.Parse(url).Valid,"reject generic page "+url);
        }

        static void ScanAfterBusy()
        {
            var bus = new TestDevices { BusyOnScan=true };
            var app = Make(bus);
            app.Start(false,false); Wait(app);
            Assert(app.Session.Status==Connection.Busy && bus.Reads==0,"first enumeration reports a busy interface");
            bus.BusyOnScan=false;
            app.Poll(); Wait(app);
            Assert(app.Session.Status==Connection.Offline && !Exists(app.Main.Panel,"retry"),"unplug clears initial enumeration error");
            bus.Plug(A,3);
            app.Poll(); Wait(app);
            Assert(app.Text.Mode==3 && bus.Reads==1 && bus.Writes.Count==0,"reconnect after initial busy scans only reads once");
            app.Shutdown();
        }

        static void SkinRefresh()
        {
            var app = Make(new TestDevices());
            app.Start(false,false); Wait(app);
            var panel = app.Main.Panel;
            Hit(panel,"settings");
            Find<Expander>(panel,"extra-skins").IsExpanded=true;
            Hit(panel,"skin-refresh");
            Assert(Find<Expander>(panel,"extra-skins").IsExpanded,"refresh keeps the expanded skin list open");
            Find<Expander>(panel,"extra-skins").IsExpanded=false;
            Hit(panel,"motion");
            Assert(!Find<Expander>(panel,"extra-skins").IsExpanded,"other changes preserve a collapsed list");
            app.Shutdown();
        }

        static void MissingQrLibrary()
        {
            string dir = Path.Combine(temp,"no-qr");
            Directory.CreateDirectory(dir);
            string exe = Path.Combine(dir,"Check.exe");
            try
            {
                File.Copy(Path.Combine(Asset.Root,"Check.exe"),exe);
                File.Copy(Path.Combine(Asset.Root,"Check.exe.config"),exe+".config");
                var info = new ProcessStartInfo(exe,"--missing-qr") {
                    CreateNoWindow=true, UseShellExecute=false, WorkingDirectory=dir
                };
                using (var child = Process.Start(info))
                {
                    if (!child.WaitForExit(25000)) throw new TimeoutException("Missing QR library test timed out");
                    Assert(child.ExitCode==0,"standalone EXE still receives and saves TXT when QR library is absent");
                }
            }
            finally
            {
                File.Delete(exe+".config");
                File.Delete(exe);
                if (!Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);
            }
        }

        static int RunWithoutQr()
        {
            Assert(Theme.Sans.Source.StartsWith("Segoe UI",StringComparison.Ordinal),
                "the missing optional font folder falls back to a system font");
            var desktop = new VirtualDesktop { Text=Parameters };
            var app = Make(new TestDevices(),desktop);
            var share = app.Share;
            var sheet = share.Sheet;
            share.Show();
            Hit(sheet,"receive-tab");
            Hit(sheet,"paste"); Wait(app);
            Assert(Exists(sheet,"received-plot") && Words(sheet).Contains("4 段已启用") && Exists(sheet,"save-txt"),
                "the full parameter chart and table work without any QR dependency");
            Hit(sheet,"save-txt");
            Assert(desktop.SavedExtension=="txt" && desktop.SavedFile.Length>0,"TXT still saves");
            Hit(sheet,"send-tab");
            Hit(sheet,"paste-file"); Wait(app);
            Assert(!Find<Button>(sheet,"save-png").IsEnabled && Words(sheet).Contains("完整解压") && Exists(sheet,"send-save-txt"),
                "without QR support retain TXT actions and disable PNG actions");
            app.Shutdown();
            return 0;
        }
    }
}

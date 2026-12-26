using System;
using System.Linq;
using System.IO;
using System.Text;
using System.Windows.Controls;
using System.Windows.Automation;

namespace PocketEQ
{
    internal static partial class Tests
    {
        static void SavedFiles()
        {
            string root=Path.Combine(temp,"save-output");
            Directory.CreateDirectory(root);
            var prefs=new Prefs(root){Theme="Night"};
            string saved=Path.Combine(root,"preferences.v1");
            string neighbour=saved+".tmp";
            File.WriteAllText(neighbour,"Unrelated work");
            Assert(prefs.Save() && new Prefs(root).Theme=="Night","write a fresh preference file");
            Assert(File.Exists(neighbour) && File.ReadAllText(neighbour)=="Unrelated work",
                "an existing file next to the preferences is left alone");
            prefs.Theme="Sleeve";
            using(var locked=new FileStream(saved,FileMode.Open,FileAccess.Read,FileShare.None))
                Assert(!prefs.Save(),"report a blocked preference update");
            Assert(new Prefs(root).Theme=="Night","preserve the last readable settings on failure");
            Assert(prefs.Save() && new Prefs(root).Theme=="Sleeve","retry after the writer is released");
            Assert(!Directory.EnumerateFiles(root,"*.part").Any(),"no incomplete settings file remains");
            foreach (var suffix in new[]{"txt","png","html"})
            {
                string target=Path.Combine(root,"试听 100% [A] #2."+suffix);
                byte[] first=Encoding.UTF8.GetBytes("First revision");
                byte[] revised=Enumerable.Range(0,1025).Select(n=>(byte)(n%256)).ToArray();
                try
                {
                    LocalOutput.Write(target,first,replaceExisting:false);
                    Throws<IOException>(()=>LocalOutput.Write(target,revised,replaceExisting:false),
                        "saving a new item cannot overwrite an existing "+suffix);
                    using (var locked=new FileStream(target,FileMode.Open,FileAccess.Read,FileShare.None))
                        Throws<IOException>(()=>LocalOutput.Write(target,revised,replaceExisting:true),
                            "report a file that is still in use "+suffix);
                    Assert(File.ReadAllBytes(target).SequenceEqual(first),"a failed save preserves the full original "+suffix);
                    LocalOutput.Write(target,revised,replaceExisting:true);
                    Assert(File.ReadAllBytes(target).SequenceEqual(revised) &&
                        !Directory.EnumerateFiles(root,"*.part").Any(),"a successful retry leaves only a complete "+suffix);
                }
                finally { if (File.Exists(target)) File.Delete(target); }
            }
        }

        static void LibraryTests()
        {
            SavedFiles();
            string root=Path.Combine(temp,"library");
            var prefs=new Prefs(root) { Theme="Sleeve",ReducedMotion=true };
            string folder=Path.Combine(root,"Presets");
            var host=new VirtualDesktop { Text=Parameters };
            var bus=new TestDevices();
            bus.Plug(A,2);
            string first=Path.Combine(folder,"ToneDeck-松木.txt");
            string before=PeqFile.Parse(Parameters).ToText();
            string[] extra={"02","03","04","05","06","07","08","09","10","11","12","13"};
            try
            {
                var client=Make(bus,host,prefs);
                client.Start(false,false); Wait(client);
                Hit(client.Main.Panel,"tune");
                var w=client.Tuner.Workspace;
                Hit(w,"tune-paste"); Wait(client);
                Find<TextBox>(w,"tune-gain").Text="3.625";
                Hit(w,"tune-copy");
                string saved=host.Text;
                Hit(w,"tune-examples"); Wait(client);
                Assert(Exists(w,"library-add") && !Directory.Exists(folder) && Exists(w,"example-Vocal"),
                    "opening the library is read-only and the bundled examples remain available");
                Assert(!Exists(w,"library-search") && Exists(w,"shape-Warm") && Exists(w,"shape-Vocal") && Exists(w,"shape-Live"),
                    "empty library emphasizes actual example shapes instead of an empty search input");
                Capture(w,"80-Library-empty");
                var title=Find<TextBox>(w,"library-title");
                title.Text="..\\bad";
                Assert(!Find<Button>(w,"library-add").IsEnabled && !Directory.Exists(folder),
                    "invalid names cannot escape into an adjacent file");
                title.Text="松木";
                Hit(w,"library-add"); Wait(client);
                Assert(File.Exists(first) && File.ReadAllText(first)==saved && !client.Tuner.Unsaved &&
                    Directory.EnumerateFiles(folder).Count()==1,"bookmark is a complete local TXT and marks the revision saved");
                Assert(Words(w).Contains("松木") && Exists(w,"favorite-0"),"saved entry appears without reopening");
                Hit(w,"library-folder");
                Assert(host.Opened==folder,"only the explicit folder command opens the library location");
                host.Opened=null;
                Hit(w,"library-back");
                Hit(w,"tune-undo"); Hit(w,"tune-copy");
                Assert(host.Text==before && client.Tuner.Unsaved,"library save preserves the original undo history");
                Hit(w,"tune-examples"); Wait(client);
                Assert(Find<TextBox>(w,"library-title").Text=="松木 2","offer a fresh title for subsequent revisions");
                Find<TextBox>(w,"library-title").Text="松木";
                Hit(w,"library-add"); Wait(client);
                Assert(File.ReadAllText(first)==saved && client.Tuner.Unsaved && Words(w).Contains("同名"),
                    "a duplicate title cannot replace an existing TXT or clear pending changes");
                Hit(w,"favorite-compare-0"); Wait(client);
                Assert(Exists(w,"tune-reference-clear") && Words(w).Contains("松木") &&
                    client.Tuner.Unsaved && !client.Tuner.Confirming && !Exists(w,"library-title"),
                    "an arbitrary local preset can be compared with a dirty draft without replacing it");
                Capture(w,"81-Compare-favorite");
                Hit(w,"tune-copy");
                Assert(host.Text==before,"comparison leaves the exact working parameters alone");
                Hit(w,"tune-reference-clear");
                Assert(!Exists(w,"tune-reference-clear") && Exists(w,"tune-original"),"drop the external overlay independently");
                Hit(w,"tune-examples"); Wait(client); Hit(w,"compare-Warm");
                Capture(w,"82-Compare-example");
                Assert(Exists(w,"tune-reference-clear") && Words(w).Contains("暖厚"),"use an embedded reference in one click");
                Hit(w,"tune-examples"); Wait(client); Hit(w,"favorite-0"); Wait(client);
                Assert(client.Tuner.Confirming, "opening a favourite keeps the normal unsaved changes guard");
                Hit(w,"tune-keep"); Hit(w,"tune-copy");
                Assert(host.Text==before && Exists(w,"tune-reference-clear"), "cancel keeps draft and selected reference");
                Hit(w,"tune-examples"); Wait(client); Hit(w,"favorite-0"); Wait(client);
                Hit(w,"tune-discard"); Hit(w,"tune-copy");
                Assert(host.Text==saved && !Exists(w,"tune-reference-clear") && !client.Tuner.Unsaved,
                    "confirmed open reads the saved file as a clean document with no unrelated reference");
                Hit(w,"tune-close"); client.Shutdown();

                // Distinct timestamps avoid directory-write granularity changing
                // which five files appear on the first page.
                var baseline=new DateTime(2026,12,1,9,0,0,DateTimeKind.Local);
                File.SetLastWriteTime(first,baseline);
                for(int i=0;i<extra.Length;i++)
                {
                    var path=Path.Combine(folder,extra[i]+".txt");
                    File.WriteAllText(path,extra[i]=="05"?"bad":Parameters);
                    File.SetLastWriteTime(path,baseline.AddMinutes(i+1));
                }
                var again=Make(bus,host,new Prefs(root));
                again.Start(false,false); Wait(again);
                Hit(again.Main.Panel,"tune"); w=again.Tuner.Workspace;
                Hit(w,"tune-examples"); Wait(again);
                Assert(Exists(w,"library-next") && Exists(w,"favorite-0"),"a new instance recovers the library with bounded rows");
                Assert((string)Find<Button>(w,"favorite-0").ToolTip==Path.Combine(folder,"13.txt") &&
                    (string)Find<Button>(w,"favorite-4").ToolTip==Path.Combine(folder,"09.txt"),
                    "first page shows the five most recently changed presets");
                Capture(w,"83-Library-full");
                Hit(w,"library-next");
                Assert(Find<Button>(w,"library-prev").IsEnabled,"older bookmarks remain reachable");
                Find<TextBox>(w,"library-search").Text="松木";
                Assert(!Exists(w,"favorite-1") && Words(w).Contains("松木"),"filtering resets the page and finds the saved entry");
                again.SystemChanged();
                Assert(Find<TextBox>(w,"library-search").Text=="松木" && !Exists(w,"favorite-1"),
                    "library search survives a visual settings change");
                Hit(w,"favorite-0"); Wait(again); Hit(w,"tune-copy");
                Assert(host.Text==saved,"results are reopened from disk with no cached sample substitution");
                Hit(w,"tune-examples"); Wait(again);
                Find<TextBox>(w,"library-search").Text="05";
                Hit(w,"favorite-compare-0"); Wait(again);
                Assert(!Exists(w,"tune-reference-clear") && !again.Tuner.Unsaved,
                    "invalid TXT cannot change the current file or introduce a fake reference");
                if (Exists(w,"library-back")) Hit(w,"library-back");
                Hit(w,"tune-copy");
                Assert(host.Text==saved,"failed library read preserves the working file");
                host.ChosenFile=Path.Combine(folder,"02.txt");
                Hit(w,"tune-examples"); Wait(again); Hit(w,"library-compare-file"); Wait(again);
                Assert(Exists(w,"tune-reference-clear") && Words(w).Contains("02"),"compare another file through the native picker");
                Hit(w,"tune-examples"); Wait(again);
                w.WidthLimit=356; w.HeightLimit=390; again.SystemChanged();
                Capture(w,"84-Library-narrow");
                Hit(w,"library-back");
                Assert(host.Opened==null && bus.Writes.Count==0,"library and comparison changes are offline");
                again.Shutdown();
                string max=new string('调',24);
                Assert(Prefs.TextLength(PresetLibrary.NextName(max,new[]{max}))==24 &&
                    PresetLibrary.NextName("Live",new[]{"live","LiVe 2"})=="Live 3",
                    "version suffixes fit the title limit and are case insensitive");
                Assert(PresetLibrary.NextName("版本",new[]{"别的"})=="版本" &&
                    !PresetLibrary.CanName("空.") && !PresetLibrary.CanName("超"+max) &&
                    PresetLibrary.CanName("人声 / 现场")==false,
                    "preserve unique titles and reject ambiguous Windows names");
                string suggested=PresetLibrary.NextName("日落 / 车站?."+max,new string[0]);
                Assert(suggested.StartsWith("日落") && PresetLibrary.CanName(suggested) &&
                    PresetLibrary.CanName(PresetLibrary.NextName(" ... ",new string[0])),
                    "card titles suggest usable filenames even when the folder is empty");
                var pair=char.ConvertFromUtf32(0x1f3a7);
                var safe=FileName.Safe(new string('s',79)+pair+"mix");
                Assert(!char.IsHighSurrogate(safe.Last()),"filename truncation keeps surrogate pairs whole");
            }
            finally
            {
                foreach (string file in extra.Select(v=>Path.Combine(folder,v+".txt")).Concat(new[]{first}))
                    if (File.Exists(file)) File.Delete(file);
                if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any()) Directory.Delete(folder);
            }
        }
    }
}

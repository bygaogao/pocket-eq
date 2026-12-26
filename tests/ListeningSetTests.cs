using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Controls;

namespace PocketEQ
{
    internal static partial class Tests
    {
        static string[] PageLabels(byte[] page)
        {
            var text=Encoding.UTF8.GetString(page);
            var tags=Regex.Matches(text,"<meta name=\"tonedeck-labels\" content=\"([A-Za-z0-9+/=,]+)\">");
            Assert(tags.Count==1,"one explicit list of labels per custom player");
            return tags[0].Groups[1].Value.Split(',').Select(v=>Encoding.UTF8.GetString(Convert.FromBase64String(v))).ToArray();
        }

        static void ListeningSetTests()
        {
            var host=new VirtualDesktop { Text=Parameters };
            var bus=new TestDevices(); bus.Plug(A,1);
            var app=Make(bus,host);
            app.Start(false,false); Wait(app);
            Hit(app.Main.Panel,"tune");
            var w=app.Tuner.Workspace;
            Hit(w,"tune-paste"); Wait(app);
            Find<TextBox>(w,"tune-gain").Text="2.87345678";
            app.Tuner.UpdateCaption("Private draft name","A private note");
            Hit(w,"tune-copy");
            string draft=host.Text;
            Hit(w,"tune-examples"); Wait(app);
            Assert(Exists(w,"library-set"),"build a standalone player directly from the library");
            Hit(w,"library-set");
            Assert(Exists(w,"set-browse") && !Find<Button>(w,"set-save").IsEnabled &&
                !Find<Button>(w,"set-preview").IsEnabled && host.Player==null,"empty set requires an explicit first choice");
            Capture(w,"91-Set-empty");
            Hit(w,"set-browse");
            Assert(!Exists(w,"set-title-1"),"cancelling the file dialog leaves the set empty");
            Hit(w,"set-draft");
            Assert(Find<TextBox>(w,"set-title-1").Text=="预设 1","a private file name is never used as an export label");
            Hit(w,"set-preview");
            Assert(ListeningInputs(host.Player).SequenceEqual(new[]{draft}) &&
                PageLabels(host.Player).SequenceEqual(new[]{"预设 1"}),"a one-slot player preserves the current precision");
            File.WriteAllBytes(Path.Combine(Asset.Root,"listen-set-one.html"),host.Player);
            Find<TextBox>(w,"set-title-1").Text="晨光";
            string folder=Path.Combine(temp,"Personal example");
            Directory.CreateDirectory(folder);
            string one=Path.Combine(folder,"Private filename.txt"), two=Path.Combine(folder,"Private QR.png");
            string bad=Path.Combine(folder,"broken.txt");
            var warm=PeqFile.Parse(Asset.Text("Example.Warm.txt"));
            var live=PeqFile.Parse(Asset.Text("Example.Live.txt"));
            File.WriteAllText(one,warm.ToText());
            File.WriteAllText(bad,"not a preset");
            File.WriteAllBytes(two,Poster.Encode(ShareImage.Code(live.ToText(true),640)));
            host.ChosenFiles=new[]{one,bad};
            Hit(w,"set-browse"); Wait(app);
            Assert(!Exists(w,"set-title-2") && Find<TextBox>(w,"set-title-1").Text=="晨光" &&
                Words(w).Contains("未添加"),"a damaged batch leaves every previous slot and label intact");
            host.ChosenFiles=new[]{one,two,bad};
            Hit(w,"set-browse"); Wait(app);
            Assert(Words(w).Contains("3") && !Exists(w,"set-title-2"),"a batch never overflows the three slots");
            app.Tuner.DropFiles(new[]{one,two}); Wait(app);
            Assert(Exists(w,"set-title-3") && !Find<Button>(w,"set-browse").IsEnabled &&
                !Find<Button>(w,"set-draft").IsEnabled,"a TXT and QR card can be added together");
            var field=Find<TextBox>(w,"set-title-2");
            field.Text="  晨光  ";
            Assert(!Find<Button>(w,"set-save").IsEnabled && !Find<Button>(w,"set-preview").IsEnabled,
                "ambiguous labels are blocked before preview or export");
            field.Text="   ";
            Assert(!Find<Button>(w,"set-save").IsEnabled,"blank public label rejected");
            field.Text=new string('A',13);
            Assert(!Find<Button>(w,"set-save").IsEnabled,"check the length of pasted labels");
            field.Text="暖听";
            Find<TextBox>(w,"set-title-3").Text="现场";
            Hit(w,"set-up-3");
            Assert(Find<TextBox>(w,"set-title-2").Text=="现场" && Find<TextBox>(w,"set-title-3").Text=="暖听",
                "the names move with their presets");
            Hit(w,"set-down-1");
            Assert(Find<TextBox>(w,"set-title-1").Text=="现场","move in both directions");
            Hit(w,"set-up-2");
            app.Tuner.Draw(true);
            Assert(Find<TextBox>(w,"set-title-1").Text=="晨光","redraw preserves unpublished text");
            Hit(w,"set-preview");
            var labels=new[]{"晨光","现场","暖听"};
            var sources=new[]{draft,live.ToText(),warm.ToText()};
            Assert(PageLabels(host.Player).SequenceEqual(labels) && ListeningInputs(host.Player).SequenceEqual(sources),
                "reordered labels match the exact normalized files");
            Capture(w,"92-Set-full");
            host.CancelSave=true;
            Hit(w,"set-save");
            Assert(host.SavedFile==null && Find<TextBox>(w,"set-title-1").Text=="晨光","cancelling HTML export preserves the set");
            host.CancelSave=false;
            host.DenySave=true;
            Hit(w,"set-save");
            Assert(host.SavedFile==null && Words(w).Contains("保存失败"),"HTML export failure can be retried");
            host.DenySave=false;
            Hit(w,"set-save");
            Assert(host.SavedExtension=="html" && host.SavedFile.SequenceEqual(host.Player),
                "a saved player is byte-identical to its preview");
            var html=Encoding.UTF8.GetString(host.SavedFile);
            Assert(!html.Contains("Private") && !html.Contains("A private note") && !html.Contains(temp) &&
                !html.Contains(A.Key) && !html.Contains("autoplay") && html.Contains("connect-src 'none'") &&
                !Regex.IsMatch(html,"(?:href|src)=\"https?://"),"no source filenames, device details, notes or web dependencies");
            File.WriteAllBytes(Path.Combine(Asset.Root,"listen-set.html"),host.SavedFile);
            Hit(w,"set-back");
            Assert(Exists(w,"library-title"),"a set returns to the library");
            Hit(w,"library-set");
            Assert(Find<TextBox>(w,"set-title-3").Text=="暖听","reopening retains the current set during this session");
            Hit(w,"set-remove-2");
            Assert(Find<TextBox>(w,"set-title-2").Text=="暖听" && !Exists(w,"set-title-3") &&
                Find<Button>(w,"set-browse").IsEnabled,"remove one preset without leaving a gap");
            Find<TextBox>(w,"set-title-1").Text="A & B";
            Find<TextBox>(w,"set-title-2").Text="<暖> 🎧";
            Lang.English=true;
            app.Tuner.Draw(true);
            Hit(w,"set-save");
            html=Encoding.UTF8.GetString(host.SavedFile);
            Assert(html.Contains("lang=\"en\"") && !html.Contains("<暖>") && PageLabels(host.SavedFile)
                .SequenceEqual(new[]{"A & B","<暖> 🎧"}),"non-ASCII labels are inert and independent of UI language");
            File.WriteAllBytes(Path.Combine(Asset.Root,"listen-set-en.html"),host.SavedFile);
            Capture(w,"93-Set-en");
            Lang.English=false;
            app.Tuner.Draw(true);
            Hit(w,"set-remove-1"); Hit(w,"set-remove-1");
            Assert(!Find<Button>(w,"set-save").IsEnabled && !Exists(w,"set-title-1"),"all tracks can be removed");
            host.ChosenFiles=new[]{two,one};
            Hit(w,"set-browse"); Wait(app);
            Hit(w,"set-preview");
            Assert(ListeningInputs(host.Player).SequenceEqual(new[]{live.ToText(),warm.ToText()}),
                "file chooser order matches drag-and-drop order");
            Hit(w,"set-back"); Hit(w,"library-back"); Hit(w,"tune-copy");
            Assert(app.Tuner.Unsaved && host.Text==draft && host.Opened==null && bus.Writes.Count==0,
                "a player export never replaces or saves the original draft or writes to the DAC");
            Hit(w,"tune-undo");
            Assert(!app.Tuner.Unsaved,"editor undo is independent of the player");
            app.Shutdown();
        }
    }
}

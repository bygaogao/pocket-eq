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
        // Accept the actual TXT downloaded in the browser tests. The C# parser
        // and QR codec independently check all ten lines, including OFF bands.
        static int CheckPlayerExport(string path)
        {
            if (!string.Equals(Path.GetExtension(path),".txt",StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Expected a TXT download");
            var source=PresetSource.Load(path);
            var data=new ShareData(source);
            Assert(data.IsPreset && data.Peq.Filters.Count==10,"ten browser export slots");
            Assert(source.Text==data.Peq.ToText(),"canonical file in native editor");
            var draft=new TuningDraft(data.Peq);
            Assert(!draft.Dirty && draft.Export().ToText()==source.Text,"editor round trip");
            var card=ShareImage.Code(data.Peq.ToText(true),640);
            Assert(PeqFile.Parse(ShareImage.Read(card)).ToText()==source.Text,"QR round trip");
            Console.WriteLine("PASS "+passed+" browser to native TXT checks");
            return 0;
        }

        static string[] ListeningInputs(byte[] bytes)
        {
            var markup=Encoding.UTF8.GetString(bytes);
            var match=Regex.Match(markup,"<meta name=\"tonedeck-presets\" content=\"([A-Za-z0-9+/=,]+)\">");
            Assert(match.Success,"audition contains a numeric-only preset bank");
            return match.Groups[1].Value.Split(',').Select(v=>string.IsNullOrEmpty(v)?null:
                PeqFile.Parse(Encoding.ASCII.GetString(Convert.FromBase64String(v))).ToText()).ToArray();
        }

        static void ListeningTests()
        {
            ListeningSetTests();
            var host=new VirtualDesktop { Text=Parameters };
            var bus=new TestDevices(); bus.Plug(A,1);
            var client=Make(bus,host);
            client.Start(false,false); Wait(client);
            Hit(client.Main.Panel,"tune");
            var ui=client.Tuner.Workspace;
            Assert(Exists(ui,"tune-listen") && host.Player==null,"audition requires an explicit command in the editor");
            Hit(ui,"tune-listen");
            var clean=ListeningInputs(host.Player);
            Assert(PeqFile.Parse(clean[0]).Preamp==0 && PeqFile.Parse(clean[0]).Filters.All(f=>!f.On || f.Gain==0),
                "an untouched editor starts with a neutral response");
            File.WriteAllBytes(Path.Combine(Asset.Root,"listen-zero.html"),host.Player);
            Hit(ui,"tune-paste"); Wait(client);
            client.Tuner.UpdateCaption("Private File Name","A private user note");
            Hit(ui,"tune-listen");
            var first=ListeningInputs(host.Player);
            var original=PeqFile.Parse(Parameters).ToText();
            Assert(first.Length==3 && first[0]==original && first[1]==null && first[2]==null,
                "unmodified files have one active audition plus the neutral reference");
            File.WriteAllBytes(Path.Combine(Asset.Root,"listen-one.html"),host.Player);
            Find<TextBox>(ui,"tune-hz").Text="-";
            Assert(!Find<Button>(ui,"tune-listen").IsEnabled,"never preview stale parameters behind a bad number");
            Hit(ui,"tune-undo");
            Find<TextBox>(ui,"tune-gain").Text="4.2625";
            Hit(ui,"tune-examples"); Wait(client); Hit(ui,"compare-Warm");
            Hit(ui,"tune-listen");
            var pages=ListeningInputs(host.Player);
            Assert(pages[0].Contains("Gain 4.2625 dB") && pages[1]==original &&
                pages[2]==PeqFile.Parse(Asset.Text("Example.Warm.txt")).ToText(),
                "preview separates current file, original and chosen reference");
            string html=Encoding.UTF8.GetString(host.Player);
            Assert(!html.Contains("Private File Name") && !html.Contains("A private user note") &&
                !html.Contains(temp) && !html.Contains(A.Key) && !Regex.IsMatch(html,"(?:href|src)=\"https?://") &&
                !html.Contains("autoplay") && html.Contains("connect-src 'none'"),"local preview receives parameters only and never autoplays");
            Assert(html.Contains("data:audio/mpeg;base64,") && html.Contains("data:image/svg+xml;base64,") &&
                !html.Contains("<script src=") && !html.Contains("<script defer src=") && html.Contains("data:font/woff2;base64,"),
                "all preview dependencies are local");
            Assert(html.Contains("MIT License") && html.Contains("SIL Open Font License"),
                "the standalone file keeps both notices with the bundled media and font");
            File.WriteAllBytes(Path.Combine(Asset.Root,"listen-three.html"),host.Player);
            Capture(ui,"89-Listen");
            Assert(client.Tuner.Unsaved && bus.Writes.Count==0 && host.Opened==null && host.Text==Parameters,
                "listening never counts as saving, writes a device, visits the web or replaces the clipboard");
            host.DenyPlayer=true;
            Hit(ui,"tune-listen");
            Assert(Words(ui).Contains("无法打开试听页") && client.Tuner.Unsaved,"a browser launch failure is recoverable");
            Hit(ui,"tune-copy");
            Assert(host.Text==pages[0],"failure preserves the supplied draft");
            Hit(ui,"tune-examples"); Wait(client);
            Assert(Exists(ui,"library-listen"),"the built-in presets can be auditioned as a set");
            Hit(ui,"library-listen");
            Assert(Words(ui).Contains("无法打开试听页"),"a sample audition can also be retried");
            host.DenyPlayer=false;
            Hit(ui,"library-listen");
            var samples=Encoding.UTF8.GetString(host.Player);
            Assert(!samples.Contains("<meta name=\"tonedeck-presets\"") && !samples.Contains("Private File Name") &&
                samples.Contains("const tunings = [") && samples.Contains("connect-src 'none'"),
                "the examples player contains only public samples and inline resources");
            File.WriteAllBytes(Path.Combine(Asset.Root,"listen-samples.html"),host.Player);
            var englishSamples=new ListeningPage(true).Render();
            var englishDocument=Encoding.UTF8.GetString(englishSamples);
            Assert(englishDocument.Contains("lang=\"en\"") && englishDocument.Contains("Offline player") &&
                !englishDocument.Contains("<meta name=\"tonedeck-presets\"") &&
                !Regex.IsMatch(englishDocument,"(?:href|src)=\"https?://"),"offline English trio has no document handoff");
            File.WriteAllBytes(Path.Combine(Asset.Root,"listen-samples-en.html"),englishSamples);
            Hit(ui,"library-back");
            Hit(ui,"tune-listen");
            Assert(client.Tuner.Unsaved && ListeningInputs(host.Player).SequenceEqual(pages) && bus.Writes.Count==0,
                "auditioning the example trio never replaces the draft or changes its comparisons");
            client.Shutdown();
            var model=PeqFile.Parse(Parameters);
            var english=new ListeningPage(model,model,PeqFile.Parse(Asset.Text("Example.Live.txt")),true);
            var payload=english.Render();
            File.WriteAllBytes(Path.Combine(Asset.Root,"listen-english.html"),payload);
            Assert(Encoding.UTF8.GetString(payload).Contains("lang=\"en\"") && ListeningInputs(payload)[1]==null,
                "British or US browser locale does not override explicit English");
            var root=Path.Combine(temp,"preview-only");
            Directory.CreateDirectory(root);
            string path=null, prior=null;
            try
            {
                using(var files=new PreviewFiles(root))
                {
                    files.Show(english,p=>path=p);
                    Assert(Path.GetDirectoryName(path)==root && File.ReadAllBytes(path).SequenceEqual(payload),
                        "write exactly the generated page before requesting its associated app");
                    prior=path;
                    files.Show(english,p=>path=p);
                    Assert(path!=prior && !File.Exists(prior) && File.Exists(path),
                        "a new audition replaces only this process's previous temporary file");
                    Throws<IOException>(()=>files.Show(english,p=>{throw new IOException();}),"report failed open");
                    Assert(Directory.GetFiles(root).Length==1 && File.Exists(path),"failed open leaves no extra preview files");
                }
                Assert(!Directory.EnumerateFileSystemEntries(root).Any(),"normal shutdown clears temporary player");
                using(var files=new PreviewFiles(root))
                {
                    files.Show(english,p=>path=p);
                    File.AppendAllText(path,"changed");
                }
                Assert(File.Exists(path),"externally altered file is never removed");
            }
            finally
            {
                if (path!=null && File.Exists(path)) File.Delete(path);
                if (!Directory.EnumerateFileSystemEntries(root).Any()) Directory.Delete(root);
            }
        }
    }
}

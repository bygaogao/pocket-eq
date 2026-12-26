using System;
using System.IO;
using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PocketEQ
{
    internal static partial class Tests
    {
        static void PasteTests()
        {
            var qr=ShareImage.Code(Parameters,480);
            string canonical=PeqFile.Parse(Parameters).ToText();
            var pixels=new byte[480*480];
            qr.CopyPixels(pixels,480,0);
            var alpha=new byte[4*pixels.Length];
            for (int i=0;i<pixels.Length;i++) alpha[i*4+3]=pixels[i]<128?(byte)255:(byte)0;
            var clear=BitmapSource.Create(480,480,96,96,PixelFormats.Bgra32,null,alpha,480*4);
            Assert(PeqFile.Parse(ShareImage.Read(clear)).ToText()==canonical,
                "black QR modules on transparent pixels read as on paper");
            var stream=new MemoryStream(Poster.Encode(clear));
            stream.Position=stream.Length;
            var png=new DataObject();
            png.SetData("PNG",stream);
            png.SetText("file from chat");
            var pending=PasteSource.Capture(png);
            stream.Dispose();
            Assert(new ShareData(pending()).Raw==canonical,
                "capture PNG-only content before the clipboard owner closes its stream");
            var bitmap=new DataObject();
            bitmap.SetImage(qr);
            Assert(new ShareData(PasteSource.Capture(bitmap)()).Raw==canonical,"in-memory WPF bitmap");
            var txt=new DataObject();
            txt.SetText(Parameters);
            var read=PasteSource.Capture(txt);
            txt.SetText(CodeExample);
            Assert(new ShareData(read()).Raw==canonical,"text snapshot can’t be replaced after the gesture");
            Assert(new ShareData(PasteSource.Capture(txt)()).Raw==CodeExample,"direct reference paste");
            txt.SetText(Parameters+new string(' ',32769));
            Throws<FormatException>(()=>PasteSource.Capture(txt)(),"clip oversized text before parsing or sharing");
            txt.SetImage(qr);
            Assert(new ShareData(PasteSource.Capture(txt)()).Raw==canonical,"oversized companion text does not hide a card image");
            string file=Path.Combine(temp,"clipboard.txt");
            string picture=Path.Combine(temp,"clipboard.png");
            try
            {
                File.WriteAllText(file,Parameters);
                File.WriteAllBytes(picture,Poster.Encode(qr));
                var explorer=new DataObject();
                explorer.SetFileDropList(new StringCollection{file});
                var source=PasteSource.Capture(explorer)();
                Assert(new ShareData(source).Name=="clipboard" && source.Text==Parameters,"Explorer TXT paste");
                File.WriteAllText(file,CodeExample);
                Throws<FormatException>(()=>new ShareData(PasteSource.Capture(explorer)()),
                    "Explorer TXT cannot be mistaken for a public share code");
                var image=new DataObject();
                image.SetFileDropList(new StringCollection{picture});
                Assert(new ShareData(PasteSource.Capture(image)()).Raw==canonical,"Explorer PNG paste");
                var many=new DataObject();
                many.SetFileDropList(new StringCollection{file,picture});
                Throws<FormatException>(()=>PasteSource.Capture(many)(),"no implicit first file in a multiple selection");
                var pathText=new DataObject();
                pathText.SetText(picture);
                Assert(PasteSource.Capture(pathText)().Text==picture,"plain path text is never followed as a file");
            }
            finally { File.Delete(file); File.Delete(picture); }

            var bus=new TestDevices();
            var desktop=new VirtualDesktop { Text=Parameters };
            var app=Make(bus,desktop);
            app.Start(false,false); Wait(app);
            Assert(!app.Main.PasteKey(Key.V,ModifierKeys.None,false) &&
                !app.Main.PasteKey(Key.V,ModifierKeys.Control,true) && !app.Share.Open,
                "a plain V or a repeated key never opens paste");
            Assert(app.Main.PasteKey(Key.V,ModifierKeys.Control,false),"main panel accepts Ctrl+V without a device");
            Wait(app);
            Assert(app.Share.Open && app.Share.Page==SharePage.Receive && Exists(app.Share.Sheet,"save-txt") &&
                desktop.Opened==null && bus.Writes.Count==0,"paste opens a read-only preview without USB or browser traffic");
            Hit(app.Share.Sheet,"share-close");
            Hit(app.Main.Panel,"settings");
            Assert(!app.Main.PasteKey(Key.V,ModifierKeys.Control,false) && !app.Share.Open,
                "the panel shortcut leaves settings alone");
            app.Shutdown();
        }
    }
}

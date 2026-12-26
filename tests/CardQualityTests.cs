using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Windows.Media.Imaging;
using System.Windows.Media;

namespace PocketEQ
{
    internal static partial class Tests
    {
        static void DenseCards()
        {
            var style=new Theme(new Prefs(temp));
            var poster=new Poster(style.Common);
            var issues=new List<string>();
            foreach(string legacy in new[] { "Pocket-Vocal","Pocket-Live","Pocket-Warm","ToneDeck-beta2" })
            {
                // Original cards keep their original TXT even when the public tunings change.
                string raw=legacy.StartsWith("Pocket-") ? Asset.Text("Fixture."+legacy+".txt") : Parameters;
                using(var file=Asset.Get("Fixture."+legacy+".png"))
                {
                    var card=BitmapFrame.Create(file,BitmapCreateOptions.IgnoreImageCache,BitmapCacheOption.OnLoad);
                    Assert(PeqFile.Parse(ShareImage.Read(card)).ToText()==PeqFile.Parse(raw).ToText(),
                        "read original "+legacy+" card unchanged");
                }
            }
            foreach(string kind in new[] { "Vocal","Live","Warm","Ten","Precision" })
            {
                string data;
                if (kind=="Ten" || kind=="Precision")
                {
                    bool precise=kind=="Precision";
                    var hz=new[]{30,60,125,250,500,1000,2000,4000,8000,16000};
                    var lines=hz.Select((f,i)=>"Filter "+(i+1)+": ON "+(i==0?"LSC":i==9?"HSC":"PK")+" Fc "+
                        f+(precise?".34567891":"")+" Hz Gain "+(i%2==0?"-":"")+ (precise?"1.43183637":"1.5")+
                        " dB Q "+(precise?"2.71738148":"0.85"));
                    data="Preamp: -5.0 dB\n"+string.Join("\n",lines);
                }
                else data=Asset.Text("Example."+kind+".txt");
                var peq=PeqFile.Parse(data);
                var image=poster.Render(kind=="Precision"?"低频与人声的平衡测试低频与人声的平衡测试人声现场":kind,
                    kind=="Precision"?string.Concat(Enumerable.Repeat("把每一处细节都保留下来",5)):"",null,peq);
                var path=Path.Combine(Asset.Root,"Quality-"+kind+".png");
                File.WriteAllBytes(path,Poster.Encode(image));
                Assert(PeqFile.Parse(ShareImage.ReadFile(path)).ToText()==peq.ToText(),
                    "native QR reproduces all fields "+kind);
                try
                {
                    var chat=ShareImage.ChatCopy(image);
                    Assert(chat.PixelWidth==720 && PeqFile.Parse(ShareImage.Read(chat)).ToText()==peq.ToText(),
                        "compressed chat preview restores "+kind);
                }
                catch (FormatException) { issues.Add(kind+" chat copy"); }
                foreach(int size in new[]{960,720,600})
                {
                    string label=kind+"-"+size;
                    var jpeg=new JpegBitmapEncoder { QualityLevel=75 };
                    double scale=size/1200.0;
                    jpeg.Frames.Add(BitmapFrame.Create(new TransformedBitmap(image,new ScaleTransform(scale,scale))));
                    string file=Path.Combine(Asset.Root,"Quality-"+label+".jpg");
                    using (var stream=File.Create(file)) jpeg.Save(stream);
                    try
                    {
                        string raw=ShareImage.ReadFile(file);
                        if (PeqFile.Parse(raw).ToText()!=peq.ToText()) issues.Add(label+" data changed");
                        else Assert(true,"all filter data in JPEG 75 "+label);
                    }
                    catch(FormatException e) { issues.Add(label+" "+e.Message); }
                }
            }
            Assert(issues.Count==0,"dense card round trip: "+string.Join(", ",issues));
        }
    }
}

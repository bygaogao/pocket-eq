using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PocketEQ
{
    // A card contains only the fields shown in its preview. Never include paths or device IDs.
    internal sealed class Poster
    {
        static readonly Brush Ink = Ui.Solid("#171411"), Paper = Ui.Solid("#FAF4E8"), Secondary = Ui.Solid("#6E6355"),
            Panel = Ui.Solid("#EFE6D6"), Accent = Ui.Solid("#FF5A36"), Red = Ui.Solid("#D9431F"),
            Muted = Ui.Solid("#C9BEAA"), Rule = Ui.Solid("#29171411");
        static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("zh-CN");
        readonly ResourceDictionary assets;
        DrawingContext dc;

        internal Poster(ResourceDictionary common) { assets = common; }

        static FormattedText Label(string raw, double size, Brush brush, bool bold, bool mono = false)
        {
            var face = new Typeface(mono ? Theme.Mono : Theme.Sans,FontStyles.Normal,bold ? FontWeights.Bold : FontWeights.Medium,FontStretches.Normal);
            return new FormattedText(raw ?? "",Culture,FlowDirection.LeftToRight,face,size,brush,1);
        }

        void Text(string raw, double x, double centerY, double size, Brush brush, bool bold = false,
                  double width = 0, double align = 0, bool mono = false)
        {
            var label = Label(raw,size,brush,bold,mono);
            if (width > 0)
            {
                label.Trimming = TextTrimming.CharacterEllipsis;
                label.MaxTextWidth = width;
                label.MaxLineCount = 1;
            }
            dc.DrawText(label,new Point(x-label.Width*align,centerY-label.Height*.5));
        }

        void Header(bool official)
        {
            dc.DrawRectangle(Paper,null,new Rect(0,0,1200,760));
            dc.DrawRectangle(new LinearGradientBrush(Color.FromArgb(90,255,255,255),Colors.Transparent,new Point(0,0),new Point(.48,.32)),null,new Rect(0,0,1200,760));
            dc.PushTransform(new MatrixTransform(.72,0,0,.72,47,37));
            dc.DrawGeometry(Ink,null,(Geometry)assets["Geometry.MarkUpper"]);
            dc.DrawGeometry(Accent,null,(Geometry)assets["Geometry.MarkLower"]);
            dc.Pop();
            Text(Product.ShortName,105,51,23,Ink,true);
            Text(Product.Brand,105,77,14,Red,true);
            string format = official ? "TOPPING Home" : "PEQ  /  TXT";
            dc.DrawEllipse(Red,null,new Point(1125-Label(format,18,Ink,true).Width,63),6,6);
            Text(format,1144,63,18,Ink,true,0,1);
            dc.DrawLine(new Pen(Rule,2),new Point(56,102),new Point(1144,102));
            dc.DrawRectangle(Ink,null,new Rect(0,684,1200,76));
        }

        static FormattedText Fit(string value,int largest,int smallest,double height,Brush color,bool bold)
        {
            FormattedText display = null;
            for (int size=largest; size>=smallest; size--)
            {
                display = Label(value,size,color,bold);
                display.MaxTextWidth = 610;
                display.LineHeight = size*(bold ? 1.1 : 1.32);
                display.Trimming = TextTrimming.None;
                if (display.Height <= height && display.Height <= display.LineHeight*2.01) break;
            }
            display.MaxLineCount = 2;
            display.Trimming = TextTrimming.CharacterEllipsis;
            return display;
        }

        void Title(string title,string note)
        {
            var memo = string.IsNullOrWhiteSpace(note) ? null : Fit(note.Trim(),25,16,68,Secondary,false);
            var display = Fit(title,126,36,memo==null ? 252 : 202,Ink,true);
            var height = display.Height + (memo==null ? 0 : memo.Height+26);
            double y = 284-height*.5;
            dc.PushClip(new RectangleGeometry(new Rect(45,114,633,336)));
            dc.DrawText(display,new Point(53,y));
            if (memo != null) dc.DrawText(memo,new Point(56,y+display.Height+26));
            dc.Pop();
        }

        internal static string Signed(double n)
        {
            return n.ToString("+0.0#######;-0.0#######;0.0",CultureInfo.InvariantCulture);
        }

        void Plot(PeqFile data)
        {
            dc.DrawRoundedRectangle(Panel,new Pen(Ink,2),new Rect(56,464,610,204),18,18);
            Text(Lang.T("响应曲线"),78,488,17,Ink,true);
            Text(Lang.T("·  48 kHz 模拟响应  ·  ")+data.Count+Lang.T(" 段启用"),156,488,15,Secondary);
            Text(Lang.T("前级 ")+Signed(data.Preamp)+" dB",644,488,17,Ink,true,224,1);
            var response = new PeqResponse(data);
            var values = response.Trace(1025);
            double range = Math.Max(3,Math.Ceiling(Math.Max(Math.Abs(response.Trough),Math.Abs(response.Peak))/3)*3);
            const double x0=112, x1=636, width=x1-x0;
            Func<double,double> xFor = hz => x0+width*Math.Log10(hz/20)/3;
            Func<double,double> yFor = db => 571 - 61 * db / range;
            foreach (int f in new[]{20,100,1000,10000,20000})
            {
                double x = xFor(f);
                if (f != 20 && f != 20000) dc.DrawLine(new Pen(Rule,1),new Point(x,510),new Point(x,632));
                Text(f<1000 ? f.ToString() : (f/1000)+"k",x,649,13,Secondary,true,0,.5,true);
            }
            for (int i=-2; i<=2; i++)
            {
                double v = i * range / 2, y = yFor(v);
                dc.DrawLine(new Pen(i==0 ? Ui.Solid("#70171411") : Rule,i==0 ? 1.6 : 1),new Point(x0,y),new Point(x1,y));
                if (i%2==0) Text(v.ToString("+0;-0;0",CultureInfo.InvariantCulture),x0-10,y,13,Secondary,true,0,1,true);
            }
            var stroke = new StreamGeometry();
            var fill = new StreamGeometry();
            using (var outline=stroke.Open())
            using (var area=fill.Open())
            {
                area.BeginFigure(new Point(x0,632),true,true);
                for (int i=0; i<values.Length; i++)
                {
                    var pt = new Point(xFor(values[i].Hz),yFor(values[i].Db));
                    if (i==0) outline.BeginFigure(pt,false,false); else outline.LineTo(pt,true,true);
                    area.LineTo(pt,true,true);
                }
                area.LineTo(new Point(x1,632),true,false);
            }
            dc.DrawGeometry(Ui.Solid("#1CD9431F"),null,fill);
            dc.DrawGeometry(null,new Pen(Red,5.5) { LineJoin=PenLineJoin.Round,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round },stroke);
            foreach (var filter in data.Filters.Where(x=>x.On))
            {
                double x = xFor(filter.Hz);
                dc.DrawEllipse(Panel,new Pen(Ink,2),new Point(x,yFor(response.At(filter.Hz))),4,4);
            }
        }

        void CodePanel(OfficialShare share,bool link)
        {
            dc.DrawRoundedRectangle(Ink,null,new Rect(56,464,610,204),18,18);
            if (link)
            {
                string url = share.Link.Substring("https://".Length);
                double size = 34;
                while (size > 21 && Label(url,size,Paper,true).Width > 556) size--;
                if (Label(url,size,Paper,true).Width <= 556)
                    Text(url,361,572,size,Paper,true,560,.5);
                else
                {
                    int slash = url.IndexOf('/');
                    Text(url.Substring(0,slash),361,549,30,Paper,true,560,.5);
                    string path = url.Substring(slash);
                    while (path.Length>12 && Label(path,21,Paper,true).Width>556)
                    {
                        string prefix = path.Substring(0,Math.Min(path.Length-10,26));
                        path = prefix+"…"+path.Substring(prefix.Length+2);
                    }
                    Text(path,361,586,21,Muted,true,560,.5);
                }
            }
            else
                Text(share.DisplayCode,361,569,84,Paper,true,560,.5,true);
        }

        void QrPanel(string payload,bool official,bool link)
        {
            dc.DrawRoundedRectangle(Brushes.White,new Pen(Ink,2),new Rect(696,124,448,544),20,20);
            var qr = ShareImage.Code(payload,CardGeometry.QrSize);
            dc.DrawImage(qr,new Rect(CardGeometry.QrX,CardGeometry.QrY,CardGeometry.QrSize,CardGeometry.QrSize));
            Text(!official ? Lang.T("扫码获取 TXT") : link ? Lang.T("扫码打开链接") : Lang.T("扫码获取分享码"),920,578,24,Ink,true,408,.5);
            Text(!official ? Lang.T("音色盘  →  接收卡片") : link ? Lang.T("TOPPING Home  →  查看预设") : Lang.T("TOPPING Home  →  分享码导入"),920,623,18,Secondary,true,408,.5);
            Text(Product.Author+"  ·  @"+Product.User,56,722,17,Paper,true);
            Text("github.com/"+Product.User+"/pocket-eq",1144,722,17,Muted,false,0,1,true);
        }

        internal BitmapSource Render(string title,string note,OfficialShare entry,PeqFile preset)
        {
            bool official = entry != null && entry.Valid;
            if (!official && preset == null) throw new InvalidOperationException(Lang.T("请选择一份调音配置。"));
            bool link = official && entry.Link.Length > 0;
            string data = link ? entry.Link : official ? entry.Code : preset.ToText(true);
            var visual = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.NearestNeighbor);
            using (dc = visual.RenderOpen())
            {
                Header(official);
                if (official)
                {
                    Title(link ? Lang.T("官方分享链接") : Lang.T("官方分享码"),"");
                    CodePanel(entry,link);
                }
                else
                {
                    Title(string.IsNullOrWhiteSpace(title) ? Lang.T("未命名预设") : title.Trim(),note);
                    Plot(preset);
                }
                QrPanel(data,official,link);
            }
            var image = new RenderTargetBitmap(1200,760,96,96,PixelFormats.Pbgra32);
            image.Render(visual);
            image.Freeze();
            return image;
        }

        internal static byte[] Encode(BitmapSource source)
        {
            using (var output = new MemoryStream())
            {
                var png = new PngBitmapEncoder();
                png.Frames.Add(BitmapFrame.Create(source));
                png.Save(output);
                return output.ToArray();
            }
        }
    }
}

using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Globalization;
using System.IO;

namespace PocketEQ
{
    // The shared image is rendered locally. It never contains a Windows name, serial number, or USB path.
    internal sealed class Poster
    {
        readonly Skin skin;
        readonly DrawingVisual canvas = new DrawingVisual();
        DrawingContext draw;
        internal Poster(Skin s)
        {
            skin = s;
        }

        Brush Color(string key)
        {
            return (Brush)skin.Values[key];
        }

        Pen Stroke(string key, double width)
        {
            return new Pen(Color(key), width)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round,
                LineJoin = PenLineJoin.Round
            };
        }

        void Text(string value, double x, double y, double size, string color, bool bold = false, double width = 0, string font = "")
        {
            var type = new Typeface(font == "" ? (FontFamily)skin.Values["UiFont"] : new FontFamily(font), FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal);
            var text = new FormattedText(value, CultureInfo.GetCultureInfo("zh-CN"), FlowDirection.LeftToRight, type, size, Color(color), 1);
            if (width > 0)
            {
                text.MaxTextWidth = width;
                text.Trimming = TextTrimming.CharacterEllipsis;
                text.MaxLineCount = 1;
            }

            draw.DrawText(text, new Point(x, y));
        }

        void Line(Pen p, double x, double y, double x2, double y2)
        {
            draw.DrawLine(p, new Point(x, y), new Point(x2, y2));
        }

        void Box(string key, double x, double y, double w, double h, double r)
        {
            draw.DrawRoundedRectangle(Color(key), null, new Rect(x, y, w, h), r, r);
        }

        void Curve(PeqFile preset, double x, double y, double w, double h)
        {
            var values = preset.Curve(800);
            double span = Math.Max(3, Math.Ceiling(values.Max(v => Math.Abs(v)) / 3) * 3);
            var grid = Stroke("Line", 2);
            var signal = new StreamGeometry();
            var body = new StreamGeometry();
            using (var path = signal.Open())
            using (var fill = body.Open())
            {
                fill.BeginFigure(new Point(x, y + h), true, true);
                for (int i = 0; i < values.Length; i++)
                {
                    var pt = new Point(x + i * w / (values.Length - 1), y + h * 0.5 * (1 - values[i] / span));
                    if (i == 0)
                        path.BeginFigure(pt, false, false);
                    else
                        path.LineTo(pt, true, true);
                    fill.LineTo(pt, true, true);
                }

                fill.LineTo(new Point(x + w, y + h), true, false);
            }

            foreach (int f in new[]
            {
                20,
                100,
                1000,
                5000,
                20000
            }

            )
            {
                double t = x + Math.Log10(f / 20.0) * w / 3;
                Line(grid, t, y, t, y + h);
                var label = f < 1000 ? f.ToString() : (f / 1000) + "k";
                Text(label, t - (f == 20 ? 0 : f == 20000 ? 31 : 12), y + h + 9, 18, "Muted", false, 55, "Segoe UI");
            }

            for (int i = 0; i < 3; i++)
            {
                double t = y + i * h / 2;
                Line(grid, x, t, x + w, t);
                string label = (span * (1 - i)).ToString("+0;-0;0", CultureInfo.InvariantCulture);
                Text(label, x - 52, t - 13, 18, "Muted", false, 50, "Segoe UI");
            }

            var hue = ((SolidColorBrush)Color("Accent")).Color;
            var gradient = new LinearGradientBrush(hue, System.Windows.Media.Color.FromArgb(0, hue.R, hue.G, hue.B), 90)
            {
                Opacity = 0.26
            };
            draw.DrawGeometry(gradient, null, body);
            draw.DrawGeometry(null, Stroke("Accent", 5), signal);
        }

        internal BitmapSource Render(string title, OfficialShare share, PeqFile peq)
        {
            bool official = share != null && share.Valid;
            if (!official && peq == null)
                throw new InvalidOperationException("Missing share data");
            string code = official ? share.Code : "";
            bool link = official && share.Link.Length > 0;
            string data = link ? share.Link : official ? code : peq.ToText(true);
            bool plot = peq != null;
            var geometry = new CardGeometry(plot);
            const int width = CardGeometry.Width;
            int height = geometry.Height;
            using (draw = canvas.RenderOpen())
            {
                Box("Canvas", 0, 0, width, height, 0);
                Box("Surface", 22, 22, width - 44, height - 44, 36);
                Box("Accent", 62, 58, 62, 62, 19);
                double[] bars =
                {
                    16,
                    34,
                    24,
                    12
                };
                for (int i = 0; i < 4; i++)
                    Line(Stroke("OnAccent", 5.5), 78 + 10 * i, 89 - bars[i] / 2, 78 + 10 * i, 89 + bars[i] / 2);
                Text("Pocket EQ", 142, 60, 37, "Text", true, 310, "Segoe UI");
                Text("DX1 II", 1042, 62, 32, "Secondary", true, 110, "Segoe UI");
                Text(title, 62, 158, 56, "Text", true, 1068);
                Line(Stroke("Border", 2), 62, 256, 1138, 256);
                int boxSize = geometry.Size;
                int rightX = geometry.Left;
                int rightY = geometry.Top;
                if (plot)
                {
                    string details = string.Format(CultureInfo.InvariantCulture, "{0} 段   ·   前级 {1:+0.0;-0.0;0.0} dB   ·   48 kHz 模拟", peq.Count, peq.Preamp);
                    Text(details, 63, 290, 25, "Secondary", false, 630);
                    Curve(peq, 115, 362, 530, 154);
                    if (code != "")
                    {
                        Text("分享码", 65, 589, 23, "Muted", true);
                        Text(code, 63, 620, 64, "Accent", true, 650, "Consolas");
                    }
                    else
                    {
                        Text(link ? "TOPPING Home" : "PEQ  ·  TXT", 63, 596, 39, "Accent", true, 650, "Segoe UI");
                        Text(link ? "扫码查看官方分享" : "将卡片拖入 Pocket EQ，预览并另存参数。", 64, 657, 24, "Secondary", false, 600);
                    }

                    Text("Pocket EQ   /   " + (link ? "扫码查看分享" : official ? "扫码读取分享码" : "扫码读取参数"), 65, 737, 22, "Muted");
                }
                else
                {
                    Text(code != "" ? "TOPPING Home  ·  分享码" : "TOPPING Home  ·  分享链接", 65, 304, 28, "Secondary", true, 740);
                    if (code != "")
                        Text(code, 60, 359, 110, "Accent", true, 735, "Consolas");
                    else
                        Text("扫码查看分享", 61, 376, 66, "Accent", true, 740);
                    Text(link ? "用 Pocket EQ 打开卡片，或扫码查看链接。" : "在 TOPPING Home 中选择「导入 → 分享码导入」。", 65, 514, 24, "Secondary", false, 697);
                    Text("home.toppingaudio.com", 65, 561, 22, "Muted", false, 728, "Segoe UI");
                }

                draw.DrawRoundedRectangle(Brushes.White, new Pen(Color("Border"), 2), new Rect(rightX - 2, rightY - 2, boxSize + 4, boxSize + 4), 20, 20);
                var qr = ShareImage.Code(data, boxSize - 16);
                draw.DrawImage(qr, new Rect(rightX + 8, rightY + 8, boxSize - 16, boxSize - 16));
            }

            var bmp = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(canvas);
            bmp.Freeze();
            return bmp;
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

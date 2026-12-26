using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Collections.Generic;
using ZXing;
using FormatException = System.FormatException;
using ZXing.QrCode;

namespace PocketEQ
{
    internal sealed class CardGeometry
    {
        internal const int Width = 1200, QrX = 704, QrY = 132, QrSize = 432;
        internal static Int32Rect Scaled(int x, int y, int size, double scale)
        {
            int side = (int)Math.Round(size * scale);
            return new Int32Rect((int)Math.Round(x * scale), (int)Math.Round(y * scale), side, side);
        }
        internal readonly int Height, Size, Left, Top;
        internal CardGeometry(bool plot)
        {
            Height = plot ? 820 : 672;
            Size = plot ? 448 : 352;
            Left = 1138 - Size;
            Top = plot ? 283 : 278;
        }

        internal Int32Rect Inside(double scale)
        {
            return Scaled(Left+11,Top+11,Size-22,scale);
        }
    }

    internal static class ShareImage
    {
        internal static BitmapSource Code(string data, int size)
        {
            var options = new Dictionary<EncodeHintType, object>
            {
                {
                    EncodeHintType.ERROR_CORRECTION,
                    data.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ? ZXing.QrCode.Internal.ErrorCorrectionLevel.Q : PeqFile.LooksLike(data) ? ZXing.QrCode.Internal.ErrorCorrectionLevel.L : ZXing.QrCode.Internal.ErrorCorrectionLevel.M
                },
                {
                    EncodeHintType.MARGIN,
                    4
                }
            };
            var qr = new QRCodeWriter().encode(data, BarcodeFormat.QR_CODE, size, size, options);
            int w = qr.Width, h = qr.Height;
            byte[] pixels = new byte[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    pixels[y * w + x] = qr[x, y] ? (byte)12 : (byte)255;
            var bitmap = BitmapSource.Create(w, h, 96, 96, PixelFormats.Gray8, null, pixels, w);
            bitmap.Freeze();
            return bitmap;
        }

        static void Limit(int width, int height)
        {
            if (width <= 0 || height <= 0 || width > 6000 || height > 6000 || (long)width * height > 16000000)
                throw new FormatException(Lang.T("图片过大，请裁剪至二维码区域"));
        }

        // Composite transparency over white before measuring luminance. Direct
        // BGR conversion turns a transparent QR background into solid black.
        static byte[] Luminance(BitmapSource image)
        {
            int w = image.PixelWidth, h = image.PixelHeight;
            var data=new byte[w*h];
            if (image.Format==PixelFormats.Gray8 || image.Format==PixelFormats.Bgr24)
            {
                var gray=new FormatConvertedBitmap(image,PixelFormats.Gray8,null,0);
                gray.CopyPixels(data,w,0);
                return data;
            }
            var source=new FormatConvertedBitmap(image,PixelFormats.Pbgra32,null,0);
            const int rows=64;
            var block=new byte[w*4*Math.Min(h,rows)];
            for(int y=0;y<h;y+=rows)
            {
                int height=Math.Min(rows,h-y);
                source.CopyPixels(new Int32Rect(0,y,w,height),block,w*4,0);
                for(int k=0;k<w*height;k++)
                {
                    int i=k*4;
                    int gray=(29*block[i]+150*block[i+1]+77*block[i+2]+128)>>8;
                    data[w*y+k]=(byte)Math.Min(255,gray+255-block[i+3]);
                }
            }
            return data;
        }

        static ZXing.Result Detect(BitmapSource image, bool pure)
        {
            int w = image.PixelWidth, h = image.PixelHeight;
            byte[] data=Luminance(image);
            var reader = new BarcodeReaderGeneric();
            reader.Options.PossibleFormats = new List<BarcodeFormat>
            {
                BarcodeFormat.QR_CODE
            };
            reader.Options.TryHarder = true;
            reader.Options.PureBarcode = pure;
            return reader.Decode(data,w,h,RGBLuminanceSource.BitmapFormat.Gray8);
        }

        static ZXing.Result TrySquare(BitmapSource image, Int32Rect region)
        {
            var crop = new CroppedBitmap(image,region);
            var result = Detect(crop,true) ?? Detect(crop,false);
            if (result != null || crop.PixelWidth >= 380) return result;
            var larger = new TransformedBitmap(crop,new ScaleTransform(2,2));
            return Detect(larger,true) ?? Detect(larger,false);
        }

        internal static string Read(BitmapSource image)
        {
            if (image == null)
                throw new FormatException(Lang.T("未找到图片"));
            int w = image.PixelWidth, h = image.PixelHeight;
            Limit(w, h);
            ZXing.Result result = null;
            double scale = w / (double)CardGeometry.Width;
            // Messaging apps resize a whole card to a JPEG. Start with its known QR square.
            if (Math.Abs(760 * scale - h) < 3 && w >= 300)
            {
                result = TrySquare(image,CardGeometry.Scaled(CardGeometry.QrX,CardGeometry.QrY,CardGeometry.QrSize,scale))
                    ?? TrySquare(image,CardGeometry.Scaled(806,134,332,scale)); // ToneDeck beta 2
            }
            // Backward compatibility with both Pocket EQ 0.10 card layouts.
            var layout = new CardGeometry(h > w * 0.62);
            if (result == null && Math.Abs(layout.Height * scale - h) < 3 && w >= 300)
                result = TrySquare(image,layout.Inside(scale));

            if (result == null)
                result = Detect(image, false);
            if (result == null || string.IsNullOrWhiteSpace(result.Text))
                throw new FormatException(Lang.T("图片中没有清晰的二维码。"));
            if (result.Text.Length > 4096)
                throw new FormatException(Lang.T("二维码内容过长"));
            return result.Text;
        }

        internal static bool SupportedImage(string file)
        {
            string ext = Path.GetExtension(file).ToLowerInvariant();
            return ext == ".png" || ext == ".jpeg" || ext == ".jpg";
        }

        internal static BitmapSource ChatCopy(BitmapSource image)
        {
            var small = new TransformedBitmap(image, new ScaleTransform(720.0 / image.PixelWidth, 720.0 / image.PixelWidth));
            var jpg = new JpegBitmapEncoder { QualityLevel = 75 };
            jpg.Frames.Add(BitmapFrame.Create(small));
            using (var stream = new MemoryStream())
            {
                jpg.Save(stream);
                stream.Position = 0;
                var preview = BitmapFrame.Create(stream, BitmapCreateOptions.IgnoreImageCache, BitmapCacheOption.OnLoad);
                preview.Freeze();
                return preview;
            }
        }

        internal static BitmapSource Thumbnail(string file)
        {
            using (var fs = File.OpenRead(file))
            {
                if (!SupportedImage(file) || fs.Length > 12 * 1024 * 1024) return null;
                var decoder = BitmapDecoder.Create(fs,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
                if (!(decoder is PngBitmapDecoder) && !(decoder is JpegBitmapDecoder)) return null;
                var source = decoder.Frames[0];
                Limit(source.PixelWidth,source.PixelHeight);
                double factor = Math.Min(1,160.0 / Math.Max(source.PixelWidth,source.PixelHeight));
                var scaled = new TransformedBitmap(source,new ScaleTransform(factor,factor));
                BitmapSource preview = new CachedBitmap(scaled,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                preview.Freeze();
                return preview;
            }
        }

        internal static string ReadFile(string file)
        {
            if (!SupportedImage(file))
                throw new FormatException(Lang.T("请选择 PNG 或 JPG 卡片"));
            using (var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
                return ReadStream(fs);
        }

        internal static string ReadStream(Stream fs)
        {
            if (fs.Length > 12 * 1024 * 1024)
                throw new FormatException(Lang.T("图片需小于 12 MB"));
            var decoder = BitmapDecoder.Create(fs, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
            if (!(decoder is PngBitmapDecoder) && !(decoder is JpegBitmapDecoder))
                throw new FormatException(Lang.T("仅支持 PNG 或 JPG 卡片"));
            var image = decoder.Frames[0];
            Limit(image.PixelWidth, image.PixelHeight);
            return Read(image);
        }
    }
}

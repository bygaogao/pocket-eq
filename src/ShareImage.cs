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
        internal const int Width = 1200;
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
            int side = (int)Math.Round((Size - 22) * scale);
            return new Int32Rect((int)Math.Round((Left + 11) * scale), (int)Math.Round((Top + 11) * scale), side, side);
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
                throw new FormatException("图片过大，请裁剪至二维码区域");
        }

        static ZXing.Result Detect(BitmapSource image, bool pure)
        {
            int w = image.PixelWidth, h = image.PixelHeight;
            var source = new FormatConvertedBitmap(image, PixelFormats.Bgr24, null, 0);
            int stride = 3 * w;
            byte[] data = new byte[stride * h];
            source.CopyPixels(data, stride, 0);
            var reader = new BarcodeReaderGeneric();
            reader.Options.PossibleFormats = new List<BarcodeFormat>
            {
                BarcodeFormat.QR_CODE
            };
            reader.Options.TryHarder = true;
            reader.Options.PureBarcode = pure;
            return reader.Decode(data, w, h, RGBLuminanceSource.BitmapFormat.BGR24);
        }

        internal static string Read(BitmapSource image)
        {
            if (image == null)
                throw new FormatException("未找到图片");
            int w = image.PixelWidth, h = image.PixelHeight;
            Limit(w, h);
            ZXing.Result result = null;
            double scale = w / (double)CardGeometry.Width;
            // Messaging apps resize a whole card to a JPEG. Start with its known QR square.
            var layout = new CardGeometry(h > w * 0.62);
            if (Math.Abs(layout.Height * scale - h) < 3 && w >= 300)
            {
                var square = new CroppedBitmap(image, layout.Inside(scale));
                result = Detect(square, true) ?? Detect(square, false);
                if (result == null && square.PixelWidth < 380)
                {
                    var bigger = new TransformedBitmap(square, new ScaleTransform(2, 2));
                    result = Detect(bigger, true) ?? Detect(bigger, false);
                }
            }

            if (result == null)
                result = Detect(image, false);
            if (result == null || string.IsNullOrWhiteSpace(result.Text))
                throw new FormatException("未识别到二维码，请使用原图");
            if (result.Text.Length > 4096)
                throw new FormatException("二维码内容过长");
            return result.Text;
        }

        internal static bool SupportedImage(string file)
        {
            string ext = Path.GetExtension(file).ToLowerInvariant();
            return ext == ".png" || ext == ".jpeg" || ext == ".jpg";
        }

        internal static string ReadFile(string file)
        {
            if (!SupportedImage(file))
                throw new FormatException("请选择 PNG 或 JPG 卡片");
            using (var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (fs.Length > 12 * 1024 * 1024)
                    throw new FormatException("图片需小于 12 MB");
                var decoder = BitmapDecoder.Create(fs, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
                if (!(decoder is PngBitmapDecoder) && !(decoder is JpegBitmapDecoder))
                    throw new FormatException("仅支持 PNG 或 JPG 卡片");
                var image = decoder.Frames[0];
                Limit(image.PixelWidth, image.PixelHeight);
                return Read(image);
            }
        }
    }
}

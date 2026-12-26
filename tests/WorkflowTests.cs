using System;
using System.Threading;
using System.IO;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Controls;

namespace PocketEQ
{
    internal static partial class Tests
    {
        static void DrainUntil(Func<bool> done)
        {
            if (done())
                return;
            var end = DateTime.UtcNow.AddSeconds(6);
            var frame = new DispatcherFrame();
            var interval = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(5)
            };
            interval.Tick += (s, e) =>
            {
                if (done() || DateTime.UtcNow > end)
                    frame.Continue = false;
            };
            interval.Start();
            Dispatcher.PushFrame(frame);
            interval.Stop();
            if (!done())
                throw new TimeoutException("Dispatcher test did not complete");
        }

        static void JpegTests()
        {
            foreach (string kind in new[]
            {
                "Code",
                "Link",
                "Txt"
            }

            )
            {
                string original = Path.Combine(Asset.Root, "Sample-Sleeve-" + kind + ".png");
                var bmp = BitmapFrame.Create(new Uri(original), BitmapCreateOptions.IgnoreImageCache, BitmapCacheOption.OnLoad);
                foreach (int target in new[]
                {
                    960,
                    720,
                    600
                }

                )
                {
                    string path = Path.Combine(Asset.Root, "Repost-" + kind + "-" + target + ".jpg");
                    double scale = target / (double)bmp.PixelWidth;
                    var small = new TransformedBitmap(bmp, new ScaleTransform(scale, scale));
                    var enc = new JpegBitmapEncoder
                    {
                        QualityLevel = 75
                    };
                    enc.Frames.Add(BitmapFrame.Create(small));
                    using (var stream = File.Create(path))
                        enc.Save(stream);
                    string content = ShareImage.ReadFile(path);
                    Assert(content == ShareImage.ReadFile(original), "QR survives JPEG 75 " + target + "px " + kind);
                }
            }
        }
    }
}

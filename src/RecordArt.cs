using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PocketEQ
{
    // Three face labels, no invented signal data. The grooves are shared frozen
    // vector drawings so WPF can render each scale without per-poll bitmaps.
    internal static class RecordArt
    {
        static readonly ImageSource[] records = {
            Press("#FF6747"), Press("#57C4B1"), Press("#F2B44D")
        };

        static ImageSource Press(string label)
        {
            var disc = new DrawingGroup();
            Point center = new Point(20,20);
            var ink = Ui.Solid("#141311");
            using (var dc = disc.Open())
            {
                var baseColor = new LinearGradientBrush();
                baseColor.StartPoint = new Point(.08,.02);
                baseColor.EndPoint = new Point(.92,.98);
                baseColor.GradientStops.Add(new GradientStop(Color.FromRgb(50,48,45),.04));
                baseColor.GradientStops.Add(new GradientStop(Color.FromRgb(20,18,17),.33));
                baseColor.GradientStops.Add(new GradientStop(Color.FromRgb(39,37,36),.68));
                baseColor.GradientStops.Add(new GradientStop(Color.FromRgb(12,11,10),1));
                dc.DrawEllipse(baseColor,new Pen(Ui.Solid("#806D6557"),.9),center,19.5,19.5);
                var groove = new Pen(Ui.Solid("#3DDBD7CF"),.52);
                for (double r=10; r<19; r+=1.65)
                    dc.DrawEllipse(null,groove,center,r,r);
                dc.DrawGeometry(Ui.Solid("#322C2925"),null,Geometry.Parse("M20 20L1 20A19 19 0 0 1 2.1 13.6Z"));
                dc.DrawGeometry(Ui.Solid("#22FFF6E7"),null,
                    Geometry.Parse("M20 20L3.5 10.5A19 19 0 0 1 12.6 2.5Z M20 20L36.5 29.5A19 19 0 0 1 27.4 37.5Z"));
                dc.DrawEllipse(Ui.Solid(label),new Pen(ink,1),center,8.4,8.4);
                dc.DrawEllipse(null,new Pen(Ui.Solid("#3F231C1A"),.6),center,6.8,6.8);
                dc.DrawEllipse(ink,null,center,1.65,1.65);
                dc.DrawEllipse(null,new Pen(Ui.Solid("#4FFFFFFF"),.75),center,19.5,19.5);
            }
            var source = new DrawingImage(disc);
            source.Freeze();
            return source;
        }

        internal static Image Disc(int slot, double size)
        {
            return new Image { Source=records[slot-1], Width=size, Height=size, IsHitTestVisible=false,
                VerticalAlignment=VerticalAlignment.Center };
        }
    }
}

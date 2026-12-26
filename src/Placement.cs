using System;
using System.Drawing;

namespace PocketEQ
{
    // The shell supplies physical pixels. The 8-DIP transparent margin supplies the edge gap.
    internal static class Placement
    {
        internal static Point Clamp(Point p, Rectangle work, Size size)
        {
            return new Point(Math.Max(work.Left,Math.Min(work.Right-size.Width,p.X)),
                             Math.Max(work.Top,Math.Min(work.Bottom-size.Height,p.Y)));
        }

        internal static Point Flyout(Rectangle screen, Rectangle work, Point icon, Size size, bool menu)
        {
            bool top = work.Top > screen.Top && icon.Y <= work.Top+32;
            bool left = work.Left > screen.Left && icon.X <= work.Left+32;
            bool right = work.Right < screen.Right && icon.X >= work.Right-32;
            if (work.Top==screen.Top && work.Bottom==screen.Bottom && !left && !right)
                top = icon.Y < work.Top+work.Height/2;
            int x = left ? work.Left : work.Right-size.Width;
            int y = top ? work.Top : work.Bottom-size.Height;
            if (menu)
            {
                if (!left && !right)
                    x = icon.X - size.Width + 35;
                else y = icon.Y - size.Height + 35;
            }
            return Clamp(new Point(x,y),work,size);
        }

        internal static Point Center(Rectangle work, Size size)
        {
            return Clamp(new Point(work.X+(work.Width-size.Width)/2,work.Y+(work.Height-size.Height)/2),work,size);
        }

        internal static Point Bar(Rectangle work,Size size,double x,double y,double scale)
        {
            var target = double.IsNaN(x) || double.IsNaN(y)
                ? new Point(work.Right-size.Width-(int)(34*scale),work.Top+(int)(72*scale))
                : new Point((int)Math.Round(x),(int)Math.Round(y));
            return Clamp(target,work,size);
        }
    }
}

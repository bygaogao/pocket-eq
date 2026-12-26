using System;
using System.Windows;
using System.Windows.Input;

namespace PocketEQ
{
    internal sealed partial class ResponsePlot
    {
        readonly Action publish;
        Filter origin;
        Point anchor;
        double sensitivity, logDistance, gainPerPixel;
        internal bool Editable;
        internal bool Adjusting { get { return origin!=null; } }
        internal static string Instructions
        {
            get { return Lang.T("拖动圆点调频率和增益，按住 Shift 开始微调，Esc 取消。"); }
        }

        internal Point Marker(int slot)
        {
            var band=draft.Band(slot);
            return new Point(X(band.Hz),Y(response.At(band.Hz)));
        }

        int NearMarker(Point point)
        {
            if (!Editable || select==null || publish==null || area.Width<1 || area.Height<1) return 0;
            int best=0;
            double d=13;
            for (int n=1; n<=10; n++)
            {
                if (!draft.Band(n).On) continue;
                double distance=(point-Marker(n)).Length;
                if (distance<d || (distance==d && n==draft.Selected))
                {
                    d=distance;
                    best=n;
                }
            }
            return best;
        }

        internal bool BeginAdjustment(Point point,bool fine)
        {
            if (Adjusting) return false;
            int slot=NearMarker(point);
            if (slot==0) return false;
            select(slot);
            if (slot!=draft.Selected || !Editable) return false;
            origin=draft.Band(slot);
            anchor=point;
            sensitivity=fine ? .2 : 1;
            // Freeze the units for the gesture. An expanding y-axis must not
            // amplify a drag. The shelf midpoint is half its plateau gain.
            gainPerPixel=(top-bottom)/area.Height*(origin.Kind=="PK" ? 1 : 2);
            logDistance=3/area.Width;
            draft.BeginGesture();
            InvalidateVisual();
            return true;
        }

        internal void AdjustTo(Point point)
        {
            if (!Adjusting) return;
            if (!Editable || draft.Selected!=origin.Index) { FinishAdjustment(true); return; }
            var delta=point-anchor;
            double hz=origin.Hz, gain=origin.Gain;
            // Per-axis slop keeps the untouched input at its full precision.
            if (Math.Abs(delta.X)>=3)
            {
                hz=origin.Hz*Math.Pow(10,delta.X*logDistance*sensitivity);
                hz=Math.Round(Math.Max(20,Math.Min(20000,hz)),sensitivity==1 ? 0 : 1);
            }
            if (Math.Abs(delta.Y)>=3)
            {
                gain=origin.Gain-delta.Y*gainPerPixel*sensitivity;
                gain=Math.Round(Math.Max(-12,Math.Min(12,gain)),sensitivity==1 ? 1 : 2);
            }
            if (draft.MoveBand(hz,gain)) publish();
        }

        internal void FinishAdjustment(bool cancel)
        {
            if (!Adjusting) return;
            origin=null;
            if (cancel) draft.CancelGesture();
            else draft.EndGesture();
            if (IsMouseCaptured) ReleaseMouseCapture();
            Cursor=Cursors.Cross;
            publish();
            InvalidateVisual();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            pointer=e.GetPosition(this);
            if (Adjusting)
            {
                if (e.LeftButton==MouseButtonState.Pressed) AdjustTo(pointer.Value);
                else FinishAdjustment(false);
                e.Handled=true;
            }
            Cursor=Adjusting || NearMarker(pointer.Value)>0 ? Cursors.SizeAll : Cursors.Cross;
            InvalidateVisual();
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            base.OnMouseLeave(e);
            pointer=null;
            InvalidateVisual();
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            Point point=e.GetPosition(this);
            if (NearMarker(point)==0) return;
            Focus();
            if (!BeginAdjustment(point,(Keyboard.Modifiers & ModifierKeys.Shift)!=0)) return;
            if (!CaptureMouse()) FinishAdjustment(true);
            e.Handled=true;
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonUp(e);
            if (!Adjusting) return;
            AdjustTo(e.GetPosition(this));
            FinishAdjustment(false);
            e.Handled=true;
        }

        protected override void OnLostMouseCapture(MouseEventArgs e)
        {
            base.OnLostMouseCapture(e);
            FinishAdjustment(false);
        }
    }
}

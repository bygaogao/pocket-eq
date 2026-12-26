using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;

namespace PocketEQ
{
    // The curve is derived from the draft, never from the EQ slot or its name.
    // Cache the static drawing; moving the cursor only repaints the readout.
    internal sealed partial class ResponsePlot : FrameworkElement
    {
        const int Count = 1025;
        static readonly Typeface Face=new Typeface(Theme.Sans, FontStyles.Normal,FontWeights.Medium,FontStretches.Normal);
        readonly Theme theme;
        readonly TuningDraft draft;
        readonly PeqResponse initial;
        readonly bool external;
        readonly PeqResponse.Point[] reference;
        readonly Action<int> select;
        PeqResponse.Point[] current;
        PeqResponse response;
        DrawingGroup plate;
        Point? pointer;
        Rect area;
        double bottom,top;
        bool original;
        Size size;
        double dip;
        int selected;

        internal ResponsePlot(Theme skin,TuningDraft document,Action<int> choose,Action changed=null,PeqFile compare=null)
        {
            theme=skin;
            draft=document;
            select=choose;
            publish=changed;
            Focusable=select!=null;
            KeyboardNavigation.SetIsTabStop(this,false);
            if (select!=null) AutomationProperties.SetHelpText(this,Instructions);
            Height=158;
            external=compare!=null;
            initial=new PeqResponse(compare??document.Original);
            reference=initial.Trace(Count);
            Ui.Identify(this,"tune-curve",Lang.T("均衡器模拟响应"));
            ClipToBounds=true;
            Refresh(false);
        }

        internal void Refresh(bool compare)
        {
            if (response==draft.Response && selected==draft.Selected && original==compare) return;
            if (response!=draft.Response)
            {
                response=draft.Response;
                current=response.Trace(Count);
            }
            selected=draft.Selected;
            original=compare;
            AutomationProperties.SetName(this,Lang.T("20 Hz 至 20 kHz 模拟响应，全频峰值 ")+Poster.Signed(Math.Round(response.FullPeak,1))+
                Lang.T(" dB，已启用 ")+draft.Count+(Lang.English ? "" : " 段")+
                (original ? external ? Lang.T("，含预设对照") : Lang.T("，含原稿对照") : ""));
            plate=null;
            InvalidateVisual();
        }

        double X(double hz) { return area.Left+area.Width*Math.Log10(hz/20)/3; }
        double Hz(double x) { return Math.Max(20,Math.Min(20000,20*Math.Pow(1000,(x-area.Left)/area.Width))); }
        double Y(double db) { return area.Top+(top-db)*area.Height/(top-bottom); }

        void Label(DrawingContext dc,string text,double x,double y,Brush ink,double align=.5,double font=11)
        {
            var value = new FormattedText(text,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
                Face,font,ink,dip);
            dc.DrawText(value,new Point(Math.Round(x-value.Width*align),Math.Round(y-value.Height*.5)));
        }

        void Trace(DrawingContext dc,PeqResponse.Point[] values,Pen pen,bool shade)
        {
            var path=new StreamGeometry();
            using (var g=path.Open())
            {
                for(int i=0; i<values.Length; i++)
                {
                    var p=new Point(X(values[i].Hz),Y(values[i].Db));
                    if (i==0) g.BeginFigure(p,shade,shade);
                    else g.LineTo(p,true,true);
                }
                if (shade)
                {
                    g.LineTo(area.BottomRight,false,false);
                    g.LineTo(area.BottomLeft,false,false);
                }
            }
            path.Freeze();
            if (shade)
            {
                var c=((SolidColorBrush)pen.Brush).Color;
                var wash=new LinearGradientBrush(Color.FromArgb(50,c.R,c.G,c.B),
                    Color.FromArgb(3,c.R,c.G,c.B),90);
                dc.DrawGeometry(wash,null,path);
            }
            else dc.DrawGeometry(null,pen,path);
        }

        void Build()
        {
            plate=new DrawingGroup();
            area=new Rect(36,11,Math.Max(1,size.Width-56),Math.Max(1,size.Height-40));
            double max=response.Peak,min=response.Trough;
            if (original) { max=Math.Max(max,initial.Peak); min=Math.Min(min,initial.Trough); }
            top=Math.Max(6,Math.Ceiling((max+.1)/3)*3);
            bottom=Math.Min(-6,Math.Floor((min-.1)/3)*3);
            int tick=(top-bottom)>80 ? 24 : (top-bottom)>40 ? 12 : (top-bottom)>18 ? 6 : 3;
            var muted=theme.Brush("Text2");
            var line=new Pen(theme.Brush("Border"),.8);
            var zero=new Pen(theme.Brush("BorderStrong"),1.2);
            var ink=theme.Brush("AccentText");
            var curve=new Pen(ink,2.25){ LineJoin=PenLineJoin.Round,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round };
            using (var dc=plate.Open())
            {
                dc.DrawRectangle(Brushes.Transparent,null,new Rect(size));
                int[] ticks=area.Width<420 ? new[]{20,100,1000,5000,20000} :
                    new[]{20,50,100,200,500,1000,2000,5000,10000,20000};
                foreach (int f in ticks)
                {
                    var x=X(f);
                    dc.DrawLine(line,new Point(x,area.Top),new Point(x,area.Bottom));
                    Label(dc,f<1000?f.ToString():(f/1000)+"k",x,area.Bottom+15,muted);
                }
                for(double i=Math.Ceiling(bottom/tick)*tick; i<=top; i+=tick)
                {
                    double y=Y(i);
                    dc.DrawLine(i==0?zero:line,new Point(area.Left,y),new Point(area.Right,y));
                    Label(dc,(i>0?"+":"")+i.ToString(CultureInfo.InvariantCulture),area.Left-8,y,muted,1);
                }
                Trace(dc,current,curve,true);
                if (original)
                    Trace(dc,reference,new Pen(muted,1.35){DashStyle=new DashStyle(new[]{4.0,3.0},0)},false);
                Trace(dc,current,curve,false);
                for(int index=1; index<=11; index++)
                {
                    int slot=index==11 ? selected : index;
                    if (slot==selected && index!=11) continue;
                    Filter band=draft.Band(slot);
                    if (!band.On) continue;
                    var point=new Point(X(band.Hz),Y(response.At(band.Hz)));
                    double r=select!=null && slot==selected?5:3.4;
                    dc.DrawEllipse(theme.Brush("BgRaised"),new Pen(ink,2),point,r,r);
                    if (select!=null && slot==selected) dc.DrawEllipse(ink,null,point,2.3,2.3);
                }
            }
            if (plate.CanFreeze) plate.Freeze();
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            if (RenderSize.Width<96 || RenderSize.Height<60) return;
            double scale=VisualTreeHelper.GetDpi(this).PixelsPerDip;
            if (plate==null || size!=RenderSize || dip!=scale)
            {
                dip=scale; size=RenderSize;
                Build();
            }
            dc.DrawDrawing(plate);
            if (!Adjusting && (!pointer.HasValue || !area.Contains(pointer.Value))) return;
            Filter moving=Adjusting ? draft.Band(selected) : null;
            double x=Adjusting ? X(moving.Hz) : pointer.Value.X;
            double hz=Adjusting ? moving.Hz : Hz(x), db=response.At(hz), y=Y(db);
            var ink=theme.Brush("Text");
            dc.DrawLine(new Pen(ink,.9),new Point(x,area.Top),new Point(x,area.Bottom));
            dc.DrawEllipse(ink,new Pen(theme.Brush("BgRaised"),1.25),new Point(x,y),4,4);
            const double width=152;
            double left=Math.Max(0,Math.Min(size.Width-width,x+width+12>area.Right ? x-width-10 : x+10));
            double h=original && external && !Adjusting ? 64 : original || Adjusting ? 46 : 28;
            double t=y<area.Top+area.Height*.45 ? area.Bottom-h-4 : area.Top+4;
            dc.DrawRoundedRectangle(theme.Brush("SurfaceActive"),null,new Rect(left,t,width,h),7,7);
            var text=theme.Brush("TextOnActive");
            Label(dc,Math.Round(hz).ToString(CultureInfo.InvariantCulture)+" Hz    "+Signed(db)+" dB",left+width/2,t+14,text,.5,12);
            if (Adjusting)
                Label(dc,moving.Kind+"    "+Signed(moving.Gain)+" dB",left+width/2,t+32,text,.5,11);
            else if (original)
            {
                double other=initial.At(hz);
                Label(dc,(external ? Lang.T("对照   ") : Lang.T("原稿   "))+Signed(other)+" dB",left+width/2,t+32,text,.5,11);
                if (external) Label(dc,"Δ    "+Signed(db-other)+" dB",left+width/2,t+50,text,.5,11);
            }
        }

        static string Signed(double value)
        {
            return Poster.Signed(Math.Round(value,2));
        }

    }
}

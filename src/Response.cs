using System;
using System.Collections.Generic;
using System.Linq;

namespace PocketEQ
{
    // Response of a local file only. Nothing here queries a device, recording or output level.
    // https://www.w3.org/TR/audio-eq-cookbook/ (peaking and shelving, Q input).
    internal sealed class PeqResponse
    {
        readonly double[][] filters;
        readonly double[] centers;
        readonly double preamp;
        const int Steps=2048;
        double peak, trough, fullPeak;
        double[] probes;
        double[] knots;

        internal PeqResponse(PeqFile source)
        {
            preamp=source.Preamp;
            filters=source.Filters.Where(f=>f.On && f.Gain!=0).Select(Coefficients).ToArray();
            centers=source.Filters.Where(f=>f.On).Select(f=>f.Hz).Distinct().ToArray();
        }

        // RBJ audio EQ cookbook coefficients. Draw the combined electrical response at 48 kHz.
        static double[] Coefficients(Filter f)
        {
            double a = Math.Pow(10, f.Gain / 40), w = 2 * Math.PI * f.Hz / 48000;
            double c = Math.Cos(w), v = a + 1, u = a - 1, alpha = Math.Sin(w) / (2 * f.Q), r = 2 * Math.Sqrt(a) * alpha;
            if (f.Kind == "LSC")
                return new[]
                {
                    a * (v - u * c + r),
                    2 * a * (u - v * c),
                    a * (v - u * c - r),
                    v + u * c + r,
                    -2 * (u + v * c),
                    v + u * c - r
                };
            if (f.Kind == "HSC")
                return new[]
                {
                    a * (v + u * c + r),
                    -2 * a * (u + v * c),
                    a * (v + u * c - r),
                    v - u * c + r,
                    2 * (u - v * c),
                    v - u * c - r
                };
            return new[]
            {
                1 + alpha * a,
                -2 * c,
                1 - alpha * a,
                1 + alpha / a,
                -2 * c,
                1 - alpha / a
            };
        }

        // Multiply the numerator and denominator by e^jw. One sin/cos pair
        // now serves all bands; no difference of two large squared magnitudes.
        static double Power(double[] f,int i,double cos,double sin)
        {
            double real = (f[i]+f[i+2])*cos+f[i+1];
            double imag = (f[i]-f[i+2])*sin;
            return Math.Max(real*real+imag*imag,1e-24);
        }

        internal double At(double hz)
        {
            if (!(hz>=20 && hz<=20000)) throw new ArgumentOutOfRangeException("hz");
            return GainAt(hz);
        }

        double GainAt(double hz)
        {
            double omega=2*Math.PI*hz/48000;
            double c=Math.Cos(omega), s=Math.Sin(omega), gain=preamp;
            foreach (var filter in filters)
                gain+=10*Math.Log10(Power(filter,0,c,s)/Power(filter,3,c,s));
            return gain;
        }

        double Refine(double a,double b,bool maximum)
        {
            for(int n=0; n<16; n++)
            {
                double x=a+(b-a)/3, y=b-(b-a)/3;
                if ((GainAt(x)<GainAt(y))==maximum) a=x; else b=y;
            }
            return (a+b)*.5;
        }

        // A shelf at the graph edge can have a larger peak beyond it.
        // Sweep each remaining interval from DC or Nyquist in the filter's
        // bilinear frequency coordinate. Keep the graph itself at 20–20,000 Hz.
        double OutsidePeak(bool upper)
        {
            const int count=192;
            const double rate=48000;
            double span=upper ? rate/2-20000 : 20;
            double step=Math.Tan(Math.PI*span/rate)/count;
            double nearHz=upper ? rate/2 : 0, middleHz=nearHz;
            double near=GainAt(nearHz), middle=near, best=near;
            for (int i=1;i<=count;i++)
            {
                double offset=Math.Atan(i*step)*rate/Math.PI;
                double hz=upper ? rate/2-offset : offset;
                double value=GainAt(hz);
                best=Math.Max(best,value);
                if (i>1 && middle>=near && middle>=value && middle-Math.Min(near,value)>1e-9)
                {
                    double hzPeak=Refine(Math.Min(nearHz,hz),Math.Max(nearHz,hz),true);
                    best=Math.Max(best,GainAt(hzPeak));
                }
                nearHz=middleHz;
                near=middle;
                middleHz=hz;
                middle=value;
            }
            return best;
        }

        internal double[] Samples(int count)
        {
            if (count<2 || count>8192) throw new ArgumentOutOfRangeException("count");
            var output=new double[count];
            for(int i=0; i<count; i++)
                output[i]=At(20*Math.Pow(1000,i/(count-1.0)));
            return output;
        }

        internal struct Point
        {
            internal readonly double Hz,Db;
            internal Point(double hz,double db) { Hz=hz; Db=db; }
        }

        // Measure both extremes, independent of the number of pixels available
        // for drawing. Retain the refined frequencies so a thin peak or notch
        // never floats away from its marker in either the editor or the card.
        void Measure()
        {
            if (knots!=null) return;
            if (filters.Length==0)
            {
                fullPeak=peak=trough=preamp;
                knots=centers.OrderBy(x=>x).ToArray();
                return;
            }
            probes=Samples(Steps+1);
            peak=probes.Max();
            trough=probes.Min();
            var insert=new List<double>(centers);
            for(int i=0; i<=Steps; i++)
            {
                int lo=Math.Max(0,i-1), hi=Math.Min(Steps,i+1);
                double left=probes[i]-probes[lo],right=probes[i]-probes[hi];
                if (Math.Max(Math.Abs(left),Math.Abs(right))<1e-9 || left*right<0) continue;
                bool maximum=left+right>0;
                double a=20*Math.Pow(1000,lo/(double)Steps), b=20*Math.Pow(1000,hi/(double)Steps);
                insert.Add(Refine(a,b,maximum));
            }
            knots=insert.Distinct().OrderBy(x=>x).ToArray();
            foreach (var hz in knots)
            {
                var db=At(hz);
                peak=Math.Max(peak,db);
                trough=Math.Min(trough,db);
            }
            fullPeak=Math.Max(peak,Math.Max(OutsidePeak(false),OutsidePeak(true)));
        }

        internal Point[] Trace(int count)
        {
            if (count<2 || count>8192) throw new ArgumentOutOfRangeException("count");
            Measure();
            var result=new List<Point>(count+knots.Length);
            int next=0;
            for (int i=0;i<count;i++)
            {
                double hz=20*Math.Pow(1000,i/(count-1.0));
                while (next<knots.Length && knots[next]<hz)
                {
                    double extra=knots[next++];
                    result.Add(new Point(extra,At(extra)));
                }
                if (next<knots.Length && knots[next]==hz) next++;
                int index=i*Steps;
                double db=probes!=null && index%(count-1)==0 ? probes[index/(count-1)] : At(hz);
                result.Add(new Point(hz,db));
            }
            return result.ToArray();
        }

        internal double Peak { get { Measure(); return peak; } }
        internal double Trough { get { Measure(); return trough; } }
        internal double FullPeak { get { Measure(); return fullPeak; } }

        internal bool CanReserveMargin
        {
            get { return FullPeak-preamp+ParameterSpec.Preamp.Min <= -1+1e-6; }
        }

        internal double SuggestedPreamp
        {
            get
            {
                double target = Math.Floor((preamp-FullPeak-1)*10+1e-6)/10;
                return Math.Max(ParameterSpec.Preamp.Min,Math.Min(preamp,target));
            }
        }
    }
}

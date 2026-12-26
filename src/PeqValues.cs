using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace PocketEQ
{
    internal enum Parameter { Preamp, Frequency, Gain, Q }

    // File parsing, numeric fields and sliders share one set of limits.
    internal sealed class ParameterSpec
    {
        internal const string Number = @"[-+]?(?:[0-9]{1,6}(?:\.[0-9]{1,8})?|\.[0-9]{1,8})";
        static readonly Regex Literal = new Regex("^" + Number + "$", RegexOptions.CultureInvariant);
        internal static readonly ParameterSpec Preamp = new ParameterSpec(Parameter.Preamp,"前级","dB",-30,12);
        internal static readonly ParameterSpec Frequency = new ParameterSpec(Parameter.Frequency,"频率","Hz",20,20000);
        internal static readonly ParameterSpec Gain = new ParameterSpec(Parameter.Gain,"增益","dB",-12,12);
        internal static readonly ParameterSpec Q = new ParameterSpec(Parameter.Q,"Q 值","",.1,20);

        internal readonly Parameter Id;
        internal readonly double Min, Max;
        readonly string caption;
        internal readonly string Unit;
        internal string Label { get { return Lang.T(caption); } }
        internal string Hint
        {
            get
            {
                return Lang.F("{0}范围为 {1} 到 {2} {3}",Label,Format(Min),Format(Max),Unit).Trim();
            }
        }

        ParameterSpec(Parameter id,string label,string unit,double min,double max)
        {
            Id=id; caption=label; Unit=unit; Min=min; Max=max;
        }

        internal static ParameterSpec For(Parameter id)
        {
            switch (id)
            {
                case Parameter.Preamp: return Preamp;
                case Parameter.Frequency: return Frequency;
                case Parameter.Gain: return Gain;
                case Parameter.Q: return Q;
                default: throw new ArgumentOutOfRangeException("id");
            }
        }

        internal static string Format(double value)
        {
            return value.ToString("0.########",CultureInfo.InvariantCulture);
        }

        internal bool Accepts(double value)
        {
            return value>=Min && value<=Max && Math.Round(value,8)==value;
        }

        internal bool TryRead(string input, out double value)
        {
            value=0;
            string raw=(input??"").Trim().Replace('−','-').Replace('．','.');
            if (!Literal.IsMatch(raw) ||
                !double.TryParse(raw,NumberStyles.Float,CultureInfo.InvariantCulture,out value)) return false;
            // The expression above already enforces precision. .NET Framework can
            // parse a legal decimal one ULP away from the rounded editor value.
            value=Math.Round(value,8);
            return Accepts(value);
        }

        internal double Parse(string input)
        {
            double d;
            if (!TryRead(input,out d)) throw new FormatException(Hint);
            return d;
        }
    }
}

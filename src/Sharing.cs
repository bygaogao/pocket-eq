using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace PocketEQ
{
    // Only public TOPPING links or explicitly supplied share codes. Never read browser state.
    internal sealed class OfficialShare
    {
        internal string Code = "";
        internal string Link = "";
        internal string Error = "";
        internal bool Valid
        {
            get
            {
                return Error == "" && (Code != "" || Link != "");
            }
        }

        internal string Target
        {
            get
            {
                return Link != "" ? Link : Product.Home;
            }
        }

        static readonly Regex CodeOnly = new Regex("^[A-Za-z0-9]{8}$", RegexOptions.CultureInvariant);
        static readonly Regex Marked = new Regex(@"(?:分享码|共享码|share\s*code|提取码)[\s:：#【「\[（(=-]*([A-Za-z0-9]{8})(?![A-Za-z0-9])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex Address = new Regex(@"https?://[^\s""'<>，。；、！【】《》“”‘’（）]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex SafePath = new Regex(@"^/(?:peqs?|shares?|s|presets?)(?:/[a-zA-Z0-9_-]{1,96}){0,4}/?$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
        static readonly Regex SafeQuery = new Regex(@"^(?:code|sharecode|share_code|id|shareId|presetId|lang)=[A-Za-z0-9_-]{1,96}$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        internal static OfficialShare Parse(string raw)
        {
            var value = new OfficialShare();
            string text = (raw ?? "").Trim();
            if (text == "")
                return value;
            if (text.Length > 4096)
                return new OfficialShare
                {
                    Error = "内容过长，请仅粘贴分享码或链接"
                };
            var codes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (CodeOnly.IsMatch(text))
                codes.Add(text);
            foreach (Match m in Marked.Matches(text))
                codes.Add(m.Groups[1].Value);
            foreach (Match m in Address.Matches(text))
            {
                string url = m.Value.TrimEnd('.', ',', '!', ')', ']', ';');
                Uri u;
                if (url.Length > 640 || url.Contains("\\") || url.Contains("%") || url.Contains("..") || !Uri.TryCreate(url, UriKind.Absolute, out u) || u.Scheme != "https" || !u.IsDefaultPort || u.UserInfo.Length > 0 || !string.Equals(u.Host, "home.toppingaudio.com", StringComparison.OrdinalIgnoreCase))
                    return new OfficialShare
                    {
                        Error = "请使用 TOPPING Home 的公开链接"
                    };
                if (!SafePath.IsMatch(u.AbsolutePath) || u.Fragment.Length != 0)
                    return new OfficialShare
                    {
                        Error = "链接格式不支持，请粘贴分享码"
                    };
                string[] query = u.Query.TrimStart('?').Split(new[] { '&' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (string part in query)
                {
                    if (!SafeQuery.IsMatch(part))
                        return new OfficialShare
                        {
                            Error = "请直接使用分享码或公开链接"
                        };
                    var pieces = part.Split('=');
                    if (pieces[0].EndsWith("code", StringComparison.OrdinalIgnoreCase) && CodeOnly.IsMatch(pieces[1]))
                        codes.Add(pieces[1]);
                }

                string relative = u.AbsolutePath.Trim('/');
                if ((relative == "peq" || relative == "peqs") && query.Length == 0)
                    continue;
                if (relative == "peqs/shares" || relative == "peqs/messages" || relative == "peqs/likes" || relative == "peqs/comments")
                    return new OfficialShare
                    {
                        Error = "请使用单条分享的链接"
                    };
                if (value.Link != "" && value.Link != u.AbsoluteUri)
                    return new OfficialShare
                    {
                        Error = "请一次处理一条链接"
                    };
                value.Link = u.AbsoluteUri;
            }

            if (codes.Count == 0 && value.Link == "")
            {
                foreach (Match m in Regex.Matches(text, @"(?<![A-Za-z0-9])([A-Z0-9]{8})(?![A-Za-z0-9])"))
                    codes.Add(m.Groups[1].Value);
            }

            if (codes.Count > 1)
                return new OfficialShare
                {
                    Error = "检测到多个分享码，请只保留一个"
                };
            if (codes.Count == 1)
                value.Code = codes.First().ToUpperInvariant();
            if (!value.Valid)
                value.Error = "请输入 8 位分享码或官方分享链接";
            return value;
        }

        internal string Message(string title)
        {
            if (!Valid)
                throw new InvalidOperationException();
            string detail = Code == "" ? "" : "分享码 " + Code + Environment.NewLine;
            return title + Environment.NewLine + detail + Target;
        }
    }

    internal sealed class Filter
    {
        internal int Index;
        internal string Kind;
        internal double Hz, Gain, Q;
        internal bool On;
    }

    // The files are compatible with TOPPING Home L+R txt export. We cannot edit device profiles here.
    internal sealed class PeqFile
    {
        internal double Preamp;
        internal List<Filter> Filters = new List<Filter>();
        internal int Count
        {
            get
            {
                return Filters.Count(f => f.On);
            }
        }

        static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
        const string Num = @"([-+]?(?:\d{1,6}(?:\.\d{1,8})?|\.\d{1,8}))";
        const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        static readonly Regex Level = new Regex(@"^Preamp\s*:\s*" + Num + @"\s*dB$", Options);
        static readonly Regex Band = new Regex(@"^Filter\s+([1-9]|10)\s*:\s*(ON|OFF)\s+(PK|LSC|HSC)\s+Fc\s+" + Num + @"\s*Hz\s+Gain\s+" + Num + @"\s*dB\s+Q\s+" + Num + "$", Options);
        internal static bool LooksLike(string raw)
        {
            return (raw ?? "").TrimStart('\uFEFF', ' ', '\r', '\n', '\t').StartsWith("Preamp", StringComparison.OrdinalIgnoreCase);
        }

        static double Number(string input, double min, double max, string message)
        {
            double d;
            if (!double.TryParse(input, NumberStyles.Float, Invariant, out d) || d < min || d > max || double.IsNaN(d))
                throw new FormatException(message);
            return d;
        }

        internal static PeqFile Parse(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw) || raw.Length > 32768)
                throw new FormatException("请选择 TOPPING 导出的 TXT 文件");
            var p = new PeqFile();
            bool pre = false;
            foreach (string line in raw.TrimStart('\uFEFF').Split('\n'))
            {
                string t = line.Trim();
                if (t == "")
                    continue;
                if (t.Length > 256)
                    throw new FormatException("参数行过长");
                var header = Level.Match(t);
                if (header.Success && !pre)
                {
                    p.Preamp = Number(header.Groups[1].Value, -30, 12, "前级增益超出范围");
                    pre = true;
                    continue;
                }

                var m = Band.Match(t);
                if (!m.Success)
                    throw new FormatException("仅支持 10 段以内的 PK、LSC、HSC 配置");
                int n = int.Parse(m.Groups[1].Value, Invariant);
                if (p.Filters.Any(f => f.Index == n))
                    throw new FormatException("频段编号重复");
                p.Filters.Add(new Filter { Index = n, On = m.Groups[2].Value.Equals("ON", StringComparison.OrdinalIgnoreCase), Kind = m.Groups[3].Value.ToUpperInvariant(), Hz = Number(m.Groups[4].Value, 20, 20000, "频率需在 20 Hz 到 20 kHz 之间"), Gain = Number(m.Groups[5].Value, -12, 12, "频段增益超出 ±12 dB"), Q = Number(m.Groups[6].Value, 0.1, 20, "Q 值需在 0.1 到 20 之间") });
            }

            if (!pre || p.Count == 0)
                throw new FormatException("缺少前级增益或启用的频段");
            return p;
        }

        static string F(double d)
        {
            return d.ToString("0.########", Invariant);
        }

        static string DB(double d)
        {
            return d.ToString("0.0#######", Invariant);
        }

        internal string ToText(bool forQR = false)
        {
            var s = new StringBuilder("Preamp: " + (forQR ? F(Preamp) : DB(Preamp)) + " dB\r\n");
            for (int i = 1; i <= 10; i++)
            {
                var f = Filters.FirstOrDefault(b => b.Index == i) ?? new Filter
                {
                    Kind = "PK",
                    Hz = 632,
                    Q = 0.707
                };
                // Omit only exact default placeholders. The normal TXT export reconstructs them.
                if (forQR && !f.On && f.Kind == "PK" && f.Hz == 632 && f.Gain == 0 && f.Q == 0.707)
                    continue;
                s.Append("Filter " + i + ": " + (f.On ? "ON " : "OFF ") + f.Kind + " Fc " + F(f.Hz) + " Hz Gain " + (forQR ? F(f.Gain) : DB(f.Gain)) + " dB Q " + F(f.Q) + "\r\n");
            }

            return s.ToString();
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

        static double Power(double[] f, int i, double w)
        {
            double real = f[i] + f[i + 1] * Math.Cos(w) + f[i + 2] * Math.Cos(2 * w);
            double imag = f[i + 1] * Math.Sin(w) + f[i + 2] * Math.Sin(2 * w);
            return Math.Max(real * real + imag * imag, 1e-24);
        }

        internal double[] Curve(int count)
        {
            if (count < 2 || count > 8192)
                throw new ArgumentOutOfRangeException("count");
            double[][] active = Filters.Where(f => f.On).Select(Coefficients).ToArray();
            double[] result = new double[count];
            for (int i = 0; i < count; i++)
            {
                double hz = 20 * Math.Pow(1000, i / (count - 1.0)), w = 2 * Math.PI * hz / 48000;
                result[i] = Preamp;
                foreach (var f in active)
                    result[i] += 10 * Math.Log10(Power(f, 0, w) / Power(f, 3, w));
            }

            return result;
        }
    }
}

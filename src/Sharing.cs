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

        internal string DisplayCode
        {
            get { return Code.Length == 8 ? Code.Insert(4, "-") : ""; }
        }

        internal string Target
        {
            get
            {
                return Link != "" ? Link : Product.Home;
            }
        }

        static readonly Regex CodeOnly = new Regex("^[A-Za-z0-9]{4}-?[A-Za-z0-9]{4}$", RegexOptions.CultureInvariant);
        static readonly Regex Marked = new Regex(@"(?:分享码|共享码|share\s*code|提取码)[\s:：#【「\[（(=]*([A-Za-z0-9]{4}-?[A-Za-z0-9]{4})(?![A-Za-z0-9_-])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex InMessage = new Regex(@"(?<![A-Za-z0-9_-])[A-Za-z0-9]{4}-?[A-Za-z0-9]{4}(?![A-Za-z0-9_-])", RegexOptions.CultureInvariant);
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
                    Error = Lang.T("内容过长，请仅粘贴分享码或链接")
                };
            var codes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            // Parse prose separately so URL identifiers never become a second
            // code, and adding a home page cannot hide conflicting codes.
            string body = Address.Replace(text," ").Trim();
            if (body.Contains("://"))
                return new OfficialShare { Error = Lang.T("请使用 TOPPING Home 的 HTTPS 分享链接") };
            if (CodeOnly.IsMatch(body)) codes.Add(body.Replace("-", ""));
            foreach (Match m in Marked.Matches(body))
                codes.Add(m.Groups[1].Value.Replace("-", ""));
            foreach (Match m in InMessage.Matches(body))
            {
                string candidate = m.Value;
                // Skip ordinary English words in prose. A labelled or standalone
                // all-letter code was already accepted above.
                if (candidate.Contains("-") || candidate.Any(char.IsDigit) || !candidate.Any(char.IsLower))
                    codes.Add(candidate.Replace("-", ""));
            }
            foreach (Match m in Address.Matches(text))
            {
                string url = m.Value.TrimEnd('.', ',', '!', ')', ']', ';');
                Uri u;
                if (url.Length > 640 || url.Contains("\\") || url.Contains("%") || url.Contains("..") || !Uri.TryCreate(url, UriKind.Absolute, out u) || u.Scheme != "https" || !u.IsDefaultPort || u.UserInfo.Length > 0 || !string.Equals(u.Host, "home.toppingaudio.com", StringComparison.OrdinalIgnoreCase))
                    return new OfficialShare
                    {
                        Error = Lang.T("请使用 TOPPING Home 的公开链接")
                    };
                if (!SafePath.IsMatch(u.AbsolutePath) || u.Fragment.Length != 0)
                    return new OfficialShare
                    {
                        Error = Lang.T("链接格式不支持，请粘贴分享码")
                    };
                string[] query = u.Query.TrimStart('?').Split(new[] { '&' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (string part in query)
                {
                    if (!SafeQuery.IsMatch(part))
                        return new OfficialShare
                        {
                            Error = Lang.T("请直接使用分享码或公开链接")
                        };
                    var pieces = part.Split('=');
                    if (pieces[0].EndsWith("code", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!CodeOnly.IsMatch(pieces[1]))
                            return new OfficialShare { Error = Lang.T("请检查链接中的 8 位分享码") };
                        codes.Add(pieces[1].Replace("-", ""));
                    }
                }

                string relative = u.AbsolutePath.Trim('/').ToLowerInvariant();
                bool hasReference = query.Any(part => !part.StartsWith("lang=",StringComparison.OrdinalIgnoreCase));
                if (!relative.Contains("/") && !hasReference)
                    continue;
                if (relative == "peqs/shares" || relative == "peqs/messages" || relative == "peqs/likes" || relative == "peqs/comments")
                    return new OfficialShare
                    {
                        Error = Lang.T("请使用单条分享的链接")
                    };
                if (value.Link != "" && value.Link != u.AbsoluteUri)
                    return new OfficialShare
                    {
                        Error = Lang.T("请一次处理一条链接")
                    };
                value.Link = u.AbsoluteUri;
            }

            if (codes.Count > 1)
                return new OfficialShare
                {
                    Error = Lang.T("检测到多个分享码，请只保留一个")
                };
            if (codes.Count == 1)
                value.Code = codes.First().ToUpperInvariant();
            if (!value.Valid)
                value.Error = Lang.T("请输入 8 位分享码或官方分享链接");
            return value;
        }

        internal string Message(string title)
        {
            if (!Valid)
                throw new InvalidOperationException();
            string detail = Code == "" ? "" : Lang.T("分享码 ") + Code + Environment.NewLine;
            return title + Environment.NewLine + detail + Target;
        }
    }

    internal sealed class Filter
    {
        internal int Index;
        internal string Kind;
        internal double Hz, Gain, Q;
        internal bool On;

        internal Filter Copy() { return (Filter)MemberwiseClone(); }

        internal static Filter Empty(int index)
        {
            return new Filter { Index=index, Kind="PK", Hz=632, Q=.707 };
        }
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
        internal const int MaxTextLength = 32768;
        const string Num = "(" + ParameterSpec.Number + ")";
        const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        static readonly Regex Level = new Regex(@"^Preamp\s*:\s*" + Num + @"\s*dB$", Options);
        static readonly Regex Band = new Regex(@"^Filter\s+([1-9]|10)\s*:\s*(ON|OFF)\s+(PK|LSC|HSC)\s+Fc\s+" + Num + @"\s*Hz\s+Gain\s+" + Num + @"\s*dB\s+Q\s+" + Num + "$", Options);
        // A share code may also begin with PREAMP. Match a parameter line, not a word.
        static readonly Regex ParameterLine = new Regex(@"(?:^|\n)[ \t]*(?:Preamp[ \t]*:|Filter[ \t]+\d+[ \t]*:)", Options);
        internal static bool LooksLike(string raw)
        {
            return ParameterLine.IsMatch((raw ?? "").TrimStart('\uFEFF'));
        }

        internal static PeqFile Parse(string raw)
        {
            if (raw==null || raw.Length>MaxTextLength || string.IsNullOrWhiteSpace(raw))
                throw new FormatException(Lang.T("请选择 TOPPING 导出的 TXT 文件"));
            var p = new PeqFile();
            bool pre = false;
            foreach (string line in raw.TrimStart('\uFEFF').Split('\n'))
            {
                string t = line.Trim();
                if (t == "")
                    continue;
                if (t.Length > 256)
                    throw new FormatException(Lang.T("参数行过长"));
                var header = Level.Match(t);
                if (header.Success && !pre)
                {
                    p.Preamp = ParameterSpec.Preamp.Parse(header.Groups[1].Value);
                    pre = true;
                    continue;
                }

                var m = Band.Match(t);
                if (!m.Success)
                    throw new FormatException(Lang.T("仅支持 10 段以内的 PK、LSC、HSC 配置"));
                int n = int.Parse(m.Groups[1].Value, Invariant);
                if (p.Filters.Any(f => f.Index == n))
                    throw new FormatException(Lang.T("频段编号重复"));
                p.Filters.Add(new Filter {
                    Index = n, On = m.Groups[2].Value.Equals("ON", StringComparison.OrdinalIgnoreCase),
                    Kind = m.Groups[3].Value.ToUpperInvariant(),
                    Hz = ParameterSpec.Frequency.Parse(m.Groups[4].Value),
                    Gain = ParameterSpec.Gain.Parse(m.Groups[5].Value),
                    Q = ParameterSpec.Q.Parse(m.Groups[6].Value)
                });
            }

            if (!pre || p.Count == 0)
                throw new FormatException(Lang.T("缺少前级增益或启用的频段"));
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
                var f = Filters.FirstOrDefault(b => b.Index == i) ?? Filter.Empty(i);
                // Omit only exact default placeholders. The normal TXT export reconstructs them.
                if (forQR && !f.On && f.Kind == "PK" && f.Hz == 632 && f.Gain == 0 && f.Q == 0.707)
                    continue;
                s.Append("Filter " + i + ": " + (f.On ? "ON " : "OFF ") + f.Kind + " Fc " + F(f.Hz) + " Hz Gain " + (forQR ? F(f.Gain) : DB(f.Gain)) + " dB Q " + F(f.Q) + "\r\n");
            }

            return s.ToString();
        }

        internal double[] Curve(int count)
        {
            return new PeqResponse(this).Samples(count);
        }
    }
}

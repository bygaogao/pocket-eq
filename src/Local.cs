using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Text;
using System.Text.RegularExpressions;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using Microsoft.Win32;

namespace PocketEQ
{
    internal static class Asset
    {
        internal static Stream Get(string name)
        {
            return Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
        }

        internal static string Text(string name)
        {
            using (var r = new StreamReader(Get(name)))
                return r.ReadToEnd();
        }

        internal static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;
    }

    // Complete a private sibling file before updating the requested path.
    // A failed or cancelled export must never leave a truncated original.
    internal static class LocalOutput
    {
        internal static void Write(string path,byte[] data,bool replaceExisting)
        {
            string target=Path.GetFullPath(path);
            string stage=Path.Combine(Path.GetDirectoryName(target),"."+Guid.NewGuid().ToString("N")+".part");
            bool replacing=replaceExisting && File.Exists(target);
            bool own=false;
            try
            {
                using (var file=new FileStream(stage,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {
                    own=true;
                    file.Write(data,0,data.Length);
                    file.Flush(true);
                }
                if (replacing) File.Replace(stage,target,null);
                else File.Move(stage,target);
                own=false;
            }
            finally
            {
                if (own) File.Delete(stage);
            }
        }
    }

    internal sealed class Prefs
    {
        internal string Theme = "Auto";
        internal bool English;
        internal ShortcutScheme Shortcuts;
        internal bool Pin = true, Mini, Quiet = true, ReducedMotion, QuietSwitches;
        internal bool? LaunchAtLogin;
        internal double X = double.NaN, Y = double.NaN;
        readonly string root;
        internal string PresetFolder { get { return Path.Combine(root,"Presets"); } }
        readonly Dictionary<string, string> data = new Dictionary<string, string>();
        internal static Prefs LoadProduct(string root)
        {
            string preview = Path.Combine(root,"BSide");
            string fallback = File.Exists(Path.Combine(preview,"preferences.v1")) ? preview : Path.Combine(root,"PocketEQ");
            return new Prefs(Path.Combine(root,Product.Brand),fallback,Lang.UseEnglishByDefault);
        }

        internal Prefs(string dir, string previousDir = null,bool firstEnglish=false)
        {
            root = dir;
            English=firstEnglish;
            try
            {
                var file = Path.Combine(root, "preferences.v1");
                bool migrating = previousDir != null && !File.Exists(file);
                if (migrating) file = Path.Combine(previousDir, "preferences.v1");
                if (!File.Exists(file) || new FileInfo(file).Length > 131072)
                    return;
                foreach (string s in File.ReadAllLines(file))
                {
                    int sep = s.IndexOf('=');
                    if (sep > 0)
                        data[s.Substring(0, sep)] = s.Substring(sep + 1);
                }

                Theme = Get("theme", "Auto");
                // Earlier installs without a language field used Chinese.
                English = Get("language","zh-CN")=="en";
                Quiet = Get("quiet", "1") == "1";
                QuietSwitches = Get("quietSwitches", "0") == "1";
                ReducedMotion = Get("reducedMotion", "0") == "1";
                Pin = Get("pin", "1") == "1";
                Mini = Get("mini", "0") == "1";
                string shortcut = Get("shortcuts", "");
                Shortcuts = shortcut=="CtrlAlt" ? ShortcutScheme.CtrlAlt :
                    shortcut=="CtrlShift" ? ShortcutScheme.CtrlShift : ShortcutScheme.Off;

                string boot = Get("autostart", "");
                if (boot == "1" || boot == "0")
                    LaunchAtLogin = boot == "1";
                if (!migrating)
                {
                    X = Number("left");
                    Y = Number("top");
                }
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        double Number(string key)
        {
            double v;
            return double.TryParse(Get(key, ""), NumberStyles.Float, CultureInfo.InvariantCulture, out v) && Math.Abs(v) < 100000 ? v : double.NaN;
        }

        string Get(string k, string d)
        {
            string s;
            return data.TryGetValue(k, out s) ? s : d;
        }

        internal static int TextLength(string value)
        {
            return new StringInfo(value ?? "").LengthInTextElements;
        }

        internal string Name(string key, int n)
        {
            var s = Get(key + "." + n, "").Trim();
            return s.Length > 96 || s.Any(char.IsControl) ? "" : s;
        }

        internal void Name(string key, int n, string s)
        {
            string clean = new string (s.Where(c => !char.IsControl(c)).ToArray()).Trim();
            if (clean.Length > 96 || TextLength(clean) > 12)
                throw new ArgumentOutOfRangeException("s");
            if (clean.Length == 0)
                data.Remove(key + "." + n);
            else
                data[key + "." + n] = clean;
        }

        internal bool HasRecall(string key)
        {
            string value = Get(key + ".last", "");
            return value == "1" || value == "2" || value == "3";
        }

        internal bool WasExternal(string key) { return Get(key + ".last", "") == "4"; }

        internal int Recall(string key)
        {
            string v = Get(key + ".last", "1");
            return v == "2" ? 2 : v == "3" ? 3 : 1;
        }

        internal void Recall(string key, int n)
        {
            // The external preset is read-only. Record it to invalidate any older local slot.
            if (n > 0 && n <= 4)
                data[key + ".last"] = n.ToString(CultureInfo.InvariantCulture);
        }

        internal bool Save()
        {
            try
            {
                Directory.CreateDirectory(root);
                data["theme"] = Theme;
                data["language"] = English ? "en" : "zh-CN";
                data["quiet"] = Quiet ? "1" : "0";
                data["quietSwitches"] = QuietSwitches ? "1" : "0";
                data["reducedMotion"] = ReducedMotion ? "1" : "0";
                data["mini"] = Mini ? "1" : "0";
                data["shortcuts"] = Shortcuts.ToString();
                data["pin"] = Pin ? "1" : "0";
                data.Remove("taskbar");
                if (LaunchAtLogin.HasValue)
                    data["autostart"] = LaunchAtLogin.Value ? "1" : "0";
                data["left"] = X.ToString(CultureInfo.InvariantCulture);
                data["top"] = Y.ToString(CultureInfo.InvariantCulture);
                string file = Path.Combine(root,"preferences.v1");
                string content=string.Join(Environment.NewLine,data.Select(e=>e.Key+"="+e.Value))+Environment.NewLine;
                LocalOutput.Write(file,Encoding.UTF8.GetBytes(content),replaceExisting:true);
                return true;
            }
            catch (IOException)
            {
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
        }
    }

    // An external theme is a small, versioned data file, never XAML or executable markup.
    internal sealed class Skin
    {
        internal string Id, Name, EnglishName;
        internal string Caption { get { return Lang.English && EnglishName!=null ? EnglishName : Name; } }
        internal int Row;
        internal readonly Dictionary<string, object> Values = new Dictionary<string, object>();
        static readonly string[] Colors = "Canvas Surface Header Text Secondary Muted Border Pale Hover Accent OnAccent Line Warn Sun Track".Split(' ');
        static double Linear(byte value)
        {
            double v = value / 255.0;
            return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        }

        double Brightness(string token)
        {
            var color = ((SolidColorBrush)Values[token]).Color;
            return 0.2126 * Linear(color.R) + 0.7152 * Linear(color.G) + 0.0722 * Linear(color.B);
        }

        internal double ContrastRatio(string foreground,string background)
        {
            double a = Brightness(foreground), b = Brightness(background);
            return (0.05 + Math.Max(a, b)) / (0.05 + Math.Min(a, b));
        }

        internal SolidColorBrush SelectionInk(string background)
        {
            if (ContrastRatio("OnAccent",background)>=4.5) return (SolidColorBrush)Values["OnAccent"];
            if (ContrastRatio("Surface",background)>=4.5) return (SolidColorBrush)Values["Surface"];
            var light=Brightness(background)+.05;
            return light/.05 > 1.05/light ? Brushes.Black : Brushes.White;
        }

        void RequireContrast(string foreground, string background, double minimum)
        {
            if (ContrastRatio(foreground,background)<minimum)
                throw new FormatException("Theme contrast");
        }

        internal static Skin Parse(string id, string text)
        {
            var dict = new Dictionary<string, string>();
            foreach (string l in text.Split('\n'))
            {
                string line = l.Trim();
                if (line == "" || line.StartsWith(";"))
                    continue;
                int eq = line.IndexOf('=');
                if (eq < 1 || line.Length > 96)
                    throw new FormatException();
                dict.Add(line.Substring(0, eq).Trim(), line.Substring(eq + 1).Trim());
            }

            if (dict["Version"] != "1" || dict["Name"].Length == 0 || dict["Name"].Length > 15 || dict["Name"].Any(char.IsControl) || dict["Name"] == "跟随系统")
                throw new FormatException();
            var skin = new Skin
            {
                Id = id,
                Name = dict["Name"]
            };
            string english;
            if (dict.TryGetValue("NameEn",out english))
            {
                if (english.Length==0 || english.Length>15 || english.Any(char.IsControl) || english=="System")
                    throw new FormatException("Theme name");
                skin.EnglishName=english;
            }
            foreach (string token in Colors)
            {
                string code = dict[token];
                if (!Regex.IsMatch(code, "^#[a-fA-F0-9]{6}$"))
                    throw new FormatException();
                var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(code));
                brush.Freeze();
                skin.Values[token] = brush;
            }

            skin.RequireContrast("Text", "Surface", 4.5);
            skin.RequireContrast("Secondary", "Surface", 4.5);
            skin.RequireContrast("Secondary", "Canvas", 4.5);
            skin.RequireContrast("OnAccent", "Accent", 3);
            skin.RequireContrast("Accent", "Surface", 3);
            skin.RequireContrast("Warn", "Surface", 3);
            foreach (string key in new[]
            {
                "WindowRadius",
                "RowRadius",
                "CardRadius"
            }

            )
            {
                int radius = int.Parse(dict[key], CultureInfo.InvariantCulture);
                if (radius < 0 || radius > 24)
                    throw new FormatException();
                skin.Values[key] = new CornerRadius(radius);
            }

            skin.Row = int.Parse(dict["RowHeight"], CultureInfo.InvariantCulture);
            int size = int.Parse(dict["FontSize"], CultureInfo.InvariantCulture);
            if (skin.Row < 40 || skin.Row > 52 || size < 12 || size > 16)
                throw new FormatException();
            skin.Values["RowHeight"] = (double)skin.Row;
            skin.Values["BodySize"] = (double)size;
            string family = dict["FontFamily"];
            if (!Regex.IsMatch(family, @"^[\p{L}\p{N} _-]{1,48}$"))
                throw new FormatException();
            skin.Values["UiFont"] = new FontFamily(family + ", Microsoft YaHei UI");
            return skin;
        }

        internal static bool SystemDark()
        {
#if TESTS
            return false;
#else
            try
            {
                return Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1)) == 0;
            }
            catch
            {
                return false;
            }
#endif
        }

        internal static List<Skin> Load(string folder, out int bad)
        {
            bad = 0;
            var skins = new List<Skin>
            {
                Parse("Light", Asset.Text("Light.skin")),
                Parse("Dark", Asset.Text("Dark.skin"))
            };
            try
            {
                if (Directory.Exists(folder))
                    foreach (string f in Directory.EnumerateFiles(folder, "*.skin").Take(24).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                    {
                        try
                        {
                            var info = new FileInfo(f);
                            if ((info.Attributes & FileAttributes.ReparsePoint) != 0 || info.Length > 8192)
                                throw new FormatException();
                            var opt = Parse("custom/" + Path.GetFileName(f), File.ReadAllText(f, Encoding.UTF8));
                            if (skins.Any(x => x.Name == opt.Name || (x.EnglishName??x.Name)==(opt.EnglishName??opt.Name)))
                                throw new FormatException();
                            skins.Add(opt);
                        }
                        catch
                        {
                            bad++;
                        }
                    }
            }
            catch
            {
                bad++;
            }

            return skins;
        }
    }
}

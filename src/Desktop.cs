using System;
using System.IO;
using System.Globalization;
using System.Windows.Media.Imaging;

namespace PocketEQ
{
    internal interface IDesktop
    {
        void Open(string target);
        void Listen(ListeningPage page);
        Func<PresetSource> Paste();
        void Copy(string text);
        void CopyPicture(BitmapSource bitmap);
        string Browse();
        string[] BrowseSet();
        bool SaveFile(string name, string extension, byte[] bytes);
    }

    internal sealed class PresetSource
    {
        internal readonly string Name, Text;
        internal readonly bool FileText;
        internal PresetSource(string name, string text,bool fileText=false)
        {
            Name = name;
            Text = text;
            FileText=fileText;
        }

        internal static PresetSource Load(string path)
        {
            if (ShareImage.SupportedImage(path))
                return new PresetSource(Path.GetFileNameWithoutExtension(path), ShareImage.ReadFile(path));
            if (!string.Equals(Path.GetExtension(path), ".txt", StringComparison.OrdinalIgnoreCase))
                throw new FormatException(Lang.T("请选择 TXT 参数文件或 PNG、JPG 分享卡片"));
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (stream.Length > 32768)
                    throw new FormatException(Lang.T("文件超过 32 KB"));
                using (var reader = new StreamReader(stream, System.Text.Encoding.UTF8, true))
                    return new PresetSource(Path.GetFileNameWithoutExtension(path), reader.ReadToEnd(),true);
            }
        }
    }

    internal static class FileName
    {
        // Limit the suggested name without splitting surrogate pairs or a base
        // character and its combining marks. The source title stays untouched.
        internal static string Suggest(string input,int elements,int units)
        {
            string s=(input??"").Trim();
            foreach (char c in Path.GetInvalidFileNameChars())
                s = s.Replace(c, ' ');
            s=s.Trim();
            var offsets=StringInfo.ParseCombiningCharacters(s);
            for(int n=Math.Min(elements,offsets.Length);n>0;n--)
            {
                int end=n==offsets.Length ? s.Length : offsets[n];
                if(end<=units) return s.Substring(0,end).TrimEnd(' ','.');
            }
            return "";
        }

        internal static string Safe(string name)
        {
            string s=Suggest(name,80,80);
            return (Lang.English ? Product.Brand : Product.ShortName) + (s.Length > 0 ? "-" + s : "");
        }
    }
}

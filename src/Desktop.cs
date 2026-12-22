using System;
using System.IO;
using System.Windows.Media.Imaging;

namespace PocketEQ
{
    internal interface IDesktop
    {
        void Open(string target);
        Func<PresetSource> Paste();
        void Copy(string text);
        void CopyPicture(BitmapSource bitmap);
        string Browse();
        bool SaveFile(string name, string extension, byte[] bytes);
    }

    internal sealed class PresetSource
    {
        internal readonly string Name, Text;
        internal PresetSource(string name, string text)
        {
            Name = name;
            Text = text;
        }

        internal static PresetSource Load(string path)
        {
            if (ShareImage.SupportedImage(path))
                return new PresetSource(Path.GetFileNameWithoutExtension(path), ShareImage.ReadFile(path));
            if (!string.Equals(Path.GetExtension(path), ".txt", StringComparison.OrdinalIgnoreCase))
                throw new FormatException("请选择 TXT 参数文件或 PNG、JPG 分享卡片");
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (stream.Length > 32768)
                    throw new FormatException("文件超过 32 KB");
                using (var reader = new StreamReader(stream, System.Text.Encoding.UTF8, true))
                    return new PresetSource(Path.GetFileNameWithoutExtension(path), reader.ReadToEnd());
            }
        }
    }

    internal static class FileName
    {
        internal static string Safe(string s)
        {
            foreach (char c in Path.GetInvalidFileNameChars())
                s = s.Replace(c, ' ');
            s = s.Trim().TrimEnd('.').Trim();
            return "Pocket EQ" + (s.Length > 0 ? " - " + s : "");
        }
    }
}

using System;
using System.Windows;
using System.Windows.Media.Imaging;
using System.IO;
using System.Diagnostics;
using Microsoft.Win32;

namespace PocketEQ
{
    internal sealed class WindowsStartupStore : IStartupStore
    {
        const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public string Read()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(Run, false))
            {
                object v = key == null ? null : key.GetValue(Product.RunValue, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                if (v != null && !(v is string))
                    throw new InvalidDataException();
                return (string)v;
            }
        }

        public void Write(string command)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(Run))
                key.SetValue(Product.RunValue, command, RegistryValueKind.String);
        }

        public void Remove()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(Run, true))
                if (key != null)
                    key.DeleteValue(Product.RunValue, false);
        }
    }

    internal sealed class WindowsDesktop : IDesktop
    {
        internal Window Owner;
        public void Open(string target)
        {
            string directory = Path.Combine(Asset.Root, "Skins");
            if (target == directory)
                Directory.CreateDirectory(directory);
            else if (target != Path.Combine(Asset.Root, "Guide.txt") && target != Product.Profile && target != Product.Home && target != Product.Community && target != Product.Shares)
            {
                var entry = OfficialShare.Parse(target);
                if (!entry.Valid || entry.Link != target)
                    throw new InvalidOperationException("Unknown destination");
            }

            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        }

        public Func<PresetSource> Paste()
        {
            if (Clipboard.ContainsText())
            {
                string value = Clipboard.GetText();
                return () => new PresetSource("", value);
            }

            if (Clipboard.ContainsImage())
            {
                var image = Clipboard.GetImage();
                if (image != null)
                {
                    image.Freeze();
                    return () => new PresetSource("", ShareImage.Read(image));
                }
            }

            return () => new PresetSource("", "");
        }

        public void Copy(string text)
        {
            Clipboard.SetDataObject(text, true);
        }

        public void CopyPicture(BitmapSource bitmap)
        {
            var content = new DataObject();
            content.SetImage(bitmap);
            using (var image = new MemoryStream(Poster.Encode(bitmap)))
            {
                content.SetData("PNG", image);
                Clipboard.SetDataObject(content, true);
            }
        }

        public string Browse()
        {
            var d = new OpenFileDialog
            {
                Title = "打开 EQ 分享",
                Filter = "PEQ 文件与分享卡片|*.txt;*.png;*.jpg;*.jpeg|PEQ 文本 (*.txt)|*.txt|分享卡片|*.png;*.jpg;*.jpeg",
                Multiselect = false,
                CheckFileExists = true
            };
            return d.ShowDialog(Owner) == true ? d.FileName : null;
        }

        public bool SaveFile(string name, string extension, byte[] bytes)
        {
            if (extension != "png" && extension != "txt")
                throw new ArgumentException("extension");
            var d = new SaveFileDialog
            {
                FileName = FileName.Safe(name) + "." + extension,
                AddExtension = true,
                DefaultExt = "." + extension,
                OverwritePrompt = true,
                Filter = extension == "png" ? "分享卡片 (*.png)|*.png" : "PEQ 参数 (*.txt)|*.txt",
                Title = "另存为"
            };
            if (d.ShowDialog(Owner) != true)
                return false;
            if (!string.Equals(Path.GetExtension(d.FileName), "." + extension, StringComparison.OrdinalIgnoreCase))
                throw new FormatException("请保留原文件扩展名");
            File.WriteAllBytes(d.FileName, bytes);
            return true;
        }
    }
}

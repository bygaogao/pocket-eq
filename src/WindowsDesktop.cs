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

    internal sealed class WindowsDesktop : IDesktop,IDisposable
    {
        readonly PreviewFiles previews=new PreviewFiles(Path.GetTempPath());
        internal Window Owner;
        readonly string presetFolder;
        internal WindowsDesktop(string folder) { presetFolder=folder; }
        public void Listen(ListeningPage page)
        {
            previews.Show(page,file=>Process.Start(new ProcessStartInfo(file) { UseShellExecute=true }));
        }

        public void Dispose() { previews.Dispose(); }

        public void Open(string target)
        {
            string directory = Path.Combine(Asset.Root, "Skins");
            if (target == directory || target == presetFolder)
                Directory.CreateDirectory(target);
            else if (target != Path.Combine(Asset.Root, "Guide.txt") && target != Path.Combine(Asset.Root,"Guide.en.txt") &&
                target != Product.Profile && target != Product.Home && target != Product.Community && target != Product.Shares)
            {
                var entry = OfficialShare.Parse(target);
                if (!entry.Valid || entry.Link != target)
                    throw new InvalidOperationException("Unknown destination");
            }

            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        }

        public Func<PresetSource> Paste()
        {
            return PasteSource.Capture(Clipboard.GetDataObject());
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
            string[] chosen=Choose(false);
            return chosen==null ? null : chosen[0];
        }

        public string[] BrowseSet() { return Choose(true); }

        string[] Choose(bool multiple)
        {
            var d = new OpenFileDialog
            {
                Title = Lang.T("选择 PEQ 参数或分享卡片"),
                Filter = Lang.T("PEQ 文件与分享卡片|*.txt;*.png;*.jpg;*.jpeg|PEQ 文本 (*.txt)|*.txt|分享卡片|*.png;*.jpg;*.jpeg"),
                Multiselect = multiple,
                CheckFileExists = true
            };
            if (multiple && Directory.Exists(presetFolder)) d.InitialDirectory=presetFolder;
            return d.ShowDialog(Owner) == true ? d.FileNames : null;
        }

        public bool SaveFile(string name, string extension, byte[] bytes)
        {
            if (extension != "png" && extension != "txt" && extension != "html")
                throw new ArgumentException("extension");
            var d = new SaveFileDialog
            {
                FileName = FileName.Safe(name) + "." + extension,
                AddExtension = true,
                DefaultExt = "." + extension,
                OverwritePrompt = true,
                Filter = extension == "png" ? Lang.T("分享卡片 (*.png)|*.png") :
                    extension == "html" ? Lang.T("独立试听页 (*.html)|*.html") : Lang.T("PEQ 参数 (*.txt)|*.txt"),
                Title = Lang.T("另存为")
            };
            if (d.ShowDialog(Owner) != true)
                return false;
            if (!string.Equals(Path.GetExtension(d.FileName), "." + extension, StringComparison.OrdinalIgnoreCase))
                throw new FormatException(Lang.T("请保留原文件扩展名"));
            LocalOutput.Write(d.FileName,bytes,replaceExisting:true);
            return true;
        }
    }
}

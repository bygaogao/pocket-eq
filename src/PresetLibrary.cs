using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace PocketEQ
{
    // Local TXT copies only. Browsing lists names; it never parses the contents
    // of other files. Only the selected item is read. No slot is inferred.
    internal sealed class PresetLibrary
    {
        internal readonly string Folder;

        internal PresetLibrary(string path) { Folder=path; }

        internal sealed class Item
        {
            internal readonly string Name, FilePath;
            internal readonly DateTime Modified;
            internal Item(FileInfo file)
            {
                Modified=file.LastWriteTimeUtc;
                FilePath=file.FullName;
                Name=Path.GetFileNameWithoutExtension(file.Name);
                foreach (var prefix in new[]{Product.Brand+"-",Product.ShortName+"-"})
                {
                    if (!Name.StartsWith(prefix,StringComparison.Ordinal) || Name.Length<=prefix.Length) continue;
                    Name=Name.Substring(prefix.Length);
                    break;
                }
            }
        }

        internal List<Item> Items()
        {
            var dir=new DirectoryInfo(Folder);
            if (!dir.Exists) return new List<Item>();
            return dir.EnumerateFiles("*.txt",SearchOption.TopDirectoryOnly)
                .Where(f=>string.Equals(f.Extension,".txt",StringComparison.OrdinalIgnoreCase) &&
                    (f.Attributes & (FileAttributes.ReparsePoint|FileAttributes.Hidden|FileAttributes.System))==0)
                .Select(f=>new Item(f)).OrderByDescending(f=>f.Modified)
                .ThenBy(f=>f.Name,StringComparer.OrdinalIgnoreCase).ToList();
        }

        internal static bool CanName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            string clean=name.Trim();
            return clean.Length<=96 && Prefs.TextLength(clean)<=24 &&
                clean.IndexOfAny(Path.GetInvalidFileNameChars())==-1 && !clean.EndsWith(".",StringComparison.Ordinal);
        }

        internal static string NextName(string original,IEnumerable<string> existing)
        {
            var names=new HashSet<string>(existing,StringComparer.OrdinalIgnoreCase);
            original=FileName.Suggest(original,24,96);
            if (original.Length==0) original=Lang.T("未命名");
            if (!names.Contains(original)) return original;
            for (int i=2;;i++)
            {
                string suffix=" "+i.ToString(CultureInfo.InvariantCulture);
                string choice=FileName.Suggest(original,24-suffix.Length,96-suffix.Length)+suffix;
                if (!names.Contains(choice)) return choice;
            }
        }

        internal void Add(string label,PeqFile preset)
        {
            if (!CanName(label)) throw new FormatException(Lang.T("请使用 1–24 个合法文件名字符。"));
            string name=label.Trim();
            string target=Path.Combine(Folder,Product.Brand+"-"+name+".txt");
            string text=PeqFile.Parse(preset.ToText()).ToText();
            Directory.CreateDirectory(Folder);
            try
            {
                if (Items().Any(i=>string.Equals(i.Name,name,StringComparison.OrdinalIgnoreCase)))
                    throw new FormatException(Lang.T("已有同名预设，请换个名称。"));
                LocalOutput.Write(target,Encoding.ASCII.GetBytes(text),replaceExisting:false);
            }
            catch (IOException)
            {
                if (File.Exists(target)) throw new FormatException(Lang.T("已有同名预设，请换个名称。"));
                throw;
            }
        }
    }
}

using System;
using System.IO;

namespace PocketEQ
{
    internal interface IStartupStore
    {
        string Read();
        void Write(string command);
        void Remove();
    }

    // Startup and settings reads never register the app or redirect another copy.
    // Only an explicit action in Settings may change our per-user entry.
    internal sealed class Startup
    {
        readonly IStartupStore store;
        readonly Prefs prefs;
        readonly string path;
        internal bool Enabled { get; private set; }
        string reason="";
        internal string Error { get { return Lang.T(reason); } private set { reason=value; } }
        internal bool OtherCopy { get; private set; }

        internal Startup(IStartupStore storage, Prefs preferences, string executable)
        {
            store = storage;
            prefs = preferences;
            path = executable;
        }

        internal static string Command(string exe)
        {
            if (string.IsNullOrWhiteSpace(exe) || !Path.IsPathRooted(exe) || exe.IndexOf('"') >= 0 || !string.Equals(Path.GetFileName(exe), Product.Exe, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Invalid application location");
            string cmd = "\"" + exe + "\" --tray";
            if (cmd.Length > 260)
                throw new PathTooLongException();
            return cmd;
        }

        static bool Owned(string value)
        {
            if (string.IsNullOrEmpty(value))
                return true;
            if (!value.StartsWith("\"", StringComparison.Ordinal) || !value.EndsWith("\" --tray", StringComparison.OrdinalIgnoreCase))
                return false;
            int end = value.IndexOf('"', 1);
            if (end != value.Length - 8)
                return false;
            string location = value.Substring(1, end - 1);
            if (!Path.IsPathRooted(location)) return false;
            string name = Path.GetFileName(location);
            return string.Equals(name, "PocketEQ.exe", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(name, "BSide.exe", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(name, Product.Exe, StringComparison.OrdinalIgnoreCase);
        }

        bool Inspect(string value)
        {
            Enabled=OtherCopy=false;
            if (!Owned(value))
            {
                Error="启动项名称已被占用";
                return false;
            }
            Enabled=!string.IsNullOrEmpty(value);
            OtherCopy=Enabled && !string.Equals(value,"\""+path+"\" --tray",StringComparison.OrdinalIgnoreCase);
            return true;
        }

        internal void Refresh()
        {
            Error = "";
            try { Inspect(store.Read()); }
            catch (Exception)
            {
                Enabled=OtherCopy=false;
                Error = "无法读取 Windows 启动项";
            }
        }

        internal void Set(bool want)
        {
            Error = "";
            try
            {
                string found = store.Read();
                if (!Inspect(found)) return;

                string expected = want ? Command(path) : null;
                if (!string.Equals(expected,found,StringComparison.OrdinalIgnoreCase))
                {
                    if (want) store.Write(expected);
                    else if (!string.IsNullOrEmpty(found)) store.Remove();
                }
                string actual = store.Read();
                if (!Inspect(actual)) return;
                if (want!=Enabled || OtherCopy)
                {
                    Error = "启动项未生效，请重试";
                    return;
                }

                prefs.LaunchAtLogin = want;
                if (!prefs.Save())
                    Error = "启动设置已更新，本机偏好未保存";
            }
            catch (PathTooLongException)
            {
                Error = "请移至较短路径后开启";
            }
            catch (Exception)
            {
                Refresh();
                Error = "无法修改 Windows 启动项";
            }
        }
    }
}

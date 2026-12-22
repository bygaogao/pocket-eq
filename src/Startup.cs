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

    // Only ever manage our own per-user entry. Logon execution never rewrites it.
    internal sealed class Startup
    {
        readonly IStartupStore store;
        readonly Prefs prefs;
        readonly string path;
        internal bool Enabled { get; private set; }
        internal string Error { get; private set; }
        internal bool FirstUse { get; private set; }

        internal Startup(IStartupStore storage, Prefs preferences, string executable)
        {
            store = storage;
            prefs = preferences;
            path = executable;
        }

        internal static string Command(string exe)
        {
            if (string.IsNullOrWhiteSpace(exe) || !Path.IsPathRooted(exe) || exe.IndexOf('"') >= 0 || !string.Equals(Path.GetFileName(exe), "PocketEQ.exe", StringComparison.OrdinalIgnoreCase))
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
            return string.Equals(Path.GetFileName(value.Substring(1, end - 1)), "PocketEQ.exe", StringComparison.OrdinalIgnoreCase);
        }

        internal void Initialize(bool fromLogon)
        {
            Error = "";
            try
            {
                string found = store.Read();
                if (!Owned(found))
                {
                    Error = "启动项名称已被占用";
                    return;
                }

                Enabled = !string.IsNullOrEmpty(found);
                if (fromLogon)
                    return;
                FirstUse = !prefs.LaunchAtLogin.HasValue;
                if (prefs.LaunchAtLogin == false)
                {
                    if (Enabled)
                        Set(false);
                    return;
                }

                // A missing key after an earlier successful setup may be an explicit user choice in Windows.
                if (prefs.LaunchAtLogin == true && !Enabled)
                {
                    prefs.LaunchAtLogin = false;
                    prefs.Save();
                    return;
                }

                if (!string.Equals(found, Command(path), StringComparison.OrdinalIgnoreCase))
                    Set(true);
                else if (!prefs.LaunchAtLogin.HasValue)
                {
                    prefs.LaunchAtLogin = true;
                    prefs.Save();
                }
            }
            catch (PathTooLongException)
            {
                Error = "请移至较短路径后开启";
            }
            catch (Exception)
            {
                Error = "无法读取 Windows 启动项";
            }
        }

        internal void Set(bool want)
        {
            Error = "";
            try
            {
                string found = store.Read();
                if (!Owned(found))
                {
                    Error = "启动项名称已被占用";
                    Enabled = false;
                    return;
                }

                string expected = want ? Command(path) : null;
                if (want)
                    store.Write(expected);
                else if (!string.IsNullOrEmpty(found))
                    store.Remove();
                string actual = store.Read();
                Enabled = !string.IsNullOrEmpty(actual) && Owned(actual);
                if (!string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase))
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
                Error = "无法修改 Windows 启动项";
            }
        }
    }
}

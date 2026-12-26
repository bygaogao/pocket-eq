using System;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Security.Cryptography;

namespace PocketEQ
{
    internal sealed class Unit
    {
        internal readonly string Key;
        internal readonly string Path;
        internal readonly string Port;
        // Display only USB hops. Never present an interface path or a serial as a port number.
        static readonly Regex UsbHop = new Regex(@"(?:^|#)USB\(([0-9]{1,3})\)",RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        internal Unit(string path, string locationPaths = "")
        {
            Path = path;
            var first = (locationPaths ?? "").Split('\0')[0];
            var hops = UsbHop.Matches(first).Cast<Match>().Select(m => m.Groups[1].Value);
            Port = string.Join(".",hops);
            // One local key per Windows HID interface. No serial number or raw path is persisted.
            using (var sha = SHA256.Create())
                Key = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(path.ToUpperInvariant())), 0, 12).Replace("-", "");
        }

        internal string ShortID
        {
            get
            {
                return Key.Substring(0, 5);
            }
        }
    }

    internal enum ReadError { None, Missing, Busy, Timeout, Failed }

    internal sealed class Snapshot
    {
        internal List<Unit> Found = new List<Unit>();
        internal Unit Unit;
        internal int Active = -1;
        string reason="";
        internal string Error { get { return Lang.T(reason); } set { reason=value; } }
        internal ReadError Fault;
        internal bool Connected
        {
            get
            {
                return Unit != null && Active >= 0;
            }
        }

        internal bool Choose
        {
            get
            {
                return Unit == null && Found.Count > 0;
            }
        }

        internal string Key
        {
            get
            {
                return Unit == null ? "" : Unit.Key;
            }
        }
    }

    // Bind a pending user gesture to the specific unit and mode shown when the user clicked.
    internal sealed class Request
    {
        internal readonly string Key;
        internal readonly int From, Destination;
        volatile bool withdrawn;
        internal bool Withdrawn { get { return withdrawn; } }
        internal void Withdraw() { withdrawn=true; }
        internal Request(Snapshot shown, int destination)
        {
            if (!shown.Connected || destination < 0 || destination > 3)
                throw new ArgumentOutOfRangeException("destination");
            Key = shown.Key;
            From = shown.Active;
            Destination = destination;
        }

        internal bool Matches(Snapshot now)
        {
            return !withdrawn && now.Connected && Key == now.Key && From == now.Active;
        }
    }

    internal interface IDeviceBus
    {
        List<Unit> Enumerate();
        int ReadOrSelect(Unit unit, Request request);
    }

    internal sealed class DeviceMissing : Exception
    {
        internal DeviceMissing(string message) : base(message)
        {
        }
    }

    internal static class DxIdentity
    {
        internal static bool Supported(string name, int page, int usage, int input, int output)
        {
            string token = name.Replace(" ", "").ToUpperInvariant();
            return (token == "DX1II" || token == "TOPPINGDX1II") && page == 1 && usage == 0 && input == EqProtocol.Length && output == EqProtocol.Length;
        }
    }

#if !TESTS
    internal sealed class UsbBus : IDeviceBus
    {
        public List<Unit> Enumerate()
        {
            return DxPort.Devices();
        }

        public int ReadOrSelect(Unit unit, Request request)
        {
            using (var port = DxPort.Open(unit))
                return EqProtocol.Exchange(port, request);
        }
    }

#endif
    internal sealed class Controller
    {
        readonly IDeviceBus bus;
        internal Controller(IDeviceBus b)
        {
            bus = b;
        }

        internal Snapshot Inspect(string chosen, Request request = null, bool presenceOnly = false)
        {
            var result = new Snapshot();
            try
            {
                result.Found = bus.Enumerate();
                if (presenceOnly)
                    return result;
                if (result.Found.Count == 0)
                {
                    result.Fault = ReadError.Missing;
                    result.Error = "请用 USB 数据线连接 DX1 II";
                    return result;
                }

                // Never silently replace a selected unit in a multi-device session.
                if (chosen != null)
                    result.Unit = result.Found.FirstOrDefault(u => u.Key == chosen);
                else if (result.Found.Count == 1)
                    result.Unit = result.Found[0];
                if (result.Unit == null)
                {
                    if (chosen != null) result.Fault = ReadError.Missing;
                    result.Error = chosen == null ? "请在上方选择设备" : "原设备已断开，请重新选择";
                    return result;
                }

                if (request != null && (request.Withdrawn || request.Key != result.Unit.Key))
                {
                    result.Error = "设备已变更，已取消切换";
                    return result;
                }

                result.Active = bus.ReadOrSelect(result.Unit, request);
                if (request != null && request.Destination != result.Active)
                    result.Error = "档位已变化，请确认后重试";
            }
            catch (DeviceMissing ex)
            {
                result.Fault = ReadError.Failed;
                result.Error = ex.Message;
            }
            catch (Win32Exception ex)
            {
                bool denied = ex.NativeErrorCode == 5 || ex.NativeErrorCode == 32 || ex.NativeErrorCode == 33;
                result.Fault = denied ? ReadError.Busy : ReadError.Failed;
                result.Error = denied ? "USB 接口被占用或无法访问" : "连接中断，请检查 USB 数据线";
            }
            catch (TimeoutException)
            {
                result.Fault = ReadError.Timeout;
                result.Error = "耳放未在规定时间内响应";
            }
            catch (Exception)
            {
                result.Fault = ReadError.Failed;
                result.Error = "读取失败，请检查 USB 连接";
            }

            // The Windows device list can change while a request is in flight.
            // Re-enumerating never opens the replacement's control endpoint for writing.
            if (request != null && !result.Connected)
            {
                try
                {
                    result.Found = bus.Enumerate();
                    if (!result.Found.Any(u => u.Key == request.Key))
                        result.Fault = ReadError.Missing;
                }
                catch (Exception) { /* Preserve the original failure. */ }
            }
            return result;
        }
    }
}

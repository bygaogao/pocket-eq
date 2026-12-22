using System;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Security.Cryptography;

namespace PocketEQ
{
    internal sealed class Unit
    {
        internal readonly string Key;
        internal readonly string Path;
        internal Unit(string path)
        {
            Path = path;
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

    internal sealed class Snapshot
    {
        internal List<Unit> Found = new List<Unit>();
        internal Unit Unit;
        internal int Active = -1;
        internal string Error = "";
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
            return now.Connected && Key == now.Key && (Destination != 0 || From == now.Active);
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

        internal Snapshot Inspect(string chosen, Request request = null)
        {
            var result = new Snapshot();
            try
            {
                result.Found = bus.Enumerate();
                if (result.Found.Count == 0)
                {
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
                    result.Error = chosen == null ? "请在上方选择设备" : "原设备已断开，请重新选择";
                    return result;
                }

                if (request != null && request.Key != result.Unit.Key)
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
                result.Error = ex.Message;
            }
            catch (Win32Exception ex)
            {
                result.Error = ex.NativeErrorCode == 5 || ex.NativeErrorCode == 32 ? "USB 被占用，请关闭其他控制程序" : "连接中断，正在重连";
            }
            catch (TimeoutException)
            {
                result.Error = "设备未响应，正在重连";
            }
            catch (Exception)
            {
                result.Error = "读取失败，请重新插拔 USB";
            }

            return result;
        }
    }
}

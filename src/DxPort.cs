using System;
using System.IO;
using System.ComponentModel;
using Microsoft.Win32.SafeHandles;
using System.Runtime.InteropServices;
using System.Threading;
using System.Text;
using System.Collections.Generic;

namespace PocketEQ
{
    // DX1 II only. Public protocol reference: https://github.com/gjcourt/toppingctl
    // No volume, output, flash, scene, profile editing or general-purpose command API.
    internal sealed class DxPort : IDisposable, IEqTransport
    {
        [DllImport("hid.dll")]
        static extern void HidD_GetHidGuid(out Guid g);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        static extern uint CM_Get_Device_Interface_List_SizeW(out int n, ref Guid g, string id, int flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        static extern uint CM_Get_Device_Interface_ListW(ref Guid g, string id, [Out] char[] buffer, int n, int flags);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern SafeFileHandle CreateFileW(string path, uint mode, uint share, IntPtr attr, uint op, uint flags, IntPtr template);
        [DllImport("hid.dll")]
        static extern bool HidD_GetProductString(SafeFileHandle h, [Out] byte[] buf, int bytes);
        [DllImport("hid.dll")]
        static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr data);
        [DllImport("hid.dll")]
        static extern bool HidD_FreePreparsedData(IntPtr data);
        [DllImport("hid.dll")]
        static extern int HidP_GetCaps(IntPtr data, [Out] ushort[] caps);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool ReadFile(SafeFileHandle h, IntPtr p, int size, IntPtr n, IntPtr ov);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool WriteFile(SafeFileHandle h, IntPtr p, int size, IntPtr n, IntPtr ov);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GetOverlappedResult(SafeFileHandle h, IntPtr ov, out int n, bool wait);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool CancelIoEx(SafeFileHandle h, IntPtr ov);
        readonly SafeFileHandle handle;
        readonly ManualResetEvent ready = new ManualResetEvent(false);
        DxPort(SafeFileHandle h)
        {
            handle = h;
        }

        public void Dispose()
        {
            handle.Dispose();
            ready.Dispose();
        }

        static string[] Paths()
        {
            Guid g;
            int n;
            HidD_GetHidGuid(out g);
            if (CM_Get_Device_Interface_List_SizeW(out n, ref g, null, 0) != 0)
                throw new IOException("HID list");
            if (n < 2)
                return new string[0];
            char[] b = new char[n];
            if (CM_Get_Device_Interface_ListW(ref g, null, b, n, 0) != 0)
                throw new IOException("HID list");
            return new string (b).Split(new char[] { '\0' }, StringSplitOptions.RemoveEmptyEntries);
        }

        [StructLayout(LayoutKind.Sequential)]
        struct PropertyKey
        {
            internal Guid format;
            internal uint id;
            internal PropertyKey(string guid,uint index) { format = new Guid(guid); id = index; }
        }

        [DllImport("cfgmgr32.dll", CharSet=CharSet.Unicode, ExactSpelling=true)]
        static extern uint CM_Get_Device_Interface_PropertyW(string path,ref PropertyKey key,out uint type,
            [Out] byte[] value,ref uint bytes,uint flags);
        [DllImport("cfgmgr32.dll", CharSet=CharSet.Unicode, ExactSpelling=true)]
        static extern uint CM_Locate_DevNodeW(out uint node,string id,uint flags);
        [DllImport("cfgmgr32.dll", ExactSpelling=true)]
        static extern uint CM_Get_Parent(out uint parent,uint node,uint flags);
        [DllImport("cfgmgr32.dll", CharSet=CharSet.Unicode, ExactSpelling=true)]
        static extern uint CM_Get_DevNode_PropertyW(uint node,ref PropertyKey key,out uint type,
            [Out] byte[] value,ref uint bytes,uint flags);

        // DEVPKEY_Device_InstanceId and DEVPKEY_Device_LocationPaths, as defined by devpkey.h.
        // These optional Windows properties never affect the identity used by a write.
        static string Location(string path)
        {
            try
            {
                var instanceId = new PropertyKey("78c34fc8-104a-4aca-9ea4-524d52996e57",256);
                var paths = new PropertyKey("a45c254e-df1c-4efd-8020-67d146a850e0",37);
                byte[] data = new byte[4096];
                uint bytes = (uint)data.Length,type,node;
                if (CM_Get_Device_Interface_PropertyW(path,ref instanceId,out type,data,ref bytes,0)!=0 ||
                    type!=0x12 || bytes<4 || bytes>data.Length || bytes%2!=0) return "";
                var instance = Encoding.Unicode.GetString(data,0,(int)bytes).TrimEnd('\0');
                if (instance.Length == 0 || CM_Locate_DevNodeW(out node,instance,0)!=0) return "";
                for (int i=0;i<3;i++)
                {
                    bytes = (uint)data.Length;
                    if (CM_Get_DevNode_PropertyW(node,ref paths,out type,data,ref bytes,0)==0 &&
                        type==0x2012 && bytes>=4 && bytes<=data.Length && bytes%2==0)
                    {
                        string value = Encoding.Unicode.GetString(data,0,(int)bytes);
                        if (value.IndexOf("USB(",StringComparison.OrdinalIgnoreCase)>=0) return value;
                    }
                    uint parent;
                    if (CM_Get_Parent(out parent,node,0)!=0) break;
                    node = parent;
                }
            }
            catch (EntryPointNotFoundException) { }
            return "";
        }

        static SafeFileHandle Get(string path, uint mode)
        {
            var h = CreateFileW(path, mode, 3, IntPtr.Zero, 3, 0x40000000, IntPtr.Zero);
            if (h.IsInvalid)
            {
                int code = Marshal.GetLastWin32Error();
                h.Dispose();
                throw new Win32Exception(code);
            }

            return h;
        }

        static bool Match(SafeFileHandle h)
        {
            byte[] raw = new byte[256];
            IntPtr pp;
            if (!HidD_GetProductString(h, raw, raw.Length))
                throw new IOException("USB product");
            string name = Encoding.Unicode.GetString(raw).TrimEnd('\0').Trim();
            if (!HidD_GetPreparsedData(h, out pp))
                throw new IOException("HID data");
            ushort[] caps = new ushort[64];
            try
            {
                if (HidP_GetCaps(pp, caps) != 0x110000)
                    throw new IOException("HID caps");
            }
            finally
            {
                HidD_FreePreparsedData(pp);
            }

            return DxIdentity.Supported(name, caps[1], caps[0], caps[2], caps[3]);
        }

        internal static List<Unit> Devices()
        {
            var found = new List<Unit>();
            bool busy = false;
            int denied = 0;
            foreach (string path in Paths())
            {
                if (!path.ToUpperInvariant().Contains(@"HID#VID_152A&PID_8750&MI_"))
                    continue;
                try
                {
                    using (var h = Get(path, 0))
                        if (Match(h))
                            found.Add(new Unit(path,Location(path)));
                }
                catch (Win32Exception ex)
                {
                    if (ex.NativeErrorCode == 5 || ex.NativeErrorCode == 32 || ex.NativeErrorCode == 33)
                        denied = ex.NativeErrorCode;
                    busy = true;
                }
                catch (IOException)
                {
                    busy = true;
                }
            }

            if (found.Count == 0 && denied != 0) throw new Win32Exception(denied);
            if (found.Count == 0 && busy)
                throw new DeviceMissing("USB 暂不可用");
            found.Sort((a, b) => String.CompareOrdinal(a.Key, b.Key));
            return found;
        }

        internal static DxPort Open(Unit target)
        {
            var h = Get(target.Path, 0xC0000000);
            try
            {
                if (!Match(h))
                    throw new DeviceMissing("设备已变更，请重新选择");
                return new DxPort(h);
            }
            catch
            {
                h.Dispose();
                throw;
            }
        }

        // One outstanding request per handle. Complete any cancelled I/O before releasing memory.
        int Transfer(bool write, byte[] buffer, int ms)
        {
            ready.Reset();
            var ov = new NativeOverlapped();
            ov.EventHandle = ready.SafeWaitHandle.DangerousGetHandle();
            IntPtr ptr = Marshal.AllocHGlobal(Marshal.SizeOf(ov));
            var bytes = GCHandle.Alloc(buffer, GCHandleType.Pinned);
            try
            {
                Marshal.StructureToPtr(ov, ptr, false);
                bool sync = write ? WriteFile(handle, bytes.AddrOfPinnedObject(), buffer.Length, IntPtr.Zero, ptr) : ReadFile(handle, bytes.AddrOfPinnedObject(), buffer.Length, IntPtr.Zero, ptr);
                int len;
                if (!sync)
                {
                    int code = Marshal.GetLastWin32Error();
                    if (code != 997)
                        throw new Win32Exception(code);
                    if (!ready.WaitOne(ms))
                    {
                        CancelIoEx(handle, ptr);
                        GetOverlappedResult(handle, ptr, out len, true);
                        throw new TimeoutException();
                    }
                }

                if (!GetOverlappedResult(handle, ptr, out len, true))
                    throw new Win32Exception(Marshal.GetLastWin32Error());
                return len;
            }
            finally
            {
                bytes.Free();
                Marshal.FreeHGlobal(ptr);
            }
        }

        public void Send(byte[] report)
        {
            if (report.Length != EqProtocol.Length || Transfer(true, report, 350) != report.Length)
                throw new IOException("Incomplete HID transfer");
        }

        public int Receive(byte[] report, int timeoutMs)
        {
            return Transfer(false, report, timeoutMs);
        }
    }
}

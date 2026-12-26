param([string]$Check=(Join-Path $PSScriptRoot '..\Build\Tests\Check.exe'))
$ErrorActionPreference='Stop'
$target=(Resolve-Path -LiteralPath $Check).Path
if([IO.Path]::GetFileName($target) -ne 'Check.exe'){throw 'Only the offline WPF test build is accepted.'}
# A disposable Win32 desktop. It is never switched to the input desktop.
if(-not ('ToneDeckDesktopTest' -as [type])){
Add-Type -TypeDefinition @"
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using System.IO;
public static class ToneDeckDesktopTest
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct StartupInfo
    {
        internal int cb;
        internal string reserved, desktop, title;
        internal int x,y,w,h,col,row,fill,flags;
        internal short show, reserved2;
        internal IntPtr reserved3, input, output, error;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Child { internal IntPtr process, thread; internal uint id, tid; }

    [DllImport("user32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
    static extern IntPtr CreateDesktopW(string name, IntPtr device, IntPtr mode, uint flags, uint access, IntPtr attributes);
    [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr desktop);
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool CreateProcessW(string exe, StringBuilder args, IntPtr owner, IntPtr sec, bool inherit, uint flags, IntPtr env, string cwd, ref StartupInfo info, out Child pi);
    [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr handle,uint timeout);
    [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr handle,out int code);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);

    public static int Run(string path,string name)
    {
        IntPtr desktop = CreateDesktopW(name,IntPtr.Zero,IntPtr.Zero,0,0x01ff,IntPtr.Zero);
        if(desktop == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error());
        try
        {
            Child child;
            var info=new StartupInfo { cb=Marshal.SizeOf(typeof(StartupInfo)), desktop=name };
            var command = new StringBuilder("\""+path+"\" --isolated "+name);
            if (!CreateProcessW(path,command,IntPtr.Zero,IntPtr.Zero,false,0x08000000,IntPtr.Zero,Path.GetDirectoryName(path),ref info,out child))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            try
            {
                if (WaitForSingleObject(child.process,90000)!=0) throw new TimeoutException("WPF test did not finish.");
                int status;
                if (!GetExitCodeProcess(child.process,out status)) throw new Win32Exception(Marshal.GetLastWin32Error());
                return status;
            }
            finally { CloseHandle(child.thread); CloseHandle(child.process); }
        }
        finally { CloseDesktop(desktop); }
    }
}
"@
}
$name="ToneDeckQA"+[Guid]::NewGuid().ToString('N')
$run=[ToneDeckDesktopTest]::Run($target,$name)
$log=Join-Path (Split-Path -LiteralPath $target) "windows-$name.txt"
if(-not (Test-Path -LiteralPath $log)){throw "The isolated check produced no log (exit $run)"}
Copy-Item -LiteralPath $log -Destination (Join-Path (Split-Path -LiteralPath $target) 'windows.txt')
Get-Content -LiteralPath $log -Encoding UTF8
Remove-Item -LiteralPath $log
if($run -ne 0){throw "Isolated WPF test failed ($run)"}

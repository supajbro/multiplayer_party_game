param(
    [Parameter(Mandatory=$true)][string]$Output,
    [int]$Width=1920,
    [int]$Height=1080,
    [string]$Player=(Join-Path $env:TEMP 'CouchGuysAITeammatesDebugValidation/Build/RuntimeCapture/RuntimeCaptureValidation.exe')
)
$ErrorActionPreference='Stop'
$captureOutput=[IO.Path]::GetFullPath($Output)
New-Item -ItemType Directory -Path $captureOutput -Force | Out-Null
# A private, never-activated desktop lets Windows render a real swapchain without displaying
# a game window on the user's desktop. This does not open/control an interactive Unity Editor.
Add-Type -TypeDefinition @'
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
public static class IsolatedCapturePlayer {
    [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)] struct STARTUPINFO {
        public int cb; public string reserved, desktop, title;
        public uint x,y,width,height,xChars,yChars,fill,flags;
        public short show, reservedBytes; public IntPtr reservedData,input,output,error;
    }
    [StructLayout(LayoutKind.Sequential)] struct PROCESS_INFORMATION { public IntPtr process,thread; public uint processId,threadId; }
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr CreateDesktop(string name,IntPtr device,IntPtr mode,uint flags,uint access,IntPtr security);
    [DllImport("user32.dll",SetLastError=true)] static extern bool CloseDesktop(IntPtr desktop);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool CreateProcess(string application,StringBuilder command,IntPtr processSecurity,IntPtr threadSecurity,bool inherit,uint flags,IntPtr environment,string directory,ref STARTUPINFO startup,out PROCESS_INFORMATION process);
    [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr handle,uint milliseconds);
    [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr handle,out uint exitCode);
    [DllImport("kernel32.dll")] static extern bool TerminateProcess(IntPtr handle,uint exitCode);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    public static int Run(string executable,string arguments) {
        string name="CouchGuysCapture-"+Guid.NewGuid().ToString("N");
        IntPtr desktop=CreateDesktop(name,IntPtr.Zero,IntPtr.Zero,0,0x000F01FF,IntPtr.Zero);
        if(desktop==IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error());
        PROCESS_INFORMATION process=default(PROCESS_INFORMATION);
        try {
            var startup=new STARTUPINFO { cb=Marshal.SizeOf(typeof(STARTUPINFO)),desktop="winsta0\\"+name };
            var command=new StringBuilder("\""+executable+"\" "+arguments);
            if(!CreateProcess(executable,command,IntPtr.Zero,IntPtr.Zero,false,0,IntPtr.Zero,System.IO.Path.GetDirectoryName(executable),ref startup,out process)) throw new Win32Exception(Marshal.GetLastWin32Error());
            Console.WriteLine("Isolated automated player PID: "+process.processId);
            if(WaitForSingleObject(process.process,60000)!=0) { TerminateProcess(process.process,2); throw new TimeoutException("Automated player did not finish within 60 seconds."); }
            uint exitCode; GetExitCodeProcess(process.process,out exitCode); return (int)exitCode;
        } finally {
            if(process.thread!=IntPtr.Zero) CloseHandle(process.thread);
            if(process.process!=IntPtr.Zero) CloseHandle(process.process);
            CloseDesktop(desktop);
        }
    }
}
'@
$captureArgs="-force-d3d11 -screen-fullscreen 0 -screen-width $Width -screen-height $Height --wheelie-validation --output `"$captureOutput`" -logFile `"$captureOutput/Player.log`""
$captureResult=[IsolatedCapturePlayer]::Run([IO.Path]::GetFullPath($Player),$captureArgs)
Get-Content -LiteralPath (Join-Path $captureOutput 'Results.txt') -ErrorAction SilentlyContinue
if($captureResult -ne 0) { throw "Automated release player exited with $captureResult" }

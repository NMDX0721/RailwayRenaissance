param(
    [Parameter(Mandatory)][int]$Handle,
    [Parameter(Mandatory)][int]$ExpectedProcessId,
    [Parameter(Mandatory)][string]$ExpectedTitle,
    [Parameter(Mandatory)][int]$X,
    [Parameter(Mandatory)][int]$Y,
    [string]$CaptureName
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class SuiyueDialogInput {
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [StructLayout(LayoutKind.Sequential)] public struct Rect { public int L,T,R,B; }
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h,out Rect r);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h,out uint p);
    [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] public static extern bool AttachThreadInput(uint a,uint b,bool attach);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x,int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags,uint x,uint y,uint data,UIntPtr extra);
}
'@
[void][SuiyueDialogInput]::SetProcessDPIAware()
$h = [intptr]$Handle
$target = [System.Windows.Automation.AutomationElement]::FromHandle($h)
if ($null -eq $target -or $target.Current.Name -ne $ExpectedTitle) {
    throw "Unexpected dialog title: $($target.Current.Name)"
}
[uint32]$pidTarget = 0
$threadTarget = [SuiyueDialogInput]::GetWindowThreadProcessId($h,[ref]$pidTarget)
if ($pidTarget -ne $target.Current.ProcessId -or $pidTarget -ne $ExpectedProcessId) {
    throw "Unexpected Cubism process: $pidTarget"
}
$rect = [SuiyueDialogInput+Rect]::new()
[void][SuiyueDialogInput]::GetWindowRect($h,[ref]$rect)
if ($X -lt 0 -or $Y -lt 0 -or $X -ge ($rect.R-$rect.L) -or $Y -ge ($rect.B-$rect.T)) {
    throw 'Click outside target dialog'
}
$old = [SuiyueDialogInput]::GetForegroundWindow()
[uint32]$oldPid = 0
$threadOld = [SuiyueDialogInput]::GetWindowThreadProcessId($old,[ref]$oldPid)
$threadSelf = [SuiyueDialogInput]::GetCurrentThreadId()
[void][SuiyueDialogInput]::AttachThreadInput($threadSelf,$threadOld,$true)
[void][SuiyueDialogInput]::AttachThreadInput($threadOld,$threadTarget,$true)
try { [void][SuiyueDialogInput]::SetForegroundWindow($h) }
finally {
    [void][SuiyueDialogInput]::AttachThreadInput($threadOld,$threadTarget,$false)
    [void][SuiyueDialogInput]::AttachThreadInput($threadSelf,$threadOld,$false)
}
Start-Sleep -Milliseconds 100
[uint32]$foregroundPid = 0
[void][SuiyueDialogInput]::GetWindowThreadProcessId(
    [SuiyueDialogInput]::GetForegroundWindow(),[ref]$foregroundPid)
if ($foregroundPid -ne $pidTarget) { throw "Cubism dialog lost foreground: $foregroundPid" }
[void][SuiyueDialogInput]::SetCursorPos($rect.L+$X,$rect.T+$Y)
[SuiyueDialogInput]::mouse_event(2,0,0,0,[uintptr]::Zero)
[SuiyueDialogInput]::mouse_event(4,0,0,0,[uintptr]::Zero)
if ($CaptureName) {
    Start-Sleep -Milliseconds 200
    Add-Type -AssemblyName System.Drawing
    $bitmap = [System.Drawing.Bitmap]::new($rect.R-$rect.L,$rect.B-$rect.T)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    try {
        $graphics.CopyFromScreen($rect.L,$rect.T,0,0,$bitmap.Size)
        $bitmap.Save((Join-Path $PSScriptRoot $CaptureName),[System.Drawing.Imaging.ImageFormat]::Png)
    } finally { $graphics.Dispose(); $bitmap.Dispose() }
}
"CUBISM_DIALOG_CLICKED title=$ExpectedTitle x=$X y=$Y"

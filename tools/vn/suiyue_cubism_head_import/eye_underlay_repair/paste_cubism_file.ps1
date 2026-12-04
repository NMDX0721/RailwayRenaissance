param(
    [Parameter(Mandatory)][int]$Handle,
    [Parameter(Mandatory)][int]$ExpectedProcessId,
    [Parameter(Mandatory)][string]$Path
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName System.Windows.Forms
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class SuiyueFileDialog {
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
[void][SuiyueFileDialog]::SetProcessDPIAware()
if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) { throw "File does not exist: $Path" }
$h = [intptr]$Handle
$window = [System.Windows.Automation.AutomationElement]::FromHandle($h)
if (($window.Current.Name -ne '打开' -and $window.Current.Name -notlike 'Live2D Cubism Editor*') -or
    $window.Current.ProcessId -ne $ExpectedProcessId) {
    throw 'Unexpected file dialog'
}
$mainWindowDialog = $window.Current.Name -like 'Live2D Cubism Editor*'
[uint32]$targetPid = 0
$targetThread = [SuiyueFileDialog]::GetWindowThreadProcessId($h,[ref]$targetPid)
if ($targetPid -ne $ExpectedProcessId) { throw 'Dialog process changed' }
$oldWindow = [SuiyueFileDialog]::GetForegroundWindow()
[uint32]$oldPid = 0
$oldThread = [SuiyueFileDialog]::GetWindowThreadProcessId($oldWindow,[ref]$oldPid)
$selfThread = [SuiyueFileDialog]::GetCurrentThreadId()
$clipboard = [System.Windows.Forms.Clipboard]::GetDataObject()
try {
    [System.Windows.Forms.Clipboard]::SetText((Resolve-Path -LiteralPath $Path).Path)
    [void][SuiyueFileDialog]::AttachThreadInput($selfThread,$oldThread,$true)
    [void][SuiyueFileDialog]::AttachThreadInput($oldThread,$targetThread,$true)
    try { [void][SuiyueFileDialog]::SetForegroundWindow($h) }
    finally {
        [void][SuiyueFileDialog]::AttachThreadInput($oldThread,$targetThread,$false)
        [void][SuiyueFileDialog]::AttachThreadInput($selfThread,$oldThread,$false)
    }
    Start-Sleep -Milliseconds 100
    [uint32]$foregroundPid = 0
    [void][SuiyueFileDialog]::GetWindowThreadProcessId(
        [SuiyueFileDialog]::GetForegroundWindow(),[ref]$foregroundPid)
    if ($foregroundPid -ne $ExpectedProcessId) { throw 'File dialog lost foreground' }
    $rect = [SuiyueFileDialog+Rect]::new()
    [void][SuiyueFileDialog]::GetWindowRect($h,[ref]$rect)
    if (($rect.R-$rect.L) -lt 1000 -or ($rect.B-$rect.T) -lt 650) {
        throw 'Unexpected file dialog size'
    }
    [void][SuiyueFileDialog]::SetCursorPos(
        $rect.L+$(if ($mainWindowDialog) {1200} else {440}),
        $rect.T+$(if ($mainWindowDialog) {984} else {531}))
    [SuiyueFileDialog]::mouse_event(2,0,0,0,[uintptr]::Zero)
    [SuiyueFileDialog]::mouse_event(4,0,0,0,[uintptr]::Zero)
    [System.Windows.Forms.SendKeys]::SendWait('^a')
    [System.Windows.Forms.SendKeys]::SendWait('^v')
    Start-Sleep -Milliseconds 200
    'CUBISM_FILE_PATH_PASTED'
} finally {
    if ($clipboard) { [System.Windows.Forms.Clipboard]::SetDataObject($clipboard,$true) }
    else { [System.Windows.Forms.Clipboard]::Clear() }
}

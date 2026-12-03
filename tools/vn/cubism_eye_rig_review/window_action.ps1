param(
    [ValidateSet('Capture','Activate','Keys','Click','RightClick','Hover','Scroll','Drag')][string]$Action = 'Capture',
    [string]$Keys,
    [int]$X,
    [int]$Y,
    [int]$EndX,
    [int]$EndY,
    [switch]$ShiftClick,
    [int]$Delta = 480,
    [string]$OutputName = 'current.png'
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.Windows.Forms
Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices;
public static class CubismDesktop {
 [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr w);
 [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr w,out uint pid);
 [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
 [DllImport("user32.dll")] public static extern bool AttachThreadInput(uint source,uint target,bool attach);
 [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr w,int command);
 [DllImport("user32.dll")] public static extern bool BringWindowToTop(IntPtr w);
 [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr w,out R r);
 [DllImport("user32.dll")] public static extern bool SetCursorPos(int x,int y);
 [DllImport("user32.dll")] public static extern void mouse_event(uint flags,uint x,uint y,uint data,UIntPtr extra);
 [DllImport("user32.dll")] public static extern void keybd_event(byte key,byte scan,uint flags,UIntPtr extra);
 [StructLayout(LayoutKind.Sequential)] public struct R{public int L,T,Ri,B;}
}
'@
$root = [System.Windows.Automation.AutomationElement]::RootElement
$windows = $root.FindAll([System.Windows.Automation.TreeScope]::Children,[System.Windows.Automation.Condition]::TrueCondition)
$editor = $null
foreach($window in $windows){
    if($window.Current.Name -like 'Live2D Cubism Editor*' -and $window.Current.Name -match 'FREE'){
        $editor = $window
        break
    }
}
if($null -eq $editor){throw 'A manually started Cubism FREE window is required'}
$handle = [intptr]$editor.Current.NativeWindowHandle
$oldForeground = [CubismDesktop]::GetForegroundWindow()
[uint32]$oldPid = 0
[uint32]$targetPid = 0
$oldThread = [CubismDesktop]::GetWindowThreadProcessId($oldForeground,[ref]$oldPid)
$targetThread = [CubismDesktop]::GetWindowThreadProcessId($handle,[ref]$targetPid)
$callerThread = [CubismDesktop]::GetCurrentThreadId()
if($targetPid -ne $editor.Current.ProcessId){throw 'Cubism window ownership changed'}
[void][CubismDesktop]::ShowWindowAsync($handle,3)
[void][CubismDesktop]::AttachThreadInput($callerThread,$oldThread,$true)
[void][CubismDesktop]::AttachThreadInput($oldThread,$targetThread,$true)
try{
    [void][CubismDesktop]::BringWindowToTop($handle)
    [void][CubismDesktop]::SetForegroundWindow($handle)
}finally{
    [void][CubismDesktop]::AttachThreadInput($oldThread,$targetThread,$false)
    [void][CubismDesktop]::AttachThreadInput($callerThread,$oldThread,$false)
}
$bounds = [CubismDesktop+R]::new()
[void][CubismDesktop]::GetWindowRect($handle,[ref]$bounds)
if($Action -eq 'Activate'){
    [void][CubismDesktop]::SetCursorPos($bounds.L+600,$bounds.T+20)
    [CubismDesktop]::mouse_event(2,0,0,0,[uintptr]::Zero)
    [CubismDesktop]::mouse_event(4,0,0,0,[uintptr]::Zero)
}
Start-Sleep -Milliseconds 50
[uint32]$foregroundPid = 0
[void][CubismDesktop]::GetWindowThreadProcessId([CubismDesktop]::GetForegroundWindow(),[ref]$foregroundPid)
if($foregroundPid -ne $editor.Current.ProcessId){throw "Cubism is not foreground (foreground PID $foregroundPid, editor PID $($editor.Current.ProcessId)); refusing to send input"}
if($Action -eq 'Keys'){
    if([string]::IsNullOrEmpty($Keys)){throw 'Keys argument is required'}
    if($PSBoundParameters.ContainsKey('X') -and $PSBoundParameters.ContainsKey('Y')){
        if($X -lt 0 -or $Y -lt 0 -or $X -ge ($bounds.Ri-$bounds.L) -or $Y -ge ($bounds.B-$bounds.T)){
            throw 'Focus point is outside the inspected editor window'
        }
        [void][CubismDesktop]::SetCursorPos($bounds.L+$X,$bounds.T+$Y)
        [CubismDesktop]::mouse_event(2,0,0,0,[uintptr]::Zero)
        [CubismDesktop]::mouse_event(4,0,0,0,[uintptr]::Zero)
        Start-Sleep -Milliseconds 175
        [void][CubismDesktop]::GetWindowThreadProcessId([CubismDesktop]::GetForegroundWindow(),[ref]$foregroundPid)
        if($foregroundPid -ne $targetPid){throw 'Focus point activated a different process'}
    }
    [System.Windows.Forms.SendKeys]::SendWait($Keys)
}
if($Action -eq 'Click' -or $Action -eq 'RightClick' -or $Action -eq 'Hover' -or $Action -eq 'Scroll' -or $Action -eq 'Drag'){
    if($X -lt 0 -or $Y -lt 0 -or $X -ge ($bounds.Ri-$bounds.L) -or $Y -ge ($bounds.B-$bounds.T)){
        throw 'Click is outside the inspected editor window'
    }
    [void][CubismDesktop]::SetCursorPos($bounds.L+$X,$bounds.T+$Y)
    if($Action -eq 'Drag'){
        if($EndX -lt 0 -or $EndY -lt 0 -or $EndX -ge ($bounds.Ri-$bounds.L) -or $EndY -ge ($bounds.B-$bounds.T)){throw 'Drag endpoint is outside the inspected editor window'}
        [CubismDesktop]::mouse_event(2,0,0,0,[uintptr]::Zero)
        Start-Sleep -Milliseconds 150
        [void][CubismDesktop]::SetCursorPos($bounds.L+$EndX,$bounds.T+$EndY)
        Start-Sleep -Milliseconds 150
        [CubismDesktop]::mouse_event(4,0,0,0,[uintptr]::Zero)
    }
    if($Action -eq 'Click'){
        if($ShiftClick){ [CubismDesktop]::keybd_event(0x10,0,0,[uintptr]::Zero) }
        try {
            [CubismDesktop]::mouse_event(2,0,0,0,[uintptr]::Zero)
            [CubismDesktop]::mouse_event(4,0,0,0,[uintptr]::Zero)
        } finally {
            if($ShiftClick){ [CubismDesktop]::keybd_event(0x10,0,2,[uintptr]::Zero) }
        }
    }
    if($Action -eq 'RightClick'){
        [CubismDesktop]::mouse_event(8,0,0,0,[uintptr]::Zero)
        [CubismDesktop]::mouse_event(16,0,0,0,[uintptr]::Zero)
    }
    if($Action -eq 'Scroll'){
        if([Math]::Abs($Delta) -gt 1200){throw 'Scroll magnitude is too large'}
        $wheelData = [BitConverter]::ToUInt32([BitConverter]::GetBytes([int32]$Delta),0)
        [CubismDesktop]::mouse_event(0x800,0,0,$wheelData,[uintptr]::Zero)
    }
}
Start-Sleep -Milliseconds $(if($Action -eq 'Hover'){1100}else{300})
$image = [System.Drawing.Bitmap]::new($bounds.Ri-$bounds.L,$bounds.B-$bounds.T)
$graphics = [System.Drawing.Graphics]::FromImage($image)
try{
    $graphics.CopyFromScreen($bounds.L,$bounds.T,0,0,$image.Size)
    $image.Save((Join-Path $PSScriptRoot $OutputName),[System.Drawing.Imaging.ImageFormat]::Png)
}finally{
    $graphics.Dispose()
    $image.Dispose()
}
Write-Output "CUBISM_DESKTOP action=$Action title=$($editor.Current.Name) output=$OutputName"

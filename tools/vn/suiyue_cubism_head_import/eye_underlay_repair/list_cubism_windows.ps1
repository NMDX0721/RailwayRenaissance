param([Parameter(Mandatory)][int]$ExpectedProcessId)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient
$root = [System.Windows.Automation.AutomationElement]::RootElement
$windows = $root.FindAll([System.Windows.Automation.TreeScope]::Children,
    [System.Windows.Automation.Condition]::TrueCondition)
foreach ($window in $windows) {
    if ($ExpectedProcessId -ne 0 -and $window.Current.ProcessId -ne $ExpectedProcessId) { continue }
    $rect = $window.Current.BoundingRectangle
    [pscustomobject]@{
        Handle = $window.Current.NativeWindowHandle
        ProcessId = $window.Current.ProcessId
        Name = $window.Current.Name
        Left = [int]$rect.Left
        Top = [int]$rect.Top
        Width = [int]$rect.Width
        Height = [int]$rect.Height
    }
}

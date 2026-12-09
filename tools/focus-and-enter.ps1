param([string]$TargetName, [switch]$Enter)
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
[Console]::OutputEncoding = [Text.Encoding]::UTF8

$root = [Windows.Automation.AutomationElement]::RootElement
$winCond = New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::Window)
$wins = $root.FindAll([Windows.Automation.TreeScope]::Children, $winCond)
$win = $null
foreach ($w in $wins) { if ($w.Current.Name -match 'Discuz') { $win = $w } }
if ($null -eq $win) { Write-Host 'WINDOW NOT FOUND'; exit 1 }

$all = $win.FindAll([Windows.Automation.TreeScope]::Descendants, [Windows.Automation.Condition]::TrueCondition)
$el = $null
foreach ($e in $all) {
    if ($e.Current.Name -eq $TargetName) { $el = $e; break }
}
if ($null -eq $el) { Write-Host ('NOT FOUND: ' + $TargetName); exit 1 }

try {
    $el.SetFocus()
    Write-Host ('FOCUSED: ' + $TargetName)
}
catch {
    Write-Host ('SETFOCUS FAILED: ' + $_.Exception.Message)
    exit 1
}

if ($Enter) {
    Start-Sleep -Milliseconds 300
    $ws = New-Object -ComObject WScript.Shell
    [void]$ws.AppActivate('Discuz 论坛助手')
    Start-Sleep -Milliseconds 200
    $ws.SendKeys('{ENTER}')
    Write-Host 'sent ENTER'
}

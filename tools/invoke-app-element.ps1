param([string]$TargetName, [string]$TargetType = 'Button')
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
[Console]::OutputEncoding = [Text.Encoding]::UTF8

$root = [Windows.Automation.AutomationElement]::RootElement
$winCond = New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::Window)
$wins = $root.FindAll([Windows.Automation.TreeScope]::Children, $winCond)
$win = $null
foreach ($w in $wins) { if ($w.Current.Name -match 'Discuz') { $win = $w } }
if ($null -eq $win) { Write-Host 'WINDOW NOT FOUND'; exit 1 }

$cond = New-Object Windows.Automation.AndCondition(
    (New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::NameProperty, $TargetName)),
    (New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::$TargetType))
)
$el = $win.FindFirst([Windows.Automation.TreeScope]::Descendants, $cond)
if ($null -eq $el) { Write-Host 'ELEMENT NOT FOUND: ' + $TargetName; exit 1 }

if ($TargetType -eq 'ListItem') {
    # ListView 的 ItemClick：用 SelectionItemPattern Select 触发不了，用 Legacy Invoke 尝试
    $inv = $null
    foreach ($p in $el.GetSupportedPatterns()) {
        if ($p.ProgrammaticName -match 'Invoke') { $inv = $el.GetCurrentPattern($p) }
    }
    if ($null -ne $inv) { $inv.Invoke(); Write-Host ('INVOKED(item): ' + $TargetName) }
    else { Write-Host 'NO INVOKE PATTERN on item'; exit 1 }
} else {
    ($el.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern)).Invoke()
    Write-Host ('INVOKED: ' + $TargetName)
}

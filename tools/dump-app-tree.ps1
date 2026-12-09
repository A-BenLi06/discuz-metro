Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
[Console]::OutputEncoding = [Text.Encoding]::UTF8

$root = [Windows.Automation.AutomationElement]::RootElement
$cond = New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::NameProperty, 'Discuz 论坛助手')
$win = $root.FindFirst([Windows.Automation.TreeScope]::Children, $cond)
if ($null -eq $win) {
    # 模糊找
    $winCond = New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::Window)
    $wins = $root.FindAll([Windows.Automation.TreeScope]::Children, $winCond)
    foreach ($w in $wins) { if ($w.Current.Name -match 'Discuz|论坛') { $win = $w } }
}
if ($null -eq $win) { Write-Host 'WINDOW NOT FOUND'; exit 1 }
Write-Host ('WINDOW: ' + $win.Current.Name)

$all = $win.FindAll([Windows.Automation.TreeScope]::Descendants, [Windows.Automation.Condition]::TrueCondition)
Write-Host ('elements: ' + $all.Count)
foreach ($e in $all) {
    $ct = $e.Current.ControlType.ProgrammaticName
    $nm = $e.Current.Name
    if ($ct -match 'ListItem|Button|Hyperlink|Text' -and $nm) {
        $pats = ($e.GetSupportedPatterns() | ForEach-Object { $_.ProgrammaticName.Replace('PatternInformation','') }) -join ','
        Write-Host ("[$ct] '$nm' {$pats}")
    }
}

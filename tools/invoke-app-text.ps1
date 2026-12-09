param([string]$TargetName)
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
[Console]::OutputEncoding = [Text.Encoding]::UTF8

$root = [Windows.Automation.AutomationElement]::RootElement
$winCond = New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::Window)
$wins = $root.FindAll([Windows.Automation.TreeScope]::Children, $winCond)
$win = $null
foreach ($w in $wins) { if ($w.Current.Name -match 'Discuz') { $win = $w } }
if ($null -eq $win) { Write-Host 'WINDOW NOT FOUND'; exit 1 }

# 找名字匹配的任意元素（优先可 Invoke 的）
$all = $win.FindAll([Windows.Automation.TreeScope]::Descendants, [Windows.Automation.Condition]::TrueCondition)
$el = $null
foreach ($e in $all) {
    if ($e.Current.Name -eq $TargetName) {
        $pats = ($e.GetSupportedPatterns() | ForEach-Object { $_.ProgrammaticName })
        if ($pats -match 'InvokePattern$') { $el = $e; break }
        if ($null -eq $el) { $el = $e }
    }
}
if ($null -eq $el) { Write-Host ('NOT FOUND: ' + $TargetName); exit 1 }

$cur = $el
while ($null -ne $cur) {
    $pats = ($cur.GetSupportedPatterns() | ForEach-Object { $_.ProgrammaticName })
    if ($pats -match 'InvokePattern$') {
        ($cur.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern)).Invoke()
        Write-Host ('INVOKED: [' + $cur.Current.ControlType.ProgrammaticName + '] ' + $cur.Current.Name)
        exit 0
    }
    $cur = [Windows.Automation.TreeWalker]::RawViewWalker.GetParent($cur)
}
Write-Host 'NO INVOKABLE ANCESTOR'
exit 1

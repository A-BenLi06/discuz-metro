Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes

$root = [Windows.Automation.AutomationElement]::RootElement
$cond = New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::Window)
$windows = $root.FindAll([Windows.Automation.TreeScope]::Children, $cond)
foreach ($w in $windows) {
    if ($w.Current.Name -match '安全|警报') {
        Write-Host ('WINDOW: ' + $w.Current.Name)
        $all = $w.FindAll([Windows.Automation.TreeScope]::Descendants, [Windows.Automation.Condition]::TrueCondition)
        foreach ($e in $all) {
            $ct = $e.Current.ControlType.ProgrammaticName
            $nm = $e.Current.Name
            if ($nm -and ($ct -like '*Button*' -or $ct -like '*Hyperlink*')) {
                $patterns = ($e.GetSupportedPatterns() | ForEach-Object { $_.ProgrammaticName }) -join ','
                Write-Host ("  [$ct] '$nm' patterns=[$patterns]")
            }
        }
    }
}

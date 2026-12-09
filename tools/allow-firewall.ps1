Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes

$root = [Windows.Automation.AutomationElement]::RootElement

# 找安全警报窗口（模糊匹配标题）
$cond = New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::Window)
$windows = $root.FindAll([Windows.Automation.TreeScope]::Children, $cond)
foreach ($w in $windows) {
    $name = $w.Current.Name
    if ($name -match '安全|警报|firewall|Firewall') {
        Write-Host ('Found window: ' + $name)
        $btnCond = New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::NameProperty, '允许访问(A)')
        $btn = $w.FindFirst([Windows.Automation.TreeScope]::Descendants, $btnCond)
        if ($null -eq $btn) {
            # 遍历所有按钮，点包含“允许”的
            $btns = $w.FindAll([Windows.Automation.TreeScope]::Descendants, (New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::Button)))
            foreach ($b in $btns) {
                Write-Host ('  button: ' + $b.Current.Name)
                if ($b.Current.Name -match '允许') {
                    $btn = $b
                }
            }
        }
        if ($null -ne $btn) {
            ($btn.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern)).Invoke()
            Write-Host 'Clicked 允许访问.'
        }
        break
    }
}

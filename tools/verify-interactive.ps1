# 交互式验证一键脚本（解锁后运行）
# 依次完成：数据源就绪 → 灌缓存 → 激活应用进板块页 → 触发语义缩放截图 →
#           Win+I 打开设置魅力栏 → 调出“关于”SettingsFlyout 截图
# 产物：build\verify-boards.png / build\verify-zoom.png / build\verify-flyout.png
param(
    [string]$Cloudflared = (Join-Path $PSScriptRoot '..\build\cloudflared.exe'),
    [string]$MockJs = (Join-Path $PSScriptRoot 'mock-discuz-api.js')
)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8
$root = Split-Path -Parent $PSScriptRoot
$utf8 = New-Object System.Text.UTF8Encoding($false)

Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type -AssemblyName System.Drawing

$sig = @'
using System;
using System.Runtime.InteropServices;
public static class K {
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
  [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
}
'@
Add-Type -TypeDefinition $sig

function Save-Shot([string]$path) {
    $b = New-Object System.Drawing.Rectangle(0, 0, 1920, 1200)
    $bmp = New-Object System.Drawing.Bitmap($b.Width, $b.Height)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($b.Location, [System.Drawing.Point]::Empty, $b.Size)
    $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $bmp.Dispose()
    Write-Host ("shot: " + $path)
}

# 0) 屏幕捕获自检（锁屏时会失败）
try {
    $test = New-Object System.Drawing.Bitmap(64, 64)
    $tg = [System.Drawing.Graphics]::FromImage($test)
    $tg.CopyFromScreen(0, 0, 0, 0, (New-Object System.Drawing.Size(64, 64)))
    $tg.Dispose(); $test.Dispose()
    Write-Host '屏幕捕获自检通过。'
}
catch {
    throw '屏幕捕获失败——工作站可能处于锁屏状态。请先解锁再运行本脚本。'
}

# 1) 数据源
Stop-Process -Name node -Force -ErrorAction SilentlyContinue
Stop-Process -Name cloudflared -Force -ErrorAction SilentlyContinue
Start-Process -FilePath 'node' -ArgumentList ($MockJs, '8099') -WindowStyle Hidden
Start-Process -FilePath $Cloudflared -ArgumentList 'tunnel', '--url', 'http://localhost:8099', '--no-autoupdate' -WindowStyle Hidden
Start-Sleep -Seconds 14
$cfLog = Join-Path $root 'build\cf.log'
$cfNew = Join-Path $root 'build\cf-verify.log'
if (Test-Path $cfNew) { Move-Item $cfNew $cfLog -Force }
$match = Select-String -Path $cfLog -Pattern 'https://[a-z0-9-]+\.trycloudflare\.com' | Select-Object -First 1
$tunnel = $match.Matches[0].Value
Write-Host ('tunnel: ' + $tunnel)
$r = Invoke-WebRequest -Uri ($tunnel + '/api/mobile/index.php?version=4&module=forumindex') -UseBasicParsing -TimeoutSec 20
$json = $r.Content | ConvertFrom-Json

# 2) 灌数据 + 重注册 + 启动
$pkg = "$env:LOCALAPPDATA\Packages\DiscuzAssistantMetro_9szdjfnt2pbwm\LocalState"
New-Item -ItemType Directory -Force -Path $pkg | Out-Null
$now = [int][double]::Parse((Get-Date -UFormat %s))
$sites = @(@{ id = 'http://127.0.0.1:8099'; name = '模拟论坛'; baseUrl = 'http://127.0.0.1:8099'; colorIndex = 0; isBuiltIn = $false; addedAt = "$now" })
[System.IO.File]::WriteAllText((Join-Path $pkg 'forums.json'), (ConvertTo-Json $sites -Depth 6 -Compress), $utf8)
$cache = [pscustomobject]@{ ts = [DateTime]::UtcNow.Ticks; vars = $json.Variables }
[System.IO.File]::WriteAllText((Join-Path $pkg 'fi_127.0.0.1.json'), (ConvertTo-Json $cache -Depth 10 -Compress), $utf8)

Stop-Process -Name DiscuzAssistant.Windows -Force -ErrorAction SilentlyContinue
Start-Sleep -Seconds 1
Add-AppxPackage -Register (Join-Path $root 'src\DiscuzAssistant.Windows\bin\AnyCPU\Release\AppxManifest.xml') -ErrorAction SilentlyContinue

$pfn = (Get-AppxPackage -Name '*DiscuzAssistant*').PackageFamilyName
Start-Process ("shell:AppsFolder\$pfn!App")
Start-Sleep -Seconds 6

# 3) 最大化 + 进板块页
$rootAe = [Windows.Automation.AutomationElement]::RootElement
$winCond = New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::Window)
$wins = $rootAe.FindAll([Windows.Automation.TreeScope]::Children, $winCond)
$win = $null
foreach ($w in $wins) { if ($w.Current.Name -match 'Discuz') { $win = $w } }
if ($win) { [K]::ShowWindow([IntPtr]$win.Current.NativeWindowHandle, 3) | Out-Null }
Start-Sleep -Seconds 2

$all = $win.FindAll([Windows.Automation.TreeScope]::Descendants, [Windows.Automation.Condition]::TrueCondition)
$header = $null
foreach ($e in $all) { if ($e.Current.Name -eq '模拟论坛') { $pats = ($e.GetSupportedPatterns() | ForEach-Object ProgrammaticName); if ($pats -match 'Invoke') { $header = $e } } }
($header.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern)).Invoke()
Start-Sleep -Seconds 5
Save-Shot (Join-Path $root 'build\verify-boards.png')

# 4) 聚焦列表项 → Ctrl+数字小键盘减号 → 语义缩放截图
$all = $win.FindAll([Windows.Automation.TreeScope]::Descendants, [Windows.Automation.Condition]::TrueCondition)
$row = $null
foreach ($e in $all) { if ($e.Current.Name -match '公告板') { $el = $e; $row = $e } }
$cur = $row
while ($cur -and $cur.Current.ControlType.ProgrammaticName -notmatch 'ListItem') { $cur = [Windows.Automation.TreeWalker]::RawViewWalker.GetParent($cur) }
$cur.SetFocus()
Start-Sleep -Milliseconds 400
[K]::SetForegroundWindow([IntPtr]$win.Current.NativeWindowHandle) | Out-Null
[K]::keybd_event(0x11, 0, 0, [UIntPtr]::Zero)              # Ctrl down
[K]::keybd_event(0x6D, 0, 0, [UIntPtr]::Zero)              # NumMinus down
[K]::keybd_event(0x6D, 0, 2, [UIntPtr]::Zero)              # NumMinus up
[K]::keybd_event(0x11, 0, 2, [UIntPtr]::Zero)              # Ctrl up
Start-Sleep -Seconds 2
Save-Shot (Join-Path $root 'build\verify-zoom.png')

# 5) Win+I → 设置魅力栏 → 调出“关于”
[K]::keybd_event(0x5B, 0, 0, [UIntPtr]::Zero)              # LWin down
[K]::keybd_event(0x49, 0, 0, [UIntPtr]::Zero)              # I down
[K]::keybd_event(0x49, 0, 2, [UIntPtr]::Zero)              # I up
[K]::keybd_event(0x5B, 0, 2, [UIntPtr]::Zero)              # LWin up
Start-Sleep -Seconds 3
Save-Shot (Join-Path $root 'build\verify-settings-pane.png')

# 在设置窗格中找“关于”并调出
$pane = $null
$deadline = (Get-Date).AddSeconds(10)
while ((Get-Date) -lt $deadline -and -not $pane) {
    Start-Sleep -Milliseconds 500
    $btns = $rootAe.FindAll([Windows.Automation.TreeScope]::Descendants,
        (New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::NameProperty, '关于')))
    foreach ($b in $btns) { $pane = $b }
}
if ($pane) {
    ($pane.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern)).Invoke()
    Start-Sleep -Seconds 3
    Save-Shot (Join-Path $root 'build\verify-flyout.png')
    Write-Host 'AboutFlyout 已调出并截图。'
}
else {
    Write-Host '未找到“关于”按钮（可能需要再按一次 Win+I）。'
}

Write-Host '完成。请查看 build\verify-boards.png / verify-zoom.png / verify-flyout.png'

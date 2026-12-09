# 一键安装：导入签名证书（当前用户 TrustedPeople）+ 安装 Windows 8.1 APPX
# 用法: powershell -ExecutionPolicy Bypass -File tools\install.ps1 [-Phone]
param(
    [switch]$Phone
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

$cer = Join-Path $root 'build\DiscuzAssistant.cer'
if (-not (Test-Path $cer)) {
    $cer = Join-Path $root 'dist\DiscuzAssistant.cer'
}

# 1) 导入证书（避免重复导入）
$imported = Get-ChildItem Cert:\CurrentUser\TrustedPeople | Where-Object { $_.Subject -eq 'CN=DiscuzAssistant' }
if (-not $imported) {
    Import-Certificate -FilePath $cer -CertStoreLocation Cert:\CurrentUser\TrustedPeople | Out-Null
    Write-Host '证书已导入 TrustedPeople。'
}
else {
    Write-Host '证书已存在，跳过导入。'
}

# 2) 安装 APPX
if ($Phone) {
    $appx = Join-Path $root 'src\DiscuzAssistant.WindowsPhone\AppPackages\DiscuzAssistant.WindowsPhone_1.0.0.0_AnyCPU_Test\DiscuzAssistant.WindowsPhone_1.0.0.0_AnyCPU.appx'
}
else {
    $appx = Join-Path $root 'src\DiscuzAssistant.Windows\AppPackages\DiscuzAssistant.Windows_1.0.0.0_AnyCPU_Test\DiscuzAssistant.Windows_1.0.0.0_AnyCPU.appx'
}
if (-not (Test-Path $appx)) {
    throw "找不到 $appx，请先运行 tools\build.ps1"
}

try
{
    Add-AppxPackage -Path $appx -ErrorAction Stop
}
catch
{
    Write-Host ''
    Write-Host ('直接安装失败：' + $_.Exception.Message)
    Write-Host '常见原因与处理：'
    Write-Host '  1) 签名根证书不受信任 —— 以管理员身份运行:'
    Write-Host '       certutil -addstore Root dist\DiscuzAssistant.cer'
    Write-Host '     （或导入当前用户 Root 后重试，会弹一次确认框）'
    Write-Host '  2) 已开启开发者模式 —— 可直接从目录注册（免签名信任）:'
    Write-Host '       Add-AppxPackage -Register "src\DiscuzAssistant.Windows\bin\AnyCPU\Release\AppxManifest.xml"'
    throw
}

Write-Host ''
Write-Host '=== 安装完成 ==='
Get-AppxPackage -Name '*DiscuzAssistant*' | Format-Table Name, Version, InstallLocation -AutoSize
Write-Host '如果系统代理指向 127.0.0.1（Clash/v2rayN 等）导致应用内无法联网，运行 tools\fix-network.ps1 授予回环豁免。'

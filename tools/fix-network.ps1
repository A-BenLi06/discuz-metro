# 网络修复：为应用授予回环豁免（本机代理用户专用）
#
# 适用场景：系统代理指向 127.0.0.1/localhost（Clash、v2rayN 等）。
# Windows 的应用容器网络隔离会阻止应用连接本机回环地址（包括回环代理），
# 表现为应用内所有论坛“无法与服务器建立连接”。
# 本脚本给应用加上回环豁免（等价于 Visual Studio F5 调试时自动做的事），需要管理员确认一次 UAC。
#
# 用法: powershell -ExecutionPolicy Bypass -File tools\fix-network.ps1

$ErrorActionPreference = 'Stop'

$pkg = Get-AppxPackage -Name '*DiscuzAssistant*'
if (-not $pkg) {
    throw '未找到已安装的 Discuz 论坛助手，请先运行 tools\install.ps1'
}
$pfn = $pkg.PackageFamilyName
Write-Host ("正在为 " + $pfn + " 授予回环豁免（请在 UAC 弹窗中点击“是”）…")

Start-Process -FilePath 'CheckNetIsolation.exe' `
    -ArgumentList 'LoopbackExempt', '-a', "-n=$pfn" `
    -Verb RunAs -Wait

Write-Host '完成。如果刚才误点了“否”，重新运行本脚本即可。'
Write-Host '提示：也可以临时关闭系统代理（应用会自动直连），无需豁免。'

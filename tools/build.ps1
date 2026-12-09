# 一键构建：编译整个解决方案 + 签名 APPX
# 用法: powershell -ExecutionPolicy Bypass -File tools\build.ps1
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$msbuild = 'C:\Program Files (x86)\MSBuild\14.0\Bin\MSBuild.exe'
$signtool = "${env:ProgramFiles(x86)}\Windows Kits\10\bin\10.0.26100.0\x64\signtool.exe"
if (-not (Test-Path $signtool)) {
    $signtool = Get-ChildItem 'C:\Program Files (x86)\Windows Kits\10\bin' -Recurse -Filter signtool.exe |
        Where-Object { $_.FullName -like '*x64*' } | Select-Object -First 1 -ExpandProperty FullName
}

# 1) 签名证书（已存在则复用）
$pfx = Join-Path $root 'build\DiscuzAssistant.pfx'
if (-not (Test-Path $pfx)) {
    $cert = New-SelfSignedCertificate -Type Custom -Subject 'CN=DiscuzAssistant' -KeyUsage DigitalSignature `
        -FriendlyName 'DiscuzAssistant' -CertStoreLocation 'Cert:\CurrentUser\My' `
        -TextExtension @('2.5.29.37={text}1.3.6.1.5.5.7.3.3', '2.5.29.19={text}')
    $pwd2 = ConvertTo-SecureString -String 'discuz-assistant' -Force -AsPlainText
    Export-PfxCertificate -Cert $cert -FilePath $pfx -Password $pwd2 | Out-Null
    Export-Certificate -Cert $cert -FilePath (Join-Path $root 'build\DiscuzAssistant.cer') -Type CERT | Out-Null
}

# 2) 编译
& $msbuild (Join-Path $root 'DiscuzAssistant.sln') /nologo /m /v:m /clp:Summary `
    /p:Configuration=Release /p:Platform=AnyCPU `
    /p:AppxPackageSigningEnabled=false /p:AppxBundle=Never
if ($LASTEXITCODE -ne 0) { throw "MSBuild failed: $LASTEXITCODE" }

# 3) 签名 APPX
$winAppx = Join-Path $root 'src\DiscuzAssistant.Windows\AppPackages\DiscuzAssistant.Windows_1.0.0.0_AnyCPU_Test\DiscuzAssistant.Windows_1.0.0.0_AnyCPU.appx'
$phoneAppx = Join-Path $root 'src\DiscuzAssistant.WindowsPhone\AppPackages\DiscuzAssistant.WindowsPhone_1.0.0.0_AnyCPU_Test\DiscuzAssistant.WindowsPhone_1.0.0.0_AnyCPU.appx'
& $signtool sign /fd SHA256 /f $pfx /p 'discuz-assistant' $winAppx
& $signtool sign /fd SHA256 /f $pfx /p 'discuz-assistant' $phoneAppx

# 4) 汇集到 dist\
$dist = Join-Path $root 'dist'
New-Item -ItemType Directory -Force -Path $dist | Out-Null
Copy-Item $winAppx (Join-Path $dist 'DiscuzAssistant.Windows_1.0.0.0_AnyCPU.appx') -Force
Copy-Item $phoneAppx (Join-Path $dist 'DiscuzAssistant.WindowsPhone_1.0.0.0_AnyCPU.appx') -Force
Copy-Item (Join-Path $root 'build\DiscuzAssistant.cer') $dist -Force

Write-Host ''
Write-Host '=== 构建完成 ==='
Get-ChildItem $dist | Format-Table Name, Length -AutoSize
Write-Host '安装: powershell -ExecutionPolicy Bypass -File tools\install.ps1'

#requires -Version 7
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'tests/Forum.ProtocolChecks'
$identity = ([xml](Get-Content -Raw (Join-Path $project Package.appxmanifest))).Package.Identity
$name = 'Forum.ProtocolChecks_{0}_AnyCPU_Debug' -f $identity.Version
$pkg = Join-Path $project "AppPackages/${name}_Test/$name.appx"
$layout = Join-Path $root 'build/protocol-checks'
& "${env:ProgramFiles(x86)}/MSBuild/14.0/Bin/MSBuild.exe" (Join-Path $project Forum.ProtocolChecks.csproj) /nologo /v:m /p:VisualStudioVersion=14.0 /p:Configuration=Debug /p:Platform=AnyCPU /p:AppxPackageSigningEnabled=false /p:AppxBundle=Never
if ($LASTEXITCODE) { throw '协议检查工程编译失败。' }

Get-Process -Name Forum.ProtocolChecks -ErrorAction SilentlyContinue |
    Where-Object Path -eq (Join-Path $layout Forum.ProtocolChecks.exe) | Stop-Process
& "${env:ProgramFiles(x86)}/Windows Kits/8.1/bin/x64/makeappx.exe" unpack /p $pkg /d $layout /o | Out-Null
if ($LASTEXITCODE) { throw '测试包解包失败。' }
Import-Module Appx -UseWindowsPowerShell -WarningAction SilentlyContinue
Add-AppxPackage -Register (Join-Path $layout AppxManifest.xml) -ForceApplicationShutdown
$package = Get-AppxPackage -Name $identity.Name
$report = Join-Path $env:LOCALAPPDATA "Packages/$($package.PackageFamilyName)/LocalState/result.txt"
$started = [datetime]::UtcNow
& (Join-Path $PSScriptRoot activate-app.ps1) ($package.PackageFamilyName + '!App')
do {
    Start-Sleep -Milliseconds 250
    $file = Get-Item -LiteralPath $report -ErrorAction SilentlyContinue
    if ($file -and $file.LastWriteTimeUtc -ge $started) {
        $result = Get-Content -Raw -LiteralPath $report
        $result
        if ($result -match 'FAIL') { throw '协议检查失败。' }
        return
    }
} while ([datetime]::UtcNow -lt $started.AddSeconds(30))
throw '测试应用未在 30 秒内写入新结果。'

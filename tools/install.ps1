#requires -Version 7
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$head = 'DiscuzAssistant.Windows'
$version = ([xml](Get-Content -Raw (Join-Path $root "src/$head/Package.appxmanifest"))).Package.Identity.Version
$appx = Join-Path $root "dist/${head}_${version}_AnyCPU.appx"
Import-Module Appx -UseWindowsPowerShell -WarningAction SilentlyContinue
Add-AppxPackage -Path $appx -ErrorAction Stop

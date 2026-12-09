#requires -Version 7
[CmdletBinding()]
param([string]$SigningThumbprint)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$msbuild = Join-Path ${env:ProgramFiles(x86)} 'MSBuild/14.0/Bin/MSBuild.exe'
$signtool = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits/8.1/bin/x86/signtool.exe'
$dist = New-Item -Type Directory -Force -Path (Join-Path $root dist)

& $msbuild (Join-Path $root DiscuzAssistant.sln) /nologo /m /v:m /clp:Summary /p:Configuration=Release /p:Platform=AnyCPU /p:AppxPackageSigningEnabled=false /p:AppxBundle=Never
if ($LASTEXITCODE) { throw "MSBuild failed ($LASTEXITCODE)" }

$heads = 'DiscuzAssistant.Windows','DiscuzAssistant.WindowsPhone'
foreach ($head in $heads) {
    $project = Join-Path $root "src/$head"
    $identity = ([xml](Get-Content -Raw (Join-Path $project Package.appxmanifest))).Package.Identity
    $name = '{0}_{1}_AnyCPU' -f $head, $identity.Version
    $appx = Join-Path $project "AppPackages/${name}_Test/$name.appx"
    if (-not $cert) {
        $cert = Get-ChildItem Cert:/CurrentUser/My -CodeSigningCert | Where-Object {
            $_.Subject -eq $identity.Publisher -and $_.HasPrivateKey -and $_.NotAfter -gt (Get-Date) -and
            (-not $SigningThumbprint -or $_.Thumbprint -eq $SigningThumbprint)
        } | Sort-Object NotAfter -Descending | Select-Object -First 1
        if (!$cert -and $SigningThumbprint) { throw '未找到指定的有效签名证书。' }
        if (!$cert) {
            $cert = New-SelfSignedCertificate -Type Custom -Subject $identity.Publisher -KeyUsage DigitalSignature `
                -CertStoreLocation Cert:/CurrentUser/My -TextExtension @('2.5.29.37={text}1.3.6.1.5.5.7.3.3','2.5.29.19={text}')
        }
        Export-Certificate -Cert $cert -FilePath (Join-Path $dist.FullName DiscuzAssistant.cer) | Out-Null
    }
    & $signtool sign /fd SHA256 /sha1 $cert.Thumbprint $appx
    if ($LASTEXITCODE) { throw "SignTool failed ($LASTEXITCODE)" }
    Copy-Item -LiteralPath $appx -Destination $dist.FullName -Force
    Get-Item (Join-Path $dist.FullName "$name.appx") | Select-Object Name,Length
}

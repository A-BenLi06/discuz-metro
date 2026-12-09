$ErrorActionPreference = 'Stop'
$p = 'C:\Users\ben_l\Documents\Coding\discuz-metro\DiscuzAssistant.sln'
$lines = [System.Collections.Generic.List[string]]([System.IO.File]::ReadAllLines($p))

$winGuid = '{B7C4D8E1-1234-4A2B-9C3D-5E6F70819A2B}'
$last = -1
for ($i = 0; $i -lt $lines.Count; $i++) {
    if ($lines[$i] -like $winGuid + '.*' -and $lines[$i] -like '*Build.0*') { $last = $i }
}
if ($last -lt 0) { Write-Host 'windows config lines not found'; exit 1 }

$deploy = @(
    $winGuid + '.Debug|AnyCPU.Deploy.0 = Debug|AnyCPU'
    $winGuid + '.Release|AnyCPU.Deploy.0 = Release|AnyCPU'
    $winGuid + '.Debug|ARM.Deploy.0 = Debug|ARM'
    $winGuid + '.Debug|x64.Deploy.0 = Debug|x64'
    $winGuid + '.Debug|x86.Deploy.0 = Debug|x86'
    $winGuid + '.Release|ARM.Deploy.0 = Release|ARM'
    $winGuid + '.Release|x64.Deploy.0 = Release|x64'
    $winGuid + '.Release|x86.Deploy.0 = Release|x86'
)
$lines.InsertRange($last + 1, [string[]]$deploy)
[System.IO.File]::WriteAllLines($p, $lines, (New-Object System.Text.UTF8Encoding($false)))
Write-Host 'deploy flags added to sln'

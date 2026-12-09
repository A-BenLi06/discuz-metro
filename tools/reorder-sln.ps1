$ErrorActionPreference = 'Stop'
$p = 'C:\Users\ben_l\Documents\Coding\discuz-metro\DiscuzAssistant.sln'
$lines = [System.Collections.Generic.List[string]]([System.IO.File]::ReadAllLines($p))

$iShared = -1
for ($i = 0; $i -lt $lines.Count; $i++) {
    if ($lines[$i] -like 'Project("{D954291E*DiscuzAssistant.Shared*') { $iShared = $i; break }
}
if ($iShared -lt 0) { Write-Host 'shared block not found'; exit 1 }

$block = @($lines[$iShared], $lines[$iShared + 1])
$lines.RemoveAt($iShared)
$lines.RemoveAt($iShared)

$iPhone = -1
for ($i = 0; $i -lt $lines.Count; $i++) {
    if ($lines[$i] -like 'Project("{FAE04EC0*DiscuzAssistant.WindowsPhone*') { $iPhone = $i + 1; break }
}
if ($iPhone -lt 0) { Write-Host 'phone block not found'; exit 1 }
$lines.Insert($iPhone, $block[1])
$lines.Insert($iPhone, $block[0])

[System.IO.File]::WriteAllLines($p, $lines, (New-Object System.Text.UTF8Encoding($false)))
Write-Host 'reordered'

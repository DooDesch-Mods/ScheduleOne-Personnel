# Checks the region rules for pack NPCs that have connections.
#
#   Rita Region  no spawn.region, no position, connections: 2 in Northtown + 1 in Suburbia
#                -> takes the most common region of her connections (Northtown)
#   Cross Carl   spawn.region Downtown, connection in Suburbia
#                -> keeps Downtown and logs one [region-link] warning naming both NPCs
#   Same Sam     spawn.region Northtown, connection in Northtown (control)
#                -> no warning
#
#     pwsh -File tests/region_link_check.ps1                    # first free slot, builds and starts it
#     pwsh -File tests/region_link_check.ps1 -NoStart -Slot mptest4   # game already running with the pack
#
# Prints PASS or FAIL per check and exits 1 when any check fails. The game keeps running.
param(
    [string]$Slot = '',
    [switch]$NoStart,
    [int]$Save = 5,
    [string]$Build = ''
)
$ErrorActionPreference = 'Stop'
$repo = Resolve-Path (Join-Path $PSScriptRoot '..')
$root = Resolve-Path (Join-Path $repo '..')
if (-not $Build) { $Build = Split-Path $repo -Leaf }
$slotsPy = Join-Path $root 'Workspace\tools\slots\slots.py'
$session = Join-Path $root 'Workspace\tools\session\session.ps1'
$s1 = Join-Path $root 'Workspace\tools\bridge\s1.py'
$script:failed = 0
$pack = 'regionprobe'

function Report([string]$name, [bool]$ok, [string]$detail) {
    if ($ok) { Write-Host "PASS $name" } else { Write-Host "FAIL $name - $detail"; $script:failed++ }
}

$acqArgs = @('-I', $slotsPy, '--json', 'acquire', '--mod', 'Personnel')
if ($Slot) { $acqArgs += @('--slot', $Slot) }
$lease = (& python @acqArgs | Out-String | ConvertFrom-Json)
if ($LASTEXITCODE -ne 0 -or -not $lease) { throw "slots.py acquire failed (exit $LASTEXITCODE)" }
if (-not $Slot) { $Slot = @($lease.lease.slots)[0] }
$table = (& python -I $slotsPy --json table | Out-String | ConvertFrom-Json)
$gameRoot = $table.$Slot.root
$log = Join-Path $gameRoot 'MelonLoader\Latest.log'
Write-Host "slot $Slot -> $gameRoot, build $Build"

if (-not $NoStart) {
    $dir = Join-Path $gameRoot 'UserData\Personnel\Packs\RegionProbe'
    New-Item -ItemType Directory -Force -Path $dir | Out-Null
    $cust = '"customer": { "spending": { "min": 200, "max": 500 }, "ordersPerWeek": { "min": 1, "max": 5 }, "standards": "Moderate", "allowDirectApproach": true }'
    $json = @"
{ "schemaVersion": 3, "name": "Region Probe", "packId": "$pack", "autoRegister": true,
  "npcs": [
    { "name": "Rita Region", "appearance": { "height": 1.0 }, $cust,
      "relationships": { "delta": 1, "unlockType": "Recommendation", "connections": [ "kyle_cooley", "peggy_myers", "harold_colt" ] } },
    { "name": "Cross Carl", "appearance": { "height": 1.0 }, $cust, "spawn": { "region": "Downtown" },
      "relationships": { "delta": 1, "unlockType": "Recommendation", "connections": [ "harold_colt" ] } },
    { "name": "Same Sam", "appearance": { "height": 1.0 }, $cust, "spawn": { "region": "Northtown" },
      "relationships": { "delta": 1, "unlockType": "Recommendation", "connections": [ "kyle_cooley" ] } } ] }
"@
    Set-Content -LiteralPath (Join-Path $dir 'manifest.json') -Value $json -Encoding utf8
    & pwsh -NoProfile -File $session -Slot $Slot -Build $Build -NoApp -Save "$Save" -Mods Personnel
    if ($LASTEXITCODE -ne 0) { throw "session.ps1 failed (exit $LASTEXITCODE)" }
}
& python -I $s1 --slot $Slot wait-ready --timeout 600 | Out-Host
Report 'save loaded' ($LASTEXITCODE -eq 0) 'wait-ready failed'

$deadline = (Get-Date).AddSeconds(60)
$text = ''
while ((Get-Date) -lt $deadline) {
    $fs = [IO.File]::Open($log, 'Open', 'Read', 'ReadWrite')
    try { $text = (New-Object IO.StreamReader($fs)).ReadToEnd() } finally { $fs.Dispose() }
    if ($text -match "\[region-link\] 'regionprobe_cross_carl'") { break }
    Start-Sleep -Seconds 2
}
$all = (& python -I $s1 --slot $Slot run personnel rel all | Out-String)
function RegionOf([string]$id) { return [regex]::Match($all, "relall $id region=(\S+)").Groups[1].Value }

Report 'Rita Region takes Northtown from her connections' ((RegionOf "${pack}_rita_region") -eq 'Northtown') "region=$(RegionOf "${pack}_rita_region")"
Report 'Cross Carl keeps its own region' ((RegionOf "${pack}_cross_carl") -eq 'Downtown') "region=$(RegionOf "${pack}_cross_carl")"
$carl = [regex]::Match($text, "\[region-link\] '${pack}_cross_carl'[^\r\n]*").Value
Report 'warning names Cross Carl and harold_colt' ($carl -match 'harold_colt' -and $carl -match 'Downtown' -and $carl -match 'Suburbia') "line: '$carl'"
$sam = [regex]::Match($text, "\[region-link\] '${pack}_same_sam'[^\r\n]*").Value
Report 'no warning for Same Sam' (-not $sam) "line: '$sam'"
$rita = [regex]::Match($text, "\[region-link\] '${pack}_rita_region'[^\r\n]*").Value
Report 'no warning for Rita Region (her region follows her connections)' (-not ($rita -match 'kyle_cooley|peggy_myers')) "line: '$rita'"
foreach ($l in @($carl)) { if ($l) { Write-Host "  $l" } }

$dll = Join-Path $gameRoot 'Mods\Personnel.dll'
if (Test-Path -LiteralPath $dll) { Write-Host "  Personnel.dll SHA256 $((Get-FileHash -LiteralPath $dll -Algorithm SHA256).Hash)" }
Write-Host "SUMMARY $(if ($script:failed) { "$script:failed FAIL" } else { 'all PASS' })"
exit ([int]($script:failed -gt 0))

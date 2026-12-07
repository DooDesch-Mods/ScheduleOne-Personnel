# Checks that a pack dealer that starts locked gets its signing fee and cut from the definition and that its recruit
# dialogue is linked to the dealer dialogue controller (Personnel#117, Personify#85). Writes a probe pack with one
# locked dealer (fee 777, cut 0.3), starts the slot, and reads the [dealer] line from the game log.
#
#     pwsh -File tests/dealer_fee_check.ps1                    # first free slot, builds and starts it
#     pwsh -File tests/dealer_fee_check.ps1 -NoStart -Slot mptest4   # game already running with the probe pack
#
# Prints PASS or FAIL per check and exits 1 when any check fails. The game keeps running.
param(
    [string]$Slot = '',
    [ValidateSet('stack', 'main')]
    [string]$Profile = 'stack',
    [switch]$NoStart,
    [int]$Save = 5,
    [string]$ProbeId = 'feeprobe_dealer_probe'
)
$ErrorActionPreference = 'Stop'
$repo = Resolve-Path (Join-Path $PSScriptRoot '..')
$root = Resolve-Path (Join-Path $repo '..')
$slotsPy = Join-Path $root 'Workspace\tools\slots\slots.py'
$session = Join-Path $root 'Workspace\tools\session\session.ps1'
$script:failed = 0

function Report([string]$name, [bool]$ok, [string]$detail) {
    if ($ok) { Write-Host "PASS $name" } else { Write-Host "FAIL $name - $detail"; $script:failed++ }
}

$acqArgs = @('-I', $slotsPy, '--json', 'acquire', '--mod', 'Personnel')
if ($Slot) { $acqArgs += @('--slot', $Slot) }
$lease = (& python @acqArgs | Out-String | ConvertFrom-Json)
if ($LASTEXITCODE -ne 0 -or -not $lease) { throw "slots.py acquire failed (exit $LASTEXITCODE)" }
if (-not $Slot) { $Slot = @($lease.lease.slots)[0] }
if (-not $Slot) { throw "no slot in the lease: $($lease | ConvertTo-Json -Depth 5 -Compress)" }
$table = (& python -I $slotsPy --json table | Out-String | ConvertFrom-Json)
$gameRoot = $table.$Slot.root
$log = Join-Path $gameRoot 'MelonLoader\Latest.log'
Write-Host "slot $Slot -> $gameRoot"

if (-not $NoStart) {
    $dir = Join-Path $gameRoot 'UserData\Personnel\Packs\FeeProbe'
    New-Item -ItemType Directory -Force -Path $dir | Out-Null
    $json = @"
{ "schemaVersion": 3, "name": "Fee Probe", "packId": "feeprobe", "autoRegister": true,
  "npcs": [
    { "name": "Dealer Probe", "appearance": { "height": 1.0 },
      "dealer": { "type": "player", "cut": 0.3, "signingFee": 777 },
      "relationships": { "unlocked": false },
      "spawn": { "x": -64.25, "y": 1.07, "z": 84.49, "physical": true },
      "schedule": [ { "type": "walkTo", "time": "06:00", "position": [-64.25, 1.07, 84.49] } ] } ] }
"@
    Set-Content -LiteralPath (Join-Path $dir 'manifest.json') -Value $json -Encoding utf8
    Write-Host "wrote probe pack $dir"
    $sessionArgs = @('-Slot', $Slot, '-Profile', $Profile, '-Build', (Split-Path $repo -Leaf), '-NoApp', '-Save', "$Save")
    if ($Profile -eq 'stack') { $sessionArgs += @('-Mods', 'Personnel') }
    & pwsh -NoProfile -File $session @sessionArgs
    if ($LASTEXITCODE -ne 0) { throw "session.ps1 failed (exit $LASTEXITCODE)" }
}

$fs = [IO.File]::Open($log, 'Open', 'Read', 'ReadWrite')
try { $text = (New-Object IO.StreamReader($fs)).ReadToEnd() } finally { $fs.Dispose() }
$lines = @($text -split "`r?`n" | Where-Object { $_ -match "'$ProbeId'" })
foreach ($l in $lines) { Write-Host "  $($l.Trim())" }
$dealerLine = ($lines | Where-Object { $_ -match '\[dealer\]' } | Select-Object -Last 1)
Report 'dealer line logged' ($null -ne $dealerLine) "no [dealer] line for $ProbeId"
Report 'signing fee from the definition' ($dealerLine -match 'signing fee 777,') "line: $dealerLine"
Report 'cut from the definition' ($dealerLine -match 'cut 0\.3,') "line: $dealerLine"
Report 'recruit dialogue linked' ($dealerLine -match 'recruit dialogue (already linked|linked to the dealer controller)') "line: $dealerLine"
Report 'no dealer error for the probe' (-not ($lines | Where-Object { $_ -match 'dealer recruit fix skipped|applying the dealer fee' })) 'a skip or error line was logged'

$dll = Join-Path $gameRoot 'Mods\Personnel.dll'
if (Test-Path -LiteralPath $dll) { Write-Host "  Personnel.dll SHA256 $((Get-FileHash -LiteralPath $dll -Algorithm SHA256).Hash)" }
Write-Host "SUMMARY $(if ($script:failed) { "$script:failed FAIL" } else { 'all PASS' })"
exit ([int]($script:failed -gt 0))

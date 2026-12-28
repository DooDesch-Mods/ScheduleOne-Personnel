# Checks on game 0.4.8 or later that a pack NPC uses buildings the game renamed, and that a pack dealer does not greet
# the player as an employee. Writes a probe pack (a customer whose day goes through "Cafe", "Chemical Plant A" and
# "Boutique Store", and a locked dealer with an own greeting), starts the slot with this worktree's Debug build and
# save 5, then reads the log and the console answers.
#
#     pwsh -File tests/renamed_buildings_check.ps1 -Slot mptest4
#     pwsh -File tests/renamed_buildings_check.ps1 -Slot mptest4 -NoStart   # game already in the save with the probe pack
#
# Prints PASS or FAIL per check and exits 1 when any check fails. The probe pack is removed afterwards, except with
# -KeepPack; the game keeps running.
param(
    [Parameter(Mandatory)] [string]$Slot,
    [switch]$NoStart,
    [switch]$KeepPack,
    # More checkouts to build and catalog mods to add, so another check can use the same game start.
    [string[]]$Build = @(),
    [string[]]$Mods = @(),
    [int]$Save = 5,
    [int]$WalkTimeoutSeconds = 60
)
$ErrorActionPreference = 'Stop'
$repo = Resolve-Path (Join-Path $PSScriptRoot '..')
$root = Resolve-Path (Join-Path $repo '..')
$slotsPy = Join-Path $root 'Workspace\tools\slots\slots.py'
$session = Join-Path $root 'Workspace\tools\session\session.ps1'
$s1 = Join-Path $root 'Workspace\tools\bridge\s1.py'
$walker = 'renameprobe_walker_probe'
$dealer = 'renameprobe_dealer_probe'
$ownGreeting = 'Probe greeting line'
$script:failed = 0

function Report([string]$name, [bool]$ok, [string]$detail) {
    if ($ok) { Write-Host "PASS $name" } else { Write-Host "FAIL $name - $detail"; $script:failed++ }
}
function Run([string]$command) { return (& python $s1 --slot $Slot run $command 2>&1 | Out-String) }
function Read-Log {
    $fs = [IO.File]::Open($log, 'Open', 'Read', 'ReadWrite')
    try { return (New-Object IO.StreamReader($fs)).ReadToEnd() } finally { $fs.Dispose() }
}

$table = (& python -I $slotsPy --json table | Out-String | ConvertFrom-Json)
if ($LASTEXITCODE -ne 0 -or -not $table.$Slot) { throw "slot '$Slot' is not in slots.py" }
$gameRoot = $table.$Slot.root
$log = Join-Path $gameRoot 'MelonLoader\Latest.log'
$dir = Join-Path $gameRoot 'UserData\Personnel\Packs\RenameProbe'
Write-Host "slot $Slot -> $gameRoot"

try {
    if (-not $NoStart) {
        New-Item -ItemType Directory -Force -Path $dir | Out-Null
        $json = @"
{ "schemaVersion": 3, "name": "Rename Probe", "packId": "renameprobe", "autoRegister": true,
  "npcs": [
    { "name": "Walker Probe", "appearance": { "height": 1.0 }, "customer": {},
      "spawn": { "x": 39.3, "y": 1.95, "z": 52.0, "physical": true },
      "schedule": [
        { "type": "stayInBuilding", "time": "08:00", "duration": 420, "building": "Cafe" },
        { "type": "stayInBuilding", "time": "15:00", "duration": 420, "building": "Chemical Plant A" },
        { "type": "stayInBuilding", "time": "22:00", "duration": 120, "building": "Boutique Store" } ] },
    { "name": "Dealer Probe", "appearance": { "height": 1.0 },
      "dealer": { "type": "player", "cut": 0.3, "signingFee": 777, "home": "Chemical Plant A" },
      "relationships": { "unlocked": false },
      "lines": { "greeting": ["$ownGreeting"] },
      "spawn": { "x": -64.25, "y": 1.07, "z": 84.49, "physical": true },
      "schedule": [ { "type": "walkTo", "time": "06:00", "position": [-64.25, 1.07, 84.49] } ] } ] }
"@
        Set-Content -LiteralPath (Join-Path $dir 'manifest.json') -Value $json -Encoding utf8
        Write-Host "wrote probe pack $dir"
        $builds = (@(Split-Path $repo -Leaf) + $Build) -join ','
        & pwsh -NoProfile -File $session -Slot $Slot -Build $builds -Mods ((@('Personnel') + $Mods) -join ',') -Save $Save -NoApp
        if ($LASTEXITCODE -ne 0) { throw "session.ps1 failed (exit $LASTEXITCODE)" }
    }

    $text = Read-Log
    $version = [regex]::Match($text, 'Game Version: (\S+)').Groups[1].Value
    Report 'game is 0.4.8 or later' ($version -match '^0\.4\.(8|9|\d\d)') "game version '$version'"
    $lines = @($text -split "`r?`n" | Where-Object { $_ -match 'renameprobe_' })
    foreach ($l in $lines) { Write-Host "  $($l.Trim())" }

    foreach ($pair in @(@('Cafe', 'The Butter Box'), @('Chemical Plant A', 'Koyama Chemical Company'), @('Boutique Store', "Bleuball's Boutique"))) {
        $want = "'$($pair[0])' is called '$($pair[1])' in this game version."
        Report "renamed: $($pair[0])" ([bool]($lines | Where-Object { $_.Contains($want) })) "no line: $want"
    }
    $missing = @($lines | Where-Object { $_ -match 'is not in the scene' })
    Report 'no missing building' ($missing.Count -eq 0) "$($missing.Count) warning(s): $(@($missing)[0])"
    Report 'building without a door is skipped' ([bool]($lines | Where-Object { $_ -match "Bleuball's Boutique' has no door" })) 'no door warning'
    Report 'employee greeting removed' ([bool]($lines | Where-Object { $_ -match "$dealer': [1-9]\d* inherited employee greeting" })) 'no line with one or more removed greetings'

    # The dealer's own greeting before he is hired; the game's hired-dealer greeting after.
    $talk = Run "personnel cust $dealer talk"
    Report 'own greeting before hiring' ($talk.Contains("greeting='$ownGreeting'")) $talk.Trim()
    $null = Run "personnel dealer $dealer recruit"
    $talk = Run "personnel cust $dealer talk"
    $hired = [regex]::Match($talk, "greeting='([^']*)'").Groups[1].Value
    Report 'hired dealer has the dealer greeting' ($hired -and $hired -ne $ownGreeting -and $hired -notmatch '^(Hello|Hi) boss\.?$') "greeting '$hired'"

    # Each step really puts the NPC into the renamed building.
    foreach ($stay in @(@(1000, 'The Butter Box'), @(1700, 'Koyama Chemical Company'))) {
        $null = & python $s1 --slot $Slot time $stay[0] 2>&1
        $deadline = (Get-Date).AddSeconds($WalkTimeoutSeconds); $answer = ''
        do {
            $answer = Run "personnel cust $walker inside"
            if ($answer.Contains("building='$($stay[1])'")) { break }
            Start-Sleep -Seconds 3
        } while ((Get-Date) -lt $deadline)
        Report "inside: $($stay[1])" ($answer.Contains("building='$($stay[1])'")) $answer.Trim()
    }

    $dll = Join-Path $gameRoot 'Mods\Personnel.dll'
    Write-Host "  Personnel.dll SHA256 $((Get-FileHash -LiteralPath $dll -Algorithm SHA256).Hash)"
}
finally {
    if (-not $NoStart -and -not $KeepPack -and (Test-Path -LiteralPath $dir)) {
        Remove-Item -LiteralPath $dir -Recurse -Force
        Write-Host "removed probe pack $dir"
    }
}
Write-Host "SUMMARY $(if ($script:failed) { "$script:failed FAIL" } else { 'all PASS' })"
exit ([int]($script:failed -gt 0))

# Checks that a pack dealer keeps its cash after save and load (Personify#101). Writes a probe pack with one unlocked
# dealer, recruits it, sets its cash through Dealer.SetCash, saves, goes back to the menu, loads the same save and
# reads the cash again. Each round also counts FishNet's "Cannot complete action" warnings logged by the load.
#
#     pwsh -File tests/dealer_cash_reload_check.ps1 -Slot mptest3              # builds and starts the slot
#     pwsh -File tests/dealer_cash_reload_check.ps1 -Slot mptest3 -Repro       # first a round with the stopgap off
#     pwsh -File tests/dealer_cash_reload_check.ps1 -Slot mptest3 -S1ApiDll <path>   # S1API build with the fix
#
# -Repro runs a round with Personnel's stopgap switched off before the normal round and expects the cash to be lost
# there (only meaningful with an S1API that lacks the fix). -S1ApiDll starts the slot once to rebuild it, quits,
# copies the given S1API DLL into Mods and starts again with -KeepSlot; the stopgap must then report itself off.
# Prints PASS or FAIL per check and exits 1 when any check fails. The game keeps running.
param(
    [string]$Slot = '',
    [switch]$NoStart,
    [switch]$Repro,
    [string]$S1ApiDll = '',
    [int]$Save = 5,
    [string]$ProbeId = 'cashprobe_cash_dealer'
)
$ErrorActionPreference = 'Stop'
$repo = Resolve-Path (Join-Path $PSScriptRoot '..')
$root = Resolve-Path (Join-Path $repo '..')
$slotsPy = Join-Path $root 'Workspace\tools\slots\slots.py'
$session = Join-Path $root 'Workspace\tools\session\session.ps1'
$s1 = Join-Path $root 'Workspace\tools\bridge\s1.py'
$call = Join-Path $PSScriptRoot 'bridge_call.py'
$script:failed = 0

function Report([string]$name, [bool]$ok, [string]$detail) {
    if ($ok) { Write-Host "PASS $name" } else { Write-Host "FAIL $name - $detail"; $script:failed++ }
}

function LogLength { return (Get-Item -LiteralPath $script:log).Length }

function ReadLogFrom([long]$offset) {
    $fs = [IO.File]::Open($script:log, 'Open', 'Read', 'ReadWrite')
    try { $fs.Seek($offset, 'Begin') | Out-Null; return (New-Object IO.StreamReader($fs)).ReadToEnd() } finally { $fs.Dispose() }
}

# Runs 'personnel dealer ...' and returns the last dealer line it logged.
function Dealer([string]$a1, [string]$a2 = '', [string]$a3 = '') {
    $before = LogLength
    $cmd = @('run', 'personnel', 'dealer', $a1) + @($a2, $a3 | Where-Object { $_ })
    & python -I $s1 --slot $Slot @cmd *> $null
    if ($LASTEXITCODE -ne 0) { Write-Host "  s1.py run exited $LASTEXITCODE for 'dealer $a1 $a2 $a3'" }
    $lines = @((ReadLogFrom $before) -split "`r?`n" | Where-Object { $_ -match '\[Personnel\] dealer' })
    foreach ($l in $lines) { Write-Host "  $($l.Trim())" }
    return ($lines | Select-Object -Last 1)
}

function CashOf([string]$line) {
    $m = [regex]::Match("$line", 'cash=([0-9.]+)')
    if ($m.Success) { return [double]$m.Groups[1].Value }
    return -1
}

function Bridge([string]$command, [string]$argsJson = '{}', [int]$timeoutMs = 12000) {
    $out = (& python -I $call --slot $Slot $command $argsJson --timeout $timeoutMs 2>&1 | Out-String).Trim()
    Write-Host "  bridge $command -> $out"
    return ($LASTEXITCODE -eq 0)
}

function WaitReady([int]$timeout = 900) {
    & python -I $s1 --slot $Slot wait-ready --timeout $timeout | Out-Host
    return ($LASTEXITCODE -eq 0)
}

# Saves, returns to the menu, loads the save again and returns the log text written by the load.
function SaveAndReload {
    Report 'save' (Bridge 'save_now') 'save_now failed'
    Start-Sleep -Seconds 5
    $from = LogLength
    Report 'return to menu' (Bridge 'return_to_menu') 'return_to_menu failed'
    Start-Sleep -Seconds 10
    $loaded = $false
    for ($i = 0; $i -lt 12 -and -not $loaded; $i++) {
        $loaded = Bridge 'load_save' "{`"slot`": $Save}" 90000
        if (-not $loaded) { Start-Sleep -Seconds 5 }
    }
    Report 'load the save again' $loaded 'load_save failed'
    Report 'game ready after the load' (WaitReady) 'wait-ready failed'
    Start-Sleep -Seconds 8
    return (ReadLogFrom $from)
}

function Round([string]$label, [double]$amount, [bool]$expectKept) {
    # SetCash is a server RPC without RunLocally: the value lands a tick later, so read it back separately.
    Dealer $ProbeId 'cash' ([string]$amount) | Out-Null
    Start-Sleep -Seconds 1
    $set = Dealer $ProbeId 'dump'
    Report "$label cash set before the save" ([math]::Abs((CashOf $set) - $amount) -lt 0.01) "line: $set"
    $loadLog = SaveAndReload
    $warnings = @(($loadLog -split "`r?`n") | Where-Object { $_ -match 'Cannot complete action because client is not active' }).Count
    $ours = @(($loadLog -split "`r?`n") | Where-Object { $_ -match 'Dealer cash restore|\[NPCPatches\].*[Dd]ealer' -and $_ -match $ProbeId })
    foreach ($l in $ours) { Write-Host "  $($l.Trim())" }
    Write-Host "  $label load: $warnings FishNet 'Cannot complete action' warning(s)"
    $after = CashOf (Dealer $ProbeId 'dump')
    if ($expectKept) { Report "$label cash kept after the load" ([math]::Abs($after - $amount) -lt 0.01) "cash after load $after, set $amount" }
    else { Report "$label cash lost after the load (bug reproduced)" ($after -lt 0.01) "cash after load $after, set $amount" }
    return @{ Warnings = $warnings; Lines = $ours }
}

$acqArgs = @('-I', $slotsPy, '--json', 'acquire', '--mod', 'Personnel')
if ($Slot) { $acqArgs += @('--slot', $Slot) }
$lease = (& python @acqArgs | Out-String | ConvertFrom-Json)
if ($LASTEXITCODE -ne 0 -or -not $lease) { throw "slots.py acquire failed (exit $LASTEXITCODE)" }
if (-not $Slot) { $Slot = @($lease.lease.slots)[0] }
if (-not $Slot) { throw "no slot in the lease: $($lease | ConvertTo-Json -Depth 5 -Compress)" }
$table = (& python -I $slotsPy --json table | Out-String | ConvertFrom-Json)
$gameRoot = $table.$Slot.root
$script:log = Join-Path $gameRoot 'MelonLoader\Latest.log'
Write-Host "slot $Slot -> $gameRoot"

if (-not $NoStart) {
    $dir = Join-Path $gameRoot 'UserData\Personnel\Packs\CashProbe'
    New-Item -ItemType Directory -Force -Path $dir | Out-Null
    $json = @"
{ "schemaVersion": 3, "name": "Cash Probe", "packId": "cashprobe", "autoRegister": true,
  "npcs": [
    { "name": "Cash Dealer", "appearance": { "height": 1.0 },
      "dealer": { "type": "player", "cut": 0.2, "signingFee": 100 },
      "relationships": { "unlocked": true },
      "spawn": { "x": -64.25, "y": 1.07, "z": 84.49, "physical": true },
      "schedule": [ { "type": "walkTo", "time": "06:00", "position": [-64.25, 1.07, 84.49] } ] } ] }
"@
    Set-Content -LiteralPath (Join-Path $dir 'manifest.json') -Value $json -Encoding utf8
    Write-Host "wrote probe pack $dir"
    $sessionArgs = @('-Slot', $Slot, '-Build', (Split-Path $repo -Leaf), '-NoApp', '-Save', "$Save", '-Mods', 'Personnel')
    & pwsh -NoProfile -File $session @sessionArgs
    if ($LASTEXITCODE -ne 0) { throw "session.ps1 failed (exit $LASTEXITCODE)" }
    if ($S1ApiDll) {
        $exe = Join-Path $gameRoot 'Schedule I.exe'
        Get-Process | Where-Object { $_.Path -eq $exe } | ForEach-Object { Write-Host "  stopping pid $($_.Id)"; Stop-Process -Id $_.Id -Force }
        for ($i = 0; $i -lt 60 -and (Get-Process | Where-Object { $_.Path -eq $exe }); $i++) { Start-Sleep -Seconds 1 }
        Start-Sleep -Seconds 2
        $target = Join-Path $gameRoot 'Mods\S1API.Il2Cpp.MelonLoader.dll'
        Copy-Item -LiteralPath $S1ApiDll -Destination $target -Force
        Write-Host "  copied $S1ApiDll -> $target (SHA256 $((Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash))"
        & pwsh -NoProfile -File $session @($sessionArgs + '-KeepSlot')
        if ($LASTEXITCODE -ne 0) { throw "session.ps1 -KeepSlot failed (exit $LASTEXITCODE)" }
    }
}

$boot = ReadLogFrom 0
$stopgapOff = $boot -match 'Dealer cash restore: the loaded S1API restores dealer cash before spawn itself; patch not applied'
Write-Host "  stopgap: $(if ($stopgapOff) { 'not applied (S1API has the fix)' } else { 'applied' })"
if ($S1ApiDll) { Report 'stopgap switches itself off with the fixed S1API' $stopgapOff 'boot log has no "patch not applied" line' }

$d = Dealer $ProbeId 'recruit'
Report 'probe dealer spawned and recruited' ("$d" -match 'recruited=True') "line: $d"

if ($Repro -and -not $stopgapOff) {
    Dealer 'stopgap' 'off' | Out-Null
    $r = Round 'stopgap off:' 1234 $false
    # FishNet's own "Cannot complete action" warning is filtered by the game's network log level; the stopgap's
    # pass-through line shows that SetCash ran before spawn instead.
    Report 'stopgap off: SetCash ran before spawn during the load' ((($r.Lines) -join "`n") -match 'before spawn passed through') 'no pass-through line in the load'
    Dealer 'stopgap' 'on' | Out-Null
}

$amount = if ($stopgapOff) { 3456 } else { 2345 }
$r = Round 'fix:' $amount $true
$prefix = if ($stopgapOff) { '\[NPCPatches\] Dealer' } else { 'Dealer cash restore:' }
$text = ($r.Lines) -join "`n"
Report 'fix: local write before spawn logged' ($text -match "$prefix.*written (locally|before spawn)") "no '$prefix ... written' line"
Report 'fix: send after spawn logged' ($text -match "$prefix.*spawned with cash .*sent $amount") "no '$prefix ... sent $amount' line"
Report 'fix: no failed write or send' (-not ($text -match 'failed')) 'a failed line was logged'

foreach ($n in @('Mods\Personnel.dll', 'Mods\S1API.Il2Cpp.MelonLoader.dll')) {
    $f = Join-Path $gameRoot $n
    if (Test-Path -LiteralPath $f) { Write-Host "  $n SHA256 $((Get-FileHash -LiteralPath $f -Algorithm SHA256).Hash)" }
}
Write-Host "SUMMARY $(if ($script:failed) { "$script:failed FAIL" } else { 'all PASS' })"
exit ([int]($script:failed -gt 0))

# Checks that Personnel survives the boot with other mods loaded: the auto-registration scan reads only the
# assemblies that reference S1API, so no GetTypes() call reaches the other assemblies in the process. Starts a slot
# with this worktree's build plus the given mods (session.ps1, one attempt, main menu is enough: the scan runs in
# OnInitializeMelon) and reads the boot log, the exit code and the crash dumps.
#
#     pwsh -File tests/boot_scan_check.ps1                              # first free slot, Based + SideHustle + MapExpansions
#     pwsh -File tests/boot_scan_check.ps1 -Slot mptest4 -Runs 3
#     pwsh -File tests/boot_scan_check.ps1 -Build Personnel             # baseline: the main checkout's build
#
# Prints PASS or FAIL per check and exits 1 when any check fails.
param(
    [string]$Slot = '',
    [string]$Build = '',
    [string[]]$Mods = @('Based', 'SideHustle', 'MapExpansions'),
    [int]$Runs = 1
)
$ErrorActionPreference = 'Stop'
$repo = Resolve-Path (Join-Path $PSScriptRoot '..')
$root = Resolve-Path (Join-Path $repo '..')
$slotsPy = Join-Path $root 'Workspace\tools\slots\slots.py'
$session = Join-Path $root 'Workspace\tools\session\session.ps1'
if (-not $Build) { $Build = Split-Path $repo -Leaf }
$script:failed = 0

function Report([string]$name, [bool]$ok, [string]$detail) {
    if ($ok) { Write-Host "PASS $name" } else { Write-Host "FAIL $name - $detail"; $script:failed++ }
}

$acqArgs = @('-I', $slotsPy, '--json', 'acquire', '--mod', 'Personnel')
if ($Slot) { $acqArgs += @('--slot', $Slot) }
$lease = (& python @acqArgs | Out-String | ConvertFrom-Json)
if ($LASTEXITCODE -ne 0 -or -not $lease) { throw "slots.py acquire failed (exit $LASTEXITCODE)" }
$table = (& python -I $slotsPy --json table | Out-String | ConvertFrom-Json)
if (-not $Slot) { $Slot = @($lease.lease.slots)[0] }
if (-not $Slot) { $Slot = @($lease.slots)[0] }
if (-not $Slot) { throw "no slot in the lease: $($lease | ConvertTo-Json -Depth 5 -Compress)" }
$gameRoot = $table.$Slot.root
Write-Host "slot $Slot -> $gameRoot, build $Build, mods $($Mods -join ',')"

$dumpDir = Join-Path $env:LOCALAPPDATA 'CrashDumps'
for ($run = 1; $run -le $Runs; $run++) {
    $started = Get-Date
    # -File passes an array as separate arguments, so the mod list goes in as one comma-separated string.
    & pwsh -File $session -Slot $Slot -Build $Build -Mods ($Mods -join ',') -Save 0 -NoApp -Attempts 1
    $exit = $LASTEXITCODE
    Report "run$run-boot-reached-the-menu" ($exit -eq 0) "session.ps1 exit $exit (the game died or never became ready)"
    if ($exit -ne 0) { continue }

    $dumps = @(Get-ChildItem -LiteralPath $dumpDir -Filter 'Schedule I.exe.*.dmp' -ErrorAction SilentlyContinue |
        Where-Object { $_.LastWriteTime -gt $started })
    Report "run$run-no-new-crash-dump" ($dumps.Count -eq 0) "new dump(s): $($dumps.FullName -join ', ')"

    $log = Join-Path $gameRoot 'MelonLoader\Latest.log'
    $lines = @(Get-Content -LiteralPath $log | Where-Object { $_ -match '\[Personnel\]' })
    $scan = $lines | Where-Object { $_ -match 'auto-register: scanned (\d+) assembl' }
    $registered = $lines | Where-Object { $_ -match 'auto-registered \d+ pack NPC\(s\) as world NPCs' }
    Report "run$run-scan-logged" ([bool]$scan) 'no "auto-register: scanned N assembl(ies)" line (build without the scoped scan?)'
    if ($scan) { Write-Host "  $(@($scan)[0].Trim())" }
    Report "run$run-npcs-auto-registered" ([bool]$registered) 'no "auto-registered N pack NPC(s)" line'
    if ($registered) { Write-Host "  $(@($registered)[0].Trim())" }
}

if ($script:failed -gt 0) { Write-Host "$script:failed check(s) failed"; exit 1 }
Write-Host 'all checks passed'

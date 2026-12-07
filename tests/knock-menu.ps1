# Knock menu with more residents than vanilla rows: grows, scrolls, and every row still summons.
# Needs a Debug build of Personnel in a running test slot with a loaded save.
# Usage: pwsh -File tests/knock-menu.ps1 [-Slot mptest] [-Residents 20]
param([string]$Slot = '', [int]$Residents = 20)

$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$s1 = Join-Path $root 'Workspace\tools\bridge\s1.py'
$slotArgs = @(); if ($Slot) { $slotArgs = @('--slot', $Slot) }
$fail = 0

function Invoke-S1([string[]]$a) { (& python $s1 @slotArgs @a 2>&1 | Out-String) }
function Test-Line([string]$name, [string]$text, [string]$pattern) {
    if ($text -match $pattern) { Write-Host "PASS $name"; return $true }
    Write-Host "FAIL $name - no line matching '$pattern'"; Write-Host $text; $script:fail++; return $false
}

$open = Invoke-S1 @('run', "personnel knock $Residents")
Test-Line 'rows grown' $open "rows grown from \d+ to $Residents" | Out-Null
Test-Line 'opened and scrolls' $open "opened with $Residents resident\(s\).*scrolls" | Out-Null
if ($open -match '\[knock\].*(failed|Exception)') { Write-Host 'FAIL no knock errors'; $fail++ } else { Write-Host 'PASS no knock errors' }
$top = (Invoke-S1 @('shot')).Trim().Split("`n")[-1].Trim()
Write-Host "shot top: $top"

$scroll = Invoke-S1 @('run', 'personnel knock scroll 0')
Test-Line 'scrolled to bottom' $scroll 'scrolled to 0' | Out-Null
$bottom = (Invoke-S1 @('shot')).Trim().Split("`n")[-1].Trim()
Write-Host "shot bottom: $bottom"

$last = $Residents - 1
$pick = Invoke-S1 @('run', "personnel knock pick $last")
Test-Line 'last row summons' $pick 'probe picked \S+' | Out-Null

if ($fail -gt 0) { Write-Host "$fail check(s) failed"; exit 1 }
Write-Host 'all knock menu checks passed'

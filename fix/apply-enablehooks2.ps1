<#
.SYNOPSIS
  Set [RenoDX.DLSS5] EnableHooks=2 (NGX-only) in a Starfield ReShade.ini -- the
  pinned-good hook mode for Starfield. EnableHooks=1 (Streamline) is a documented
  save-load crash class on Starfield and is the config defect found in the
  2026-12-13 baseline.

.DESCRIPTION
  Safe by construction:
    - Refuses to run while Starfield.exe is up (edit with the game closed).
    - Backs up ReShade.ini to ReShade.ini.bak-starfield-nrleak ONCE (never
      clobbers an existing backup).
    - Only touches the EnableHooks= line inside the [RenoDX.DLSS5] section.
    - Reads the value back and prints verification.
  -Revert restores the backup and removes nothing else.

.PARAMETER GameDir
  Starfield install folder (contains Starfield.exe and ReShade.ini).

.PARAMETER Revert
  Restore ReShade.ini from the .bak-starfield-nrleak backup instead of applying.

.EXAMPLE
  .\apply-enablehooks2.ps1 -GameDir "E:\SteamLibrary\steamapps\common\Starfield"
  .\apply-enablehooks2.ps1 -GameDir "..." -Revert
#>
[CmdletBinding()]
param(
  [Parameter(Mandatory=$true)][string]$GameDir,
  [switch]$Revert
)

$ErrorActionPreference = 'Stop'
$ini = Join-Path $GameDir 'ReShade.ini'
$bak = Join-Path $GameDir 'ReShade.ini.bak-starfield-nrleak'

if (-not (Test-Path $ini)) { throw "ReShade.ini not found in $GameDir -- is this the Starfield folder with the ReShade route installed?" }

# --- safety: game must be closed ---
$proc = Get-Process -Name 'Starfield' -ErrorAction SilentlyContinue
if ($proc) { throw "Starfield.exe is running (pid $($proc.Id -join ',')). Close the game before editing ReShade.ini." }

if ($Revert) {
  if (-not (Test-Path $bak)) { throw "No backup at $bak -- nothing to revert." }
  Copy-Item $bak $ini -Force
  Write-Host "[revert] Restored $ini from backup."
  $now = (Select-String -Path $ini -Pattern '^\s*EnableHooks\s*=' | Select-Object -First 1).Line
  Write-Host "[revert] EnableHooks now: $now"
  return
}

# --- read current value (scoped to [RenoDX.DLSS5]) ---
function Get-EnableHooks([string]$path) {
  $inSection = $false
  foreach ($line in Get-Content $path) {
    if ($line -match '^\s*\[\s*RenoDX\.DLSS5\s*\]\s*$') { $inSection = $true; continue }
    if ($line -match '^\s*\[' ) { $inSection = $false; continue }
    if ($inSection -and $line -match '^\s*EnableHooks\s*=\s*(\S+)') { return $Matches[1] }
  }
  return $null
}

$cur = Get-EnableHooks $ini
Write-Host "[scan] Current [RenoDX.DLSS5] EnableHooks = $(if($null -eq $cur){'<missing>'}else{$cur})"

if ($cur -eq '2') {
  Write-Host "[ok] EnableHooks is already 2 (NGX-only). No change needed."
  return
}

# --- backup once ---
if (-not (Test-Path $bak)) {
  Copy-Item $ini $bak
  Write-Host "[backup] Created $bak"
} else {
  Write-Host "[backup] Backup already exists at $bak (leaving it untouched)."
}

# --- rewrite only the EnableHooks line inside [RenoDX.DLSS5] ---
$inSection = $false
$changed = $false
$new = foreach ($line in Get-Content $ini) {
  if ($line -match '^\s*\[\s*RenoDX\.DLSS5\s*\]\s*$') { $inSection = $true; $line; continue }
  if ($line -match '^\s*\[') { $inSection = $false }
  if ($inSection -and $line -match '^\s*EnableHooks\s*=') {
    $indent = ($line -replace '^(\s*EnableHooks\s*=).*$', '$1')
    $line = "${indent}2"
    $changed = $true
  }
  $line
}
if (-not $changed) {
  # Section exists but no EnableHooks key -> append it inside the section is complex;
  # instead fail loudly so a human decides (don't guess file structure).
  throw "Found [RenoDX.DLSS5] but no EnableHooks= key inside it. Add 'EnableHooks=2' manually under [RenoDX.DLSS5]."
}
# Write back WITHOUT BOM (ReShade's ini parser is not guaranteed BOM-tolerant;
# content is ASCII so BOM-less UTF8 is byte-safe).
$text = ($new -join "`r`n") + "`r`n"
[System.IO.File]::WriteAllText($ini, $text, (New-Object System.Text.UTF8Encoding($false)))

# --- verify ---
$ver = Get-EnableHooks $ini
if ($ver -eq '2') {
  Write-Host "[ok] EnableHooks set to 2 (NGX-only). Verified by read-back."
  Write-Host "[next] Launch Starfield, then run diagnostics\toggle_probe.ps1 to confirm the VRAM ratchet is gone."
} else {
  throw "Verification failed: EnableHooks reads '$ver' after write. Restoring backup."
  if (Test-Path $bak) { Copy-Item $bak $ini -Force }
}
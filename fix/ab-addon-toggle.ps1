# A/B arm toggle for the Starfield DLSS5 menu-cycle VRAM ratchet test.
# Disables (or re-enables) the renodx-dlss5 add-on so the SAME toggle routine
# can be measured with and without the closed-source hook stack attached.
#
#   -Disable (default): game must be CLOSED. Backs up the add-on to
#     renodx-dlss5.addon64.bak-starfield-nrleak (once), then renames the live
#     add-on to renodx-dlss5.addon64.disabled. ReLaunch Starfield to test.
#   -Revert: renames renodx-dlss5.addon64.disabled back to .addon64.
#
# One variable changes: the DLSS5 add-on. ReShade core, the Starfield add-on,
# HDR settings, EnableHooks and everything else stay exactly as they are.
# Pure ASCII on purpose (Windows PowerShell 5.1 misreads BOM-less UTF-8).
[CmdletBinding()]
param(
  [string]$GameDir = 'E:\SteamLibrary\steamapps\common\Starfield',
  [switch]$Revert
)
$ErrorActionPreference = 'Stop'

$addon = Join-Path $GameDir 'renodx-dlss5.addon64'
$bak   = $addon + '.bak-starfield-nrleak'
$off   = $addon + '.disabled'

$game = Get-Process Starfield -ErrorAction SilentlyContinue

if ($Revert) {
  if (-not (Test-Path -LiteralPath $off)) {
    Write-Output ('NOTHING-TO-REVERT: ' + $off + ' not found (already enabled?)')
    exit 0
  }
  if (Test-Path -LiteralPath $addon) {
    Write-Output ('REFUSE: ' + $addon + ' already exists - resolve the two files manually, do not guess')
    exit 2
  }
  Rename-Item -LiteralPath $off -NewName 'renodx-dlss5.addon64'
  if (Test-Path -LiteralPath $addon) {
    Write-Output ('REVERTED: add-on re-enabled at ' + $addon)
    exit 0
  }
  Write-Output 'FAILED: rename did not complete'
  exit 3
}

# --- Disable arm ---
if ($game) {
  Write-Output 'REFUSE: Starfield is running. Close the game first - the add-on file is locked and the game only reads it at launch.'
  exit 2
}
if (-not (Test-Path -LiteralPath $addon)) {
  Write-Output ('NOTHING-TO-DISABLE: ' + $addon + ' not found')
  exit 1
}
if (Test-Path -LiteralPath $off) {
  Write-Output ('ALREADY-DISABLED: ' + $off + ' exists - A/B arm is already active')
  exit 0
}
if (-not (Test-Path -LiteralPath $bak)) {
  Copy-Item -LiteralPath $addon -Destination $bak
  Write-Output ('BACKUP: ' + $bak)
} else {
  Write-Output ('BACKUP-EXISTS: ' + $bak)
}
Rename-Item -LiteralPath $addon -NewName 'renodx-dlss5.addon64.disabled'
if ((Test-Path -LiteralPath $off) -and -not (Test-Path -LiteralPath $addon)) {
  Write-Output 'DISABLED: renodx-dlss5.addon64 -> renodx-dlss5.addon64.disabled (A/B arm active). Relaunch Starfield to measure.'
  exit 0
}
Write-Output 'FAILED: rename did not complete'
exit 3

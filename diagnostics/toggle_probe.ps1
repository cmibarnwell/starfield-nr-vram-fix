<#
.SYNOPSIS
  Instrumented menu<->game toggle probe for the Starfield DLSS5-NR VRAM ratchet.
  Samples Starfield's dedicated VRAM (per-process + whole-GPU) and system commit
  every few seconds, captures FreezeFix/ReShade/crash-log events as they happen,
  and marks toggles (ENTER in this window, or auto-marks each NGX create the
  FreezeFix guard logs). Prints a per-segment delta summary on exit.

.DESCRIPTION
  Run BEFORE launching the game, in its own PowerShell window:
    .\toggle_probe.ps1 -GameDir "E:\SteamLibrary\steamapps\common\Starfield"
  Then play your normal routine (~10 menu<->game toggles) and press ENTER at
  every menu open/close (optional; NGX creates are auto-marked too).
  Ctrl+C (or close the window) to stop: writes probe-<timestamp>.csv next to
  this script and prints the summary.

  The bar for "fixed": dedicated VRAM flat (+/-300 MiB) across 10 toggles,
  no 'video memory over budget' warning, no fps collapse on menu exit.

.PARAMETER GameDir     Starfield install folder (ReShade.log lives there).
.PARAMETER IntervalSec Sample interval (default 2).
.PARAMETER OutDir      Where the CSV goes (default: this script's folder).
.PARAMETER NoCounters  Skip per-process GPU counters (nvidia-smi only fallback)
.PARAMETER DurationSec Headless mode: when >0, auto-stop gracefully after N
  seconds (or once the game has been gone for 90s), writing the CSV + summary
  without needing a console or Ctrl+C. Use this for remote ssh deploys.
#>
[CmdletBinding()]
param(
  [Parameter(Mandatory=$true)][string]$GameDir,
  [int]$IntervalSec = 2,
  [string]$OutDir = $PSScriptRoot,
  [int]$DurationSec = 0,
  [switch]$NoCounters
)

$ErrorActionPreference = 'Continue'
$freezeLog = Join-Path $env:USERPROFILE 'Documents\My Games\Starfield\SFSE\Logs\StarfieldFreezeFix.log'
$reshadeLog = Join-Path $GameDir 'ReShade.log'
$crashLog  = Join-Path $GameDir 'RenoDX-DLSS5-crash.log'
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$csvPath = Join-Path $OutDir "probe-$stamp.csv"

# ---- file tailer state (offset per file; handles truncation/rotation) ----
$tailState = @{}
# initialize offsets at EOF: capture only events DURING the probe, not history
foreach ($p in @($freezeLog, $reshadeLog, $crashLog)) {
  if (Test-Path $p) { try { $tailState[$p] = (Get-Item $p).Length } catch {} }
}
function Read-NewLines([string]$path) {
  if (-not $path -or -not (Test-Path $path)) { return @() }
  try {
    $len = (Get-Item $path).Length
    $start = $tailState[$path]
    if ($null -eq $start -or $len -lt $start) { $start = 0 }   # new or truncated
    if ($len -eq $start) { $tailState[$path] = $len; return @() }
    $fs = [System.IO.File]::Open($path,'Open','Read','ReadWrite')
    try {
      $fs.Seek($start,'Begin') | Out-Null
      $sr = New-Object System.IO.StreamReader($fs)
      $txt = $sr.ReadToEnd(); $sr.Close()
      $tailState[$path] = $fs.Length
      return $txt -split "`r?`n" | Where-Object { $_ }
    } finally { $fs.Dispose() }
  } catch { return @() }
}

# ---- running state parsed from logs ----
$state = @{ nrState='?'; nrReason='?'; fps='?'; ngxCreates=0; warns=@(); memLines=@() }
$ngxCreateTimes = @()   # timestamps of NGX create events (auto toggle markers)

function Poll-Logs {
  foreach ($l in (Read-NewLines $freezeLog)) {
    if ($l -match 'NGX create (\d+)') { $state.ngxCreates = [int]$Matches[1]; $ngxCreateTimes += (Get-Date) }
    elseif ($l -match 'WARNING(.*)')  { $state.warns += ("{0} WARNING{1}" -f (Get-Date -Format 'HH:mm:ss'), $Matches[1]) }
    elseif ($l -match 'memory \(every 5 minutes\)(.*)') { $state.memLines += ("{0}{1}" -f (Get-Date -Format 'HH:mm:ss'), $Matches[1]) }
  }
  foreach ($l in (Read-NewLines $reshadeLog)) {
    if ($l -match 'NR-VERDICT v3 state=(\S+).*?reason=(\S+)') { $state.nrState = $Matches[1]; $state.nrReason = $Matches[2] }
    elseif ($l -match 'fps=([\d.]+)') { $state.fps = $Matches[1] }
  }
  foreach ($l in (Read-NewLines $crashLog)) {
    if ($l -match 'first-chance|unclean') { $state.warns += ("{0} CRASHLOG: {1}" -f (Get-Date -Format 'HH:mm:ss'), $l.Substring(0,[Math]::Min(160,$l.Length))) }
  }
}

# ---- samplers ----
function Get-StarfieldPid {
  $p = Get-Process -Name 'Starfield' -ErrorAction SilentlyContinue | Select-Object -First 1
  if ($p) { return $p.Id } else { return $null }
}

function Get-ProcVramMiB([int]$procId) {
  # per-process dedicated + shared VRAM via GPU Process Memory counters
  try {
    $ded = (Get-Counter "\GPU Process Memory(pid_$procId(Local))\Dedicated Usage" -ErrorAction Stop).CounterSamples[0].RawValue
    $sh  = (Get-Counter "\GPU Process Memory(pid_$procId(Local))\Shared Usage"  -ErrorAction Stop).CounterSamples[0].RawValue
    return @{ ded = [math]::Round($ded/1MB); shared = [math]::Round($sh/1MB) }
  } catch { return $null }
}

function Get-GpuSmiMiB {
  try {
    $o = & nvidia-smi --query-gpu=memory.used,utilization.gpu --format=csv,noheader,nounits 2>$null
    if ($o) { $p = $o -split ','; return @{ used=[int]$p[0].Trim(); util=[int]$p[1].Trim() } }
  } catch {}
  return $null
}

function Get-CommitGB {
  try {
    $os = Get-CimInstance Win32_OperatingSystem
    return [math]::Round(($os.TotalVirtualMemorySize - $os.FreeVirtualMemory)/1MB, 1)
  } catch { return $null }
}

# ---- main loop ----
Write-Host "Probe -> $csvPath"
Write-Host "Press ENTER at each menu open/close to mark a toggle. Ctrl+C to stop."
$markers = @()   # hashtables: @{t=DateTime; label=string}
$markers += @{ t=(Get-Date); label='probe-start' }
$lastNgxCount = 0
$rows = New-Object System.Collections.Generic.List[object]
$stop = $false
$deadline = if ($DurationSec -gt 0) { (Get-Date).AddSeconds($DurationSec) } else { $null }
$goneCount = 0; $goneLimit = [math]::Ceiling(90 / [Math]::Max(1,$IntervalSec))

try {
  while (-not $stop) {
    Start-Sleep -Seconds $IntervalSec
    Poll-Logs

    # auto-mark each NGX create as a toggle (reset-aware: a game restart renumbers from 1)
    if ($state.ngxCreates -lt $lastNgxCount) { $lastNgxCount = $state.ngxCreates }
    if ($state.ngxCreates -gt $lastNgxCount) {
      for ($i = $lastNgxCount + 1; $i -le $state.ngxCreates; $i++) {
        $markers += @{ t=(Get-Date); label="ngx-create-$i" }
        Write-Host ("[mark] NGX create #{0} at {1:HH:mm:ss}" -f $i, (Get-Date)) -ForegroundColor Yellow
      }
      $lastNgxCount = $state.ngxCreates
    }

    # manual ENTER marker (non-blocking)
    try {
      if ([Console]::KeyAvailable) {
        $k = [Console]::ReadKey($true)
        if ($k.Key -eq 'Enter') {
          $markers += @{ t=(Get-Date); label='manual-toggle' }
          Write-Host "[mark] manual toggle at $(Get-Date -Format 'HH:mm:ss')" -ForegroundColor Cyan
        } elseif ($k.Key -eq 'Q') { $stop = $true }
      }
    } catch {}

    $pidSf = Get-StarfieldPid
    $pv = if ($pidSf -and -not $NoCounters) { Get-ProcVramMiB $pidSf } else { $null }
    $smi = Get-GpuSmiMiB
    $commit = Get-CommitGB

    $rows.Add([pscustomobject]@{
      ts            = (Get-Date -Format 'yyyy-MM-dd HH:mm:ss')
      game_running  = [bool]$pidSf
      sf_ded_mib    = if ($pv) { $pv.ded } else { '' }
      sf_shared_mib = if ($pv) { $pv.shared } else { '' }
      gpu_used_mib  = if ($smi) { $smi.used } else { '' }
      gpu_util_pct  = if ($smi) { $smi.util } else { '' }
      commit_gb     = if ($null -ne $commit) { $commit } else { '' }
      fps_last      = $state.fps
      nr_state      = $state.nrState
      nr_reason     = $state.nrReason
      ngx_creates   = $state.ngxCreates
    })
    if ($rows.Count % 15 -eq 0) { Write-Host "." -NoNewline }

    # headless auto-stop conditions
    if ($deadline -and (Get-Date) -gt $deadline) {
      $markers += @{ t=(Get-Date); label='duration-end' }; $stop = $true
    }
    if ($deadline) {
      if (-not $pidSf) { $goneCount++ } else { $goneCount = 0 }
      if ($goneCount -ge $goneLimit) {
        $markers += @{ t=(Get-Date); label='game-gone-90s' }; $stop = $true
      }
    }
  }
} finally {
  $markers += @{ t=(Get-Date); label='probe-end' }
  $rows | Export-Csv -Path $csvPath -NoTypeInformation
  Write-Host ""
  Write-Host "CSV written: $csvPath ($($rows.Count) samples)"

  # ---- summary ----
  Write-Host ""
  Write-Host "=== PROBE SUMMARY ==="
  Write-Host ("NR state last seen: {0} ({1})   NGX creates: {2}" -f $state.nrState, $state.nrReason, $state.ngxCreates)
  $dedRows = $rows | Where-Object { $_.sf_ded_mib -ne '' }
  if ($dedRows.Count -ge 2) {
    $first = [int]$dedRows[0].sf_ded_mib; $last = [int]($dedRows[-1]).sf_ded_mib
    $max = ($dedRows | ForEach-Object { [int]$_.sf_ded_mib } | Measure-Object -Maximum).Maximum
    Write-Host ("Starfield dedicated VRAM: start {0} MiB -> end {1} MiB (peak {2} MiB); net {3:+;-} MiB" -f $first, $last, $max, ($last-$first))
  } else {
    $gpuRows = $rows | Where-Object { $_.gpu_used_mib -ne '' }
    if ($gpuRows.Count -ge 2) {
      $first=[int]$gpuRows[0].gpu_used_mib; $last=[int]($gpuRows[-1]).gpu_used_mib
      Write-Host ("Whole-GPU memory.used: start {0} MiB -> end {1} MiB (per-process counters unavailable; includes other apps)" -f $first,$last)
    } else { Write-Host "No VRAM samples captured -- was the game running?" }
  }
  Write-Host ""
  Write-Host "--- per-segment deltas between toggle markers (dedicated MiB) ---"
  for ($i=1; $i -lt $markers.Count; $i++) {
    $a = $markers[$i-1]; $b = $markers[$i]
    $seg = $rows | Where-Object { $_.ts -ge $a.t.ToString('yyyy-MM-dd HH:mm:ss') -and $_.ts -le $b.t.ToString('yyyy-MM-dd HH:mm:ss') -and $_.sf_ded_mib -ne '' }
    if ($seg) {
      $d = [int]($seg[-1]).sf_ded_mib - [int]($seg[0]).sf_ded_mib
      $flag = if ($d -gt 300) { '  <== RATCHET' } elseif ($d -lt -300) { '  (freed)' } else { '' }
      Write-Host ("{0,-16} -> {1,-16}  {2,4} samples  delta {3,+6} MiB{4}" -f $a.label, $b.label, $seg.Count, $d, $flag)
    }
  }
  if ($state.warns.Count) {
    Write-Host ""; Write-Host "--- warnings/crash events seen ---"
    $state.warns | ForEach-Object { Write-Host $_ }
  }
  Write-Host ""
  Write-Host "Bar for 'fixed': per-toggle deltas within +/-300 MiB across ~10 toggles, no over-budget warning."
}
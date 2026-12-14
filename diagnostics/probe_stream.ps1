# Headless streaming probe for the Starfield DLSS5 menu-cycle VRAM ratchet.
# Appends one CSV row per sample IMMEDIATELY (survives sudden disconnect).
# Runs until -DurationSec elapses or the game has been gone for 90s.
# stdout shows live one-line status + toggle/warning events (for the ssh tailer).
[CmdletBinding()]
param(
  [Parameter(Mandatory=$true)][string]$GameDir,
  [string]$CsvPath,
  [int]$IntervalSec = 2,
  [int]$DurationSec = 2400
)
$ErrorActionPreference = 'Continue'
if (-not $CsvPath) { $CsvPath = Join-Path $env:TEMP ("probe-" + (Get-Date -Format 'yyyyMMdd-HHmmss') + ".csv") }
$freezeLog = Join-Path $env:USERPROFILE 'Documents\My Games\Starfield\SFSE\Logs\StarfieldFreezeFix.log'
$reshadeLog = Join-Path $GameDir 'ReShade.log'
$crashLog  = Join-Path $GameDir 'RenoDX-DLSS5-crash.log'

# incremental CSV writer (ASCII, flush every row)
$sw = New-Object System.IO.StreamWriter($CsvPath, $false, [System.Text.Encoding]::ASCII)
$sw.AutoFlush = $true
$sw.WriteLine('ts,sf_ded_mib,sf_shared_mib,gpu_used_mib,gpu_util_pct,commit_gb,fps_last,nr_state,ngx_creates')

# log tailer (offsets init at EOF; share mode ReadWrite survives live loggers)
$tailState = @{}
foreach ($p in @($freezeLog, $reshadeLog, $crashLog)) {
  if (Test-Path $p) { try { $tailState[$p] = (Get-Item $p).Length } catch {} }
}
function Read-NewLines([string]$path) {
  if (-not $path -or -not (Test-Path $path)) { return @() }
  try {
    $len = (Get-Item $path).Length
    $start = $tailState[$path]
    if ($null -eq $start -or $len -lt $start) { $start = 0 }
    if ($len -eq $start) { return @() }
    $fs = [System.IO.File]::Open($path,'Open','Read','ReadWrite')
    try {
      [void]$fs.Seek($start,'Begin')
      $sr = New-Object System.IO.StreamReader($fs)
      $txt = $sr.ReadToEnd(); $sr.Dispose()
      $tailState[$path] = $fs.Length
      return $txt -split "`r?`n" | Where-Object { $_ }
    } finally { $fs.Dispose() }
  } catch { return @() }
}

$ngxCount = 0; $nrState = '?'; $fps = '?'
$deadline = (Get-Date).AddSeconds($DurationSec)
$goneCount = 0; $goneLimit = [math]::Ceiling(90 / [Math]::Max(1, $IntervalSec))
$seenGame = $false
$n = 0
Write-Output ("PROBE-START csv=" + $CsvPath + " deadline=" + $deadline.ToString('HH:mm:ss'))
try {
  while ((Get-Date) -lt $deadline) {
    Start-Sleep -Seconds $IntervalSec
    # events from FreezeFix guard + ReShade telemetry + crash journal
    foreach ($l in (Read-NewLines $freezeLog)) {
      if ($l -match 'NGX create (\d+)') {
        if ([int]$Matches[1] -gt $ngxCount) {
          Write-Output ("EVT " + (Get-Date -Format 'HH:mm:ss') + " TOGGLE ngx-create #" + $Matches[1] + " | " + $l.Substring(0, [Math]::Min(120, $l.Length)))
        }
        $ngxCount = [Math]::Max($ngxCount, [int]$Matches[1])
      }
      elseif ($l -match 'WARNING') { Write-Output ("EVT " + (Get-Date -Format 'HH:mm:ss') + " WARN " + $l.Substring(0, [Math]::Min(160, $l.Length))) }
      elseif ($l -match 'memory \(every 5 minutes\)') { Write-Output ("EVT " + (Get-Date -Format 'HH:mm:ss') + " MEM5 " + $l.Substring(0, [Math]::Min(200, $l.Length))) }
    }
    foreach ($l in (Read-NewLines $reshadeLog)) {
      if ($l -match 'NR-VERDICT v3 state=(\S+)') { $nrState = $Matches[1]; Write-Output ("EVT " + (Get-Date -Format 'HH:mm:ss') + " NR-VERDICT state=" + $nrState) }
      elseif ($l -match 'fps=([\d.]+)') { $fps = $Matches[1] }
    }
    foreach ($l in (Read-NewLines $crashLog)) {
      if ($l -match 'first-chance|unclean') { Write-Output ("EVT " + (Get-Date -Format 'HH:mm:ss') + " CRASHLOG " + $l.Substring(0, [Math]::Min(160, $l.Length))) }
    }
    # samples
    $p = Get-Process -Name 'Starfield' -ErrorAction SilentlyContinue | Select-Object -First 1
    $ded = ''; $sh = ''
    if ($p) {
      # instance names look like pid_<id>_luid_0x..._phys_0 (one per adapter/LUID); sum them
      try {
        $pat = '^pid_' + $p.Id + '_luid_'
        $cs = (Get-Counter '\GPU Process Memory(*)\Dedicated Usage','\GPU Process Memory(*)\Shared Usage' -ErrorAction Stop).CounterSamples | Where-Object { $_.InstanceName -match $pat }
        $d1 = ($cs | Where-Object { $_.Path -match 'Dedicated' } | Measure-Object -Property RawValue -Sum).Sum
        $s1 = ($cs | Where-Object { $_.Path -match 'Shared' }   | Measure-Object -Property RawValue -Sum).Sum
        $ded = [math]::Round($d1 / 1MB); $sh = [math]::Round($s1 / 1MB)
      } catch {}
    }
    $used = ''; $util = ''
    try {
      $o = & nvidia-smi --query-gpu=memory.used,utilization.gpu --format=csv,noheader,nounits 2>$null
      if ($o) { $q = $o -split ','; $used = $q[0].Trim(); $util = $q[1].Trim() }
    } catch {}
    $commit = ''
    try {
      $os = Get-CimInstance Win32_OperatingSystem
      $commit = [math]::Round(($os.TotalVirtualMemorySize - $os.FreeVirtualMemory) / 1MB, 1)
    } catch {}
    $n++
    $sw.WriteLine((Get-Date -Format 'yyyy-MM-dd HH:mm:ss') + "," + $ded + "," + $sh + "," + $used + "," + $util + "," + $commit + "," + $fps + "," + $nrState + "," + $ngxCount)
    if ($n % 15 -eq 0) { Write-Output ("SAMP " + (Get-Date -Format 'HH:mm:ss') + " n=" + $n + " ded=" + $ded + " sh=" + $sh + " gpu=" + $used + " commit=" + $commit + " fps=" + $fps + " nr=" + $nrState + " ngx=" + $ngxCount) }
    # game-gone auto-stop (only AFTER the game was seen at least once, so a
    # probe launched before the next relaunch waits instead of dying)
    if ($p) { $seenGame = $true; $goneCount = 0 } elseif ($seenGame) { $goneCount++ }
    if ($goneCount -ge $goneLimit) { Write-Output "PROBE-STOP reason=game-gone-90s"; break }
  }
  if ((Get-Date) -ge $deadline) { Write-Output "PROBE-STOP reason=duration-end" }
} finally {
  $sw.Close()
  Write-Output ("PROBE-DONE rows=" + $n + " csv=" + $CsvPath)
}

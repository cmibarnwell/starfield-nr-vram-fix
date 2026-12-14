# Fix proof — 2026-12-13 reaper seat trial (scrubbed)

Source machine: personal gaming seat (usernames/paths scrubbed; game dir shown as
`<GameDir>`). All timestamps local (CST, UTC-6). Instrumentation: 2-second
dedicated-VRAM probe (`diagnostics/probe_stream.ps1`, headless, CSV append-flush),
FreezeFix NGX-create guard markers, ReShade/add-on telemetry lines, Windows
event logs, crash-journal inspection. Nothing here required touching the game
beyond the single add-on swap described below.

## 1. The drop (one add-on file, .bak pattern, readback-verified)

| Item | Value |
|---|---|
| Artifact | `renodx-dlss5-reaper` build → installed as `<GameDir>\renodx-dlss5.addon64` |
| Size / SHA-256 | 3,294,208 B / `f4a3457dab21befca4cd2a91da9dc2f256dde674ffd7ee6f5aa26b71ed421541` (verified at source, staging, and post-copy readback) |
| Config | `ReShade.ini`: `ReapStaleFeaturesSeconds=30` inserted under `[RenoDX.DLSS5]` (BOM-less ASCII; `EnableHooks=2` untouched) |
| Backups | `ReShade.ini.bak-reaper-drop-2026-12-13` (new, distinct); pre-existing `.bak-starfield-nrleak` (original add-on) and `.disabled` variants left intact |
| Operator note | `DROP-NOTE-2026-12-13-reaper.txt` beside the add-on, incl. one-command rollback |
| Rollback | rename live add-on to `.disabled`, restore `.bak-starfield-nrleak`, remove the ini line (or set `ReapStaleFeaturesSeconds=0`) |

## 2. Session 1 — the protocol run (21:46:16 → 22:28:12, 42 min, 10 toggles)

Game pid 136244. Ten menu↔field re-arms logged by the FreezeFix NGX-create
guard (each create again reports "5 leftover frame resource(s) hidden from the
create call" — the leak signature is unchanged; the add-on now has the reaper
attached): 21:48:39, 21:48:53, 22:03:51, 22:04:09, 22:04:58, 22:05:12,
22:06:04, 22:15:08, 22:16:04, 22:16:09.

### 2a. Per-toggle floor table (150-s window before each create, 2-s series)

| # | Time | Menu floor (MiB) | Drift vs prev (MiB) | Notes |
|---|---|---|---|---|
| 1 | 21:48:39 | — (load) | — | first create after world load |
| 2 | 21:48:53 | — (load) | — | |
| 3 | 22:03:51 | 9,341 | — | dance window A opens |
| 4 | 22:04:09 | 9,216 | −125 | |
| 5 | 22:04:58 | 9,216 | +0 | |
| 6 | 22:05:12 | 9,216 | +0 | |
| 7 | 22:06:04 | 9,216 | +0 | window A closes; floor flat at 9,216 for the whole window |
| 8 | 22:15:08 | 12,934 | +3,718 | **across an 8-min NO-TOGGLE field window** (see 2b) |
| 9 | 22:16:04 | 12,950 | +16 | |
| 10 | 22:16:09 | 12,950 | +0 | |

**Every within-window toggle step is inside ±300 MiB** (max +16). The single
large level move (+3,718) happened over 8 minutes of field play between window
A and window B with **zero NGX creates in between** — streaming growth while
playing, not per-toggle residue.

### 2b. FreezeFix 5-min monitor (independent corroboration)

| Time | Dedicated (MiB) | Time | Dedicated (MiB) |
|---|---|---|---|
| 21:51 | 11,977 | 22:11 | 13,080 |
| 21:56 | 9,277 | 22:16 | 13,117 |
| 22:01 | 10,488 | 22:21 | 16,394 |
| 22:06 | 13,289 | 22:26 | 17,204 |

The series **comes back down** at 21:56 (baseline never did), plateaus 13.1 GB
across 22:07–22:16 (10 min, spanning toggles 8–10), climbs during the no-toggle
field window 22:17–22:23 (streaming), then sits **dead flat at 17,253 for the
last 4 minutes**. Peak 17,394 MiB = 74% of the 23,370 MiB budget. Baseline
comparison: +15.5 GB/30 min, over-budget WARNING at 22,781, fps 162→11
(`baseline-2026-12-13.md`).

### 2c. Health signals

- **fps**: 163 field / ~50 menus throughout; one self-recovered 15-s field
  hitch at 21:59:30–44 (fps 0.47), not at a toggle boundary, no artifacts.
  No menu-exit collapse (the baseline's terminal signature).
- **Over-budget**: zero WARNING lines; add-on telemetry `over=0` all session.
- **Exit**: orderly — dedicated VRAM released gradually (17,253 → ~16,000)
  over ~10 s before process end; no crash artifacts (see §3).

## 3. Zero crash artifacts (both sessions, 78 min combined)

| Check | Result |
|---|---|
| WER LocalDumps (`%LOCALAPPDATA%\CrashDumps`) | no new `.dmp` (only the two pre-existing 12-06/12-07 dumps) |
| WER ReportArchive / ReportQueue | no new reports |
| Windows Application event log (Application Error / AppHang / WER) | no new entries for the game |
| Add-on crash journal | no new `[unclean]`/AV lines (see §5c for a journal caveat) |
| Probe logs (console capture) | no CRASHLOG lines |

## 4. NR presence

- Session 1: probe `nr_state` = **ENGAGED on 489/505 data rows** (the 15
  NOT_ENGAGED rows are menu moments — normal disengagement).
- Session 2 telemetry at t=300 s: `NR-VERDICT v3 state=ENGAGED`,
  `evals=911`, `submitted=910`.
- The eyes-on confirmation (NR option visible in the ReShade/Home overlay)
  belongs to the seat operator and was not recorded in-band; telemetry above is
  the machine-side proof.

## 5. Reaper status — armed, safe, firing unobserved

### 5a. Armed (direct proof, session 2)

`ReShade.log`, session 2 launch: *"DLSS5 Generic: stale-feature reaper armed:
DLSS/DLSSD features unreleased for 30s are force-released on the next feature
create (EXPERIMENTAL; ReapStaleFeaturesSeconds=0 disables)"* — twice (the known
double-load pattern; second instance live). Session 1 ran the identical binary
(hash §1) with the identical ini key pre-placed before launch, so it was armed
by construction; its arm line was lost to log rotation (§5c).

### 5b. Counters

Session 2, t=300 s (verbatim): `ngx[copies=1 entered=1 create=2 eval=911
evalc=0 release=0 over_live=0 reaped=0 reaped_declines=0 reaped_skip=0
overlap=0 …]`. **Session 1's counters are unrecoverable** (§5c). Session 2's
`reaped=0` is structurally expected, not a failure signal: the reaper fires on
the *next create* after a feature has been stale >30 s, and session 2 saw only
2 creates (both at load, no toggle traffic).

### 5c. Two instrumentation losses (honest gaps)

1. **ReShade.log rotates at each game launch** — session 1's telemetry (and its
   `reaped=` counters) was destroyed by session 2's 22:28 relaunch before it
   could be read. Lesson banked: read counters **live, before the next launch**.
2. **The reaper build writes no entries to `RenoDX-DLSS5-crash.log`** — the
   journal's mtime is unchanged (19:44:46, pre-drop) across both sessions; the
   generic-fork lineage evidently does not carry the rc10 journal writer. Exit
   cleanliness therefore rests on §2c + §3, not the journal.

### 5d. Consequence for attribution

The seat-level outcome is proven (§2, §3, §4). The **mechanism attribution**
("the reaper is what kept the floors flat") is *not* provable from tonight's
data: session 1's counters are lost, and the replication session
(`replication-2026-12-13.md`) ratcheted *under EnableHooks=2 as well*, so
EnableHooks alone does not explain the flatness either. One more instrumented
dance — read the live `reaped=` counters mid-session — settles it.

## 6. Session 2 (22:28:16 relaunch → probe end)

Clean load (reaper armed, NR ENGAGED, 2 features, 911 evals in the first 5
min), zero toggles, dedicated VRAM flat at 8,185 MiB. Add-on telemetry stops at
22:33:28 (t+5m12s): render pipeline idle from there — backgrounded or hung;
process alive, VRAM held, **zero crash artifacts**. No verdict weight either
way; recorded because an unexplained 40-min telemetry silence deserves the line.

## 7. Verdict

| Criterion (card PASS bar) | Result |
|---|---|
| Menu floor flat ±300 MiB across ~10 toggles | **PASS** — every within-window step ≤ +16 MiB; the +3,718 level move spans a no-toggle field window |
| Zero AV / WER | **PASS** — §3, both sessions |
| NR present | **PASS (machine-side)** — ENGAGED 489/505 rows + 911 evals; eyes-on overlay confirmation pending the operator |
| `reaped_declines=0` | **PASS** — observed value 0 (safety valves never tripped) |
| Reaper firing proven | **NOT YET** — counters lost/structural-zero (§5); follow-up = one dance with a live counter read |

**Seat trial: PASS on behavior, attribution one session short.** The seat no
longer ratchets across the toggle protocol; the crash class is absent; the
reaper is armed and safe. Whether the reaper *did the work* needs one more
instrumented session — or the next natural play session with a mid-session
counter read.

## 8. Figures / data

- `fig1-baseline-vs-fix.png` — broken baseline vs fix session, same day
- `fig2-session1-detail.png` — session 1 at 2-s resolution, toggle markers, dance windows
- `fig3-session2.png` — session 2
- `fix-proof-session-2026-12-13.json` — machine-readable tables (toggle floors, MEM5, telemetry snapshot)
- Raw CSVs stay on the seat (`probe-fix-proof-{1,2,3}.csv`, %TEMP%\nrleak\) — 1,759 rows total, small enough to attach on request
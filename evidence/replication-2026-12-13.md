# Replication session 2026-12-13 (sessions 2+3) — ratchet reproduced; mechanism found inside the hook-stack detour

Follow-up to `verify-session-2026-12-13.md` (the EnableHooks=2 partial-fix verdict).
Two more instrumented sessions on the same machine, then the A/B arm was armed.

Config throughout: `EnableHooks=2`, NR ENGAGED (telemetry), HDR on, 32:9 ultrawide.
Versions: Starfield 1.16.244, RTX 4090, DLSS-AiO-Swapper 3.0.18 native route,
ReShade 6.8.0.2155, renodx-dlss5 v8.5.0-rc10, renodx-starfield v0.2026.1112.413,
StarfieldFreezeFix 1.6.2; VRAM budget 23,370 MB dedicated.

## Session 2 — full ratchet reproduction (92.6 min, clean exit, zero AV)

Fresh process at 17:59:58 (1,711 MiB main menu). Probe windows 2+3 (2 s sampling,
per-process dedicated+shared summed across dual-LUID instances).

Plateau structure (ded MiB, state classified by fps telemetry):

| Window | State | Duration | Dedicated min/med/max |
|---|---|---|---|
| 18:23-18:30 | menu | 7.9 m | 10,314 dead flat |
| 18:31-18:47 | menu | 15.9 m | 9,933 / 10,314 / 11,469 |
| 18:47-18:50 | field | 3.0 m | 10,989 / 12,166 / 14,192 |
| 18:50-19:16 | menu | 26.5 m | 10,314 / 11,719 / 12,622 |
| 19:17-19:19 | field | 2.9 m | 11,787 / 13,554 / 15,624 |
| 19:20-19:27 | menu | 7.4 m | 11,787 / 11,856 / 16,682 |
| 19:29-19:32 | field | 3.1 m | 17,488 / 20,062 / 20,760 — SPIRAL, user quit |

- Menu-floor steps: 10,314 -> 11,719 (**+1,405 MiB** after the 18:47 field
  excursion) -> 11,787 (+68). Final excursion peaked +8.9 GB over the previous
  field peak and never came back.
- Endgame (30 s samples): 19:29:04 ded 20,118 / shared 1,186 / fps 179.84 ->
  19:30:06 shared **2,751** / fps 44.76 -> 19:30:37 fps **10.29** -> 19:31-19:32
  ded pinned 20,062, whole-GPU 22.7k (97% of budget), fps 31.6 -> user quit 19:32.
- Exit: journal `[exit] up_ms=5553781 process-exit` — 92.6 min, zero first-chance
  AVs, zero WER 1000/1002. Third consecutive AV-free session under EnableHooks=2.

Hook-stack counters during the session (add-on telemetry, ReShade.log):

| Time | ngx create | ngx release | gap | own_mib live |
|---|---|---|---|---|
| 19:06 | 11 | 4 | 7 | 675 |
| 19:21 | 15 | 7 | **8** | **0** (reclaimed on idle) |

`vram_mib[local=11671/23370 nonlocal=395]` matches the counter series within
~50 MiB. `native_seh_faults=0 hook_exceptions=0` throughout.

## Session 3 — the mechanism, caught (12 min, 4 NGX creates, clean exit for the flip)

FreezeFix log lines (verbatim, scrubbed; log rotates at each launch — these are
the first markers ever captured mid-investigation):

```
NGX create guard installed in sl.common.dll at 00007FF898B50000 (active once Streamline loads NGX)
NGX create guard active: sl.common.dll creates DLSS features through the guard (NGX at _nvngx.dll+0x68540)
NGX create 1 (feature 1): 5 leftover frame resource(s) hidden from the create call
    (CreateFeature is detoured to renodx-dlss5.addon64+0x14AB0)
... (creates 2, 3, 4 at 19:42:09, 19:42:32, 19:44:25 — same line each time)
renodx-dlss5.addon64 loaded at 00007FF878A40000
renodx-dlss5.addon64 unloaded from 00007FF878A40000        <- 0.85 s later
renodx-dlss5.addon64 loaded at 00007FF876BE0000             <- double-load at launch
renodx-dlss5 at ...: 4 "ExposureTexture" reads found (expected 1); no patch applied
memory (every 5 minutes): 19:38 ded 1,666 -> 19:43 ded 11,041 (peak 13,243)
```

## Interpretation

- **The leak carrier is now named**: every menu->game re-arm runs `CreateFeature`
  through a detour inside `renodx-dlss5.addon64+0x14AB0`, and each call hides
  **5 frame resources from the game's create/release accounting** — the game's
  cleanup never sees them. 4 creates in 12 min = 20 orphaned frame resources;
  the create/release gap (7 -> 8) grew with the field cycles in session 2.
- Residue scale fits: at 7680x2160, five full-frame resources (color/depth/
  motion/velocity/exposure class) are plausibly ~1-1.5 GB per cycle — matching
  the measured +1,405 MiB menu-floor step after the 18:47 excursion.
- NR neural allocations are NOT the carrier: the baseline ratcheted with NR off,
  `own_mib` reclaims to 0 on idle, and the ratchet reproduced with NR ENGAGED.
- EnableHooks=2 kills the AV class (3 clean sessions: ~67 / ~93 / 12 min, zero
  AV/dumps/WER) but does nothing to the detour leak.
- **A/B arm armed 19:50** (add-on renamed `.disabled`, backup kept): with the
  detour gone, the menu floor should stay flat over ~10 toggles if the diagnosis
  is right. Result goes in the next evidence file.

## Named limits

- The FreezeFix log **rotates at each launch** — sessions 1+2's exact NGX-create
  timestamps are unrecoverable (counters + plateau structure stand as the
  record). Protocol fix: read the log at every game exit, before the next launch.
- Session 2's field excursions changed areas, so per-cycle GB includes area
  density; the A/B session's same-area menu cycles separate the two.
- ReShade.log holds one session (truncated at each launch); session 2's key
  telemetry numbers are captured above before the overwrite.
- Contamination audit: clean — no foreign-GPU-client windows in any probe file
  (whole-GPU-minus-Starfield delta stays at the 3.0-3.3 GB baseline).

## Replication tally

| Session | Length | NR | Ratchet | AV class |
|---|---|---|---|---|
| Baseline (EnableHooks=1) | ~28 m | OFF | YES (7.2->22.8 GB) | YES — AV @ 3.7 min |
| 1 (EnableHooks=2) | ~67 m | ENGAGED | YES (6.1->20.3 GB, spill 3.8 GB) | none |
| 2 (EnableHooks=2) | ~92.6 m | ENGAGED | YES (1.7->20.1 GB, spiral 19:31) | none |
| 3 (EnableHooks=2) | 12 m | ENGAGED | short run — 4 creates banked | none |

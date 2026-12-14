# Verification session 2026-12-13 — EnableHooks=2 fix: PARTIAL (AV crash class dead, VRAM ratchet survives)

Instrumented test session on the affected machine (4090, Starfield + DLSS-AiO swapper +
ReShade route + NR ENGAGED), ~67 minutes of play, probe = `diagnostics/probe_stream.ps1`
(2 s sampling, per-process dedicated+shared VRAM summed across dual-LUID instances,
whole-GPU nvidia-smi, system commit, fps from ReShade telemetry).

Config at test time: `EnableHooks=2` (the fix, verified in place before launch), NR
telemetry `ENGAGED` for the entire session, HDR on, 32:9 ultrawide.

## Verdict vs the pass bar

| Bar | Result |
|---|---|
| Dedicated VRAM flat +/-300 MiB over ~10 toggles | **FAIL** — floor ratcheted 6,130 -> 20,315 MiB; menu plateaus climbed 10,044 -> 13,084 -> 14,732 MiB |
| No over-budget warning / spill | **FAIL** — shared-GPU spill 611 -> 3,794 MiB at 17:58; whole-GPU peaked 23,073 MiB vs 23,370 budget (98.7%) |
| No fps collapse | **FAIL** — 162-class menu fps collapsed to 22.85 at 17:58 (death spiral), session ended in a restart |
| AV crash class (renodx-dlss5.addon64 AV, baseline ~3.7 min) | **PASS** — NR ENGAGED ~67 min, zero AV crashes, no WER 1000/1002 events, no crash dump. Journal proof: pid 47832 `[exit] up_ms=4026016 process-exit` with clean `detach:begin/end`, `ends=logged`, no first-chance entries (the journal's AV first-chances at +0x6d2c1/+0x6d243 all belong to older pre-fix pids). |

Net: the fix roughly DOUBLED time-to-collapse (~28 min baseline -> ~67 min) and killed
the AV crash class, but the per-toggle VRAM ratchet itself survives it.

## Key curve points (local time, dedicated MiB / shared MiB / commit GB / fps)

Session 1 (16:52 launch -> 17:59 process end):

```
16:56  6,130 /  412 / 39.9 / -      probe start (main menu)
16:58  9,325 /  428 / 42.9 /  59    first field load (world streaming, legit)
17:02  9,340 /  428 / 43.2 /  61    field plateau ~4.5 min (stable)
17:03  7,749 /  428 / 41.7 /  80    menu exit RELEASES (-1.6 GB)
17:04 11,624 /  481 / 45.4 /  61    field re-entry
17:06 13,711 /  607 / 48.2 /  56    field peak
17:09 10,044 /  481 / 44.3 / 107    menu plateau (10.5 min, dead flat)
17:20 10,044 -> 13,732              field re-entry (new area)
17:27 16,595 /  609 / 51.5 /  61    denser area; brief spill blip
17:36 17,481 /  484 / 51.7 /  58    still climbing
17:39 18,498 /  610 / 53.8 /  56    approach to budget
17:58 20,315 / 3,794 / 58.0 / 22.85 DEATH SPIRAL: over-budget, spill x6, fps collapse
18:00 (process end — user-initiated after stutter; NO crash dump, NO WER event)
```

Session 2 (17:59:58 relaunch, still running at capture end):

```
18:00  1,711 /  278 / 35.0 / 146    fresh process at main menu (restart clears VRAM)
18:01  7,409 /  324 / 40.9 / 146    world load, NR ENGAGED again
```

## What this proves / does not prove

- PROVES: the ratchet is NOT primarily the neural-rendering allocations (baseline session
  had NR OFF entirely and still ratcheted) and NOT solely the EnableHooks=1 Streamline
  hook path (fix applied, ratchet still ran). The carrier is the DLSS feature re-arm
  lifecycle itself on this stack — every menu<->game cycle leaves a residue that later
  cycles fail to reclaim.
- PROVES: EnableHooks=2 eliminated the save-load / NR-engaged AV crash class
  (renodx-dlss5.addon64 AV at ~3.7 min baseline) — 67 min NR-ENGAGED, no AV, no dump.
- DOES NOT PROVE (yet): whether the residue lives in the closed-source ReShade add-on
  hook stack or in the base game's own menu/DLSS path (Windows already logged
  RADAR_PRE_LEAK_64 for Starfield.exe on 12-03, before any of this tooling).
  => Next arm: A/B with the add-on disabled (same probe, same routine). If the floor
  still ratchets, the residual is the base game and the only honest remedies are
  restart-per-sitting discipline, area/preset headroom, or waiting on a game-side fix.

## Method notes for replicators

- GPU Process Memory counter instances on this box are named `pid_<id>_luid_0x..._phys_0`
  (one per LUID — two on the test box); sum ALL instances of the pid, or you undercount.
- The FreezeFix log is write-locked while the game runs; live-tailing it fails silently.
  Read it after the game exits. The probe therefore relies on its own 2 s VRAM series for
  in-session curve and joins toggle markers from the log afterwards.
- Whole-GPU `nvidia-smi` memory.used tracks the process series closely here because the
  game is the dominant GPU client; keep per-process as the primary metric.

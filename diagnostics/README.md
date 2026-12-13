# diagnostics/ — proving the ratchet on your machine

## `toggle_probe.ps1` — instrumented toggle session

Samples Starfield's **per-process dedicated VRAM** (Windows GPU Process Memory
counters), whole-GPU memory (nvidia-smi), and system commit every 2 s; captures
StarfieldFreezeFix / ReShade / crash-log events live; marks toggles automatically
(each NGX `CreateFeature` the FreezeFix guard logs = one menu→game DLSS re-arm)
and on ENTER. Ctrl+C → CSV + per-segment delta summary.

### Protocol (the measurement session)

1. Game **closed**. Open a PowerShell window:
   ```powershell
   cd <this folder>
   .\toggle_probe.ps1 -GameDir "E:\SteamLibrary\steamapps\common\Starfield"
   ```
   Wait for `Probe -> ...csv`. (If per-process counters are unavailable on your
   build, add `-NoCounters` — you still get whole-GPU memory + all log events.)
2. Launch Starfield **exactly as you normally do** (SFSE loader, your HOTAS
   stack, etc.). Do not change any settings.
3. Play your normal routine for ~15–20 minutes: load a save → play a couple of
   minutes → **open a menu** (inventory/options) → **close it** → fast travel →
   open/close options again → … **~10 toggles total**. Press **ENTER** in the
   probe window at every menu open *and* close (optional — NGX creates are
   auto-marked; manual marks help for menus that don't re-create DLSS).
4. Quit the game normally. Ctrl+C the probe. Read the summary.

### Reading the result

- **Baseline (broken) behavior to beat:** dedicated VRAM climbing ~0.5–4 GB per
  5-minute window, `RATCHET` flags between segments, an over-budget WARNING near
  the end, fps collapse on the last menu exit (see
  `../evidence/baseline-2026-12-13.md`).
- **Fixed:** per-toggle deltas within **±300 MiB**, no WARNING, no CRASHLOG line.
- The `nr_state` column tells you whether the neural model ever engaged
  (`ON`/`OFF` + reason). Baseline runs had it `OFF` the whole time while the
  ratchet still happened — if yours does the same, the ratchet is the DLSS
  re-arm lifecycle, not the neural allocations.

### A/B arm (if the ratchet survives the fix)

Rename `renodx-dlss5.addon64` → `renodx-dlss5.addon64.disabled` (game closed),
repeat the protocol. Flat → the hook stack's DLSS lifecycle carries the leak
(report upstream to the RenoDX channel with your probe CSV + FreezeFix log).
Still ratchets without the add-on → it's the game's own menu/DLSS leak; the
mitigation set in the top-level README is the ceiling (texture/resolution
headroom, DLSS preset, restart-per-sitting, NR-off-before-quit).

### Files the probe reads (all read-only)

| File | What it gives |
|---|---|
| `Documents\My Games\Starfield\SFSE\Logs\StarfieldFreezeFix.log` | NGX create events (toggle markers), 5-min memory lines, over-budget WARNINGs |
| `<GameDir>\ReShade.log` | NR-VERDICT state/reason, fps telemetry |
| `<GameDir>\RenoDX-DLSS5-crash.log` | first-chance AV / unclean-exit lines (crash evidence) |
| nvidia-smi + GPU Process Memory counters | VRAM/commit time series |
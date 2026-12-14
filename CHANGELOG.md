# Changelog

## 0.1.1 — 2026-12-13 (verification session)

- VERDICT on the EnableHooks=2 fix: PARTIAL. Instrumented 67-min session (NR ENGAGED
  throughout): AV crash class eliminated (baseline ~3.7 min AV -> zero AV/dumps in 67
  min), time-to-collapse roughly doubled (~28 -> ~67 min), but the per-toggle VRAM
  ratchet SURVIVES — floor 6,130 -> 20,315 MiB, over-budget spill 611 -> 3,794 MiB,
  fps collapse 162 -> 22.85 at the 17:58 death spiral, session ended in user restart.
  Full curves + method notes: evidence/verify-session-2026-12-13.md.
- Added diagnostics/probe_stream.ps1: headless 2 s streaming sampler for remote
  deploys (append-flushed CSV survives disconnects; per-process VRAM summed across
  dual-LUID counter instances pid_<id>_luid_..._phys_N; auto-stop on game-exit or
  duration cap). Used for all verification data above.
- toggle_probe.ps1: added -DurationSec headless auto-stop mode (same rationale).
- Next arm queued: A/B with the ReShade add-on disabled to separate closed-source hook
  stack residue from the base game's own menu/DLSS leak (RADAR_PRE_LEAK_64 precedent).

## 0.1.0 — 2026-12-13

- Baseline diagnosis from a live instrumented session (Starfield 1.16.244,
  RTX 4090, 7680×2160 HDR, DLSS-AiO-Swapper 3.0.18 native route, ReShade
  6.8.0.2155, renodx-dlss5 v8.5.0-rc10, renodx-starfield v0.2026.1112.413):
  - Measured dedicated-VRAM ratchet 7,231 → 22,781 MiB in ~28 min with the NR
    stack installed; over-budget warning coincides with fps collapse
    (162 → 11 fps) on a menu→game transition.
  - Ratchet occurs with the NR neural model OFF (`evals=0`, `own_mib=0`):
    the DLSS feature re-arm lifecycle + hook stack is the carrier, not the
    neural allocations themselves.
  - ~10 NGX `CreateFeature` events in 35 min, each leaving 5 leftover frame
    resources (FreezeFix NGX-create guard observations).
  - Crash classes catalogued: AV inside `renodx-dlss5.addon64+0x6d2c1` with
    `nr:eval-engaged` (3.7 min in); `ntdll.dll` AV `0xc0000005` @ ~0x1c8d4
    (menu-exit class); AppHang + nvlddmkm TDR bursts; OS-level
    `RADAR_PRE_LEAK_64` (base-game component).
  - Config defect found: `EnableHooks=1` (Streamline; documented save-load
    crash class on Starfield) where the pinned-good config is `2` (NGX-only).
- `fix/apply-enablehooks2.ps1`: backup + set + verify + revert, refuses to run
  with the game up.
- `diagnostics/toggle_probe.ps1`: per-2s VRAM/commit/fps sampler with ENTER
  toggle markers, FreezeFix/ReShade/crash-log event capture, per-segment delta
  summary on exit.
- `evidence/baseline-2026-12-13.md`: scrubbed baseline dataset + analysis +
  named limits.
- Post-fix verification session: **pending** (needs the affected machine's
  owner to perform the toggle routine).
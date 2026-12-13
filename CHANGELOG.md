# Changelog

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
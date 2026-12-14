# UPSTREAM-PR.md — draft pull request

**Target:** `Yukikaze20170315/RenoDX-DLSS5-Generic` (the add-on's source home;
the patch applies to the v8.5dev line, `3a6cfc6` import). A working build was
verified against the unified-20261011 generic tree (same v8.5.0-rc10 lineage)
before submission; the diff itself is base-agnostic (identical anchors in both
trees).

**Status: READY-TO-SUBMIT — seat proof added 2026-12-13 (see below).
Submission still gated on the maintainer's license call + operator go.**

---

## Title

`Add opt-in stale-feature reaper: close the game's DLSS create/release accounting gap (Starfield VRAM ratchet)`

## Body

### The problem

Some games' DLSS wrappers create a feature and never release it. Field proof
(Starfield 1.16.244, RTX 4090, driver 617.42, NR add-on v8.5.0-rc10, 2026-12-13,
instrumented sessions):

- `ngx create=8 release=4 over_live=0` over 12 minutes — four features alive
  with no release in sight (not address reuse; `over_live=0`).
- One unreleased DLSS feature per menu↔field re-arm, each holding its frame
  resources. Dedicated VRAM floor ratchets +1,405 MiB per cycle and never
  comes back; endgame spills to shared memory, fps 162 → 10, crash.
- The create-vs-release counter gap is the trailhead: the game's accounting
  stops, the features (and their resources) stay alive inside NGX.

### The fix

New ini key, **default off**:

```ini
[RenoDX.DLSS5]
ReapStaleFeaturesSeconds=30
```

When a new feature create proves the game moved on, any recorded DLSS/DLSSD
handle older than the threshold (clamped 5–3600 s) that is **not the newest
recorded handle** is force-released through the same real export family/slot
the create came in on (D3D12 exports and the D3D11 bridge alike). Up to 8 per
sweep, 32 per session cap.

### Safety valves (all telemetry-visible)

1. **Evaluate decline.** A reaped handle's evaluate is declined lock-free
   (success, no NGX call) — the mirror is published *before* the real release,
   so a racing evaluate never enters a dying feature. Climbing
   `reaped_declines` = misfire: set the key to 0 and report.
2. **No double-free.** A late game `ReleaseFeature` for a reaped handle skips
   the real call.
3. **Newest-handle exclusion.** The current stream is never reaped.
4. **GPU-lease discipline.** Add-on-side state retires through the existing
   Forget/Retire paths (in-flight submissions drain on the done fence).
5. **Caps + logging.** 8/sweep, 32/session, one-shot cap log, per-reap log
   line naming the handle/family/slot.

Telemetry: `ngx[... reaped=N reaped_declines=N reaped_skip=N]` joins the
existing create/release/over_live counters.

### Verification plan (field)

PASS bar: menu VRAM floor flat ±300 MiB over 10 menu↔field toggles, zero AVs
(crash + leak classes both dead), `reaped_declines=0`. Session protocol and
baseline curves are in the companion repo
(`cmibarnwell/starfield-nr-vram-fix`, private → to be made public with the
maintainer's OK): `evidence/baseline-2026-12-13.md`,
`evidence/replication-2026-12-13.md`.

### Seat proof (2026-12-13)

First instrumented seat trial with the patched add-on installed
(`ReapStaleFeaturesSeconds=30`, 42-min session, 10 menu↔field toggles,
RTX 4090, 32:9 Ultra, NR stack active):

- Menu floors **flat within every dance window** (max within-window step
  +16 MiB; the one +3.7 GB level move spans an 8-minute no-toggle field
  window — streaming, not residue).
- **Zero AVs, zero WER reports, zero crash dumps, zero over-budget warnings**;
  peak 17,394 MiB = 74% of budget; no fps collapse; clean exit.
- NR **ENGAGED** 489/505 probe rows; telemetry `over=0` all session.
- Reaper **armed and safe** (`reaped_declines=0`, `reaped_skip=0`). Firing was
  *not observed*: the first session's counters were lost to add-on log rotation
  at relaunch, and the second session had no toggle traffic for the reaper to
  act on. Attribution therefore pending one more session with a live mid-session
  counter read — documented honestly in
  `evidence/fix-proof-session-2026-12-13.md` (companion repo).

### Notes for the maintainer

- The patch is ~290 added lines across `dlssnr.hpp` + `d3d11_bridge.hpp`;
  every hunk is anchored on existing v8.5.0-rc10 code (Register/Forget/hooks/
  config/telemetry). It also applies clean to the unified-20261011 generic
  tree (verified build, `BUILD_RC=0`).
- If a newer version already fixes the game-side leak, this becomes a
  version-pinning guide instead — the mechanism and evidence stand regardless.
- Happy to adjust to the project's conventions; the config key name, log
  wording, and cap values are all easy to change.
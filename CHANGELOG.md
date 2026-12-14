# Changelog

## 0.3.1 — 2026-12-14 (v1.0.0-rc2: manifest pre-state fix + dup-header fix; full re-proof; DRAFT staged)

- **Manifest pre-state recording fixed** (defect caught by the 12-14 rc1 proof
  run): `FixIni`'s "EnableHooks already =2, left as is" branch never assigned
  `res.EnableHooksBefore`, so Install()'s second manifest save overwrote the
  true pre-state with the default `(absent)` whenever the user's ini was
  already correct. Main Restore was unaffected (byte-copy from the sha-verified
  ini backup), but the ini-backup-missing fallback (`UnfixIni`) acts on that
  field — with the stale `(absent)` it would have REMOVED an EnableHooks line
  that was originally 2. The branch now records the value it verified.
- **Duplicate manifest header fixed** (cosmetic): `Manifest.Load` parsed the
  `format=starfield-nr-reaper-rollback v1` header line as an ordinary key and
  `Save` re-emitted it, so any Load→Save cycle (Restore, install-failure path)
  left the manifest with the header twice. `Load` now skips the `format` key.
- **Version string → 1.0.0-rc2** (template header + `Program.Version`; manifest
  `setupVersion` field and the GUI title follow). INSTALL.txt version line
  bumped with it. build.cmd's self-test expectation corrected (the suite has
  17 checks, not 18 — off-by-one in the echo text since 0.3.0).
- **Full re-proof on desktopGG (2026-12-14, fresh mock rigs):** built-in
  self-test PASS on both shapes — seat-shape foreign-version (EnableHooks=1,
  no reap key, foreign add-on) and reaper-live idempotence (pinned sha + ini
  already correct) — install/restore byte-identity across all scenarios.
  Harness manifest cycles confirm `enableHooksBefore=2` on the already-correct
  rig (rc1 logged `(absent)`), `setupVersion=1.0.0-rc2`, exactly one `format`
  header after install AND after restore, and pre-state surviving the
  Load→Save round-trip. Fallback proofs (ini backup deleted → `UnfixIni`):
  EnableHooks KEPT at 2 when originally 2 (rc1 would have removed it),
  returned to 1 when originally 1. New exe sha256 89314cd1…46d1e46d
  (≠ rc1's 2e4d74c9…8eada); pinned add-on sha unchanged (f4a3457d…21541).
- **Release v1.0.0-rc2 staged as DRAFT** (exe + add-on + SHA256SUMS.txt +
  INSTALL.txt). NOT published — the publish gate stays with the repo owner.
  Published v1.0.0-rc1 assets untouched.

## 0.3.0 — 2026-12-14 (one-click installer + staged release v1.0.0-rc1)

- **StarfieldNR-Reaper-Setup.exe built** — single-file WinForms GUI (Framework
  csc, C# 5, no runtime deps beyond .NET Framework 4.x), compiled on
  desktopGG. Auto-detects Starfield (Steam registry + libraryfolders.vdf +
  appmanifest 1716740 — no hardcoded paths) with Browse fallback; refuses to
  run while Starfield.exe is up; INSTALL = backup + rollback manifest ->
  pinned reaper add-on (embedded gzip+base64 payload, runtime sha256 gate) ->
  `ReapStaleFeaturesSeconds=30` + `EnableHooks=2` (readback-verified;
  BOM/newline/untouched-line-preserving ini edits); RESTORE ORIGINAL =
  byte-copy from backups with sha verification + what-changed summary;
  everything logged to `reaper-setup.log` beside the game files.
  Warn-but-allow version check against the tested lineage (0.2026.926.210 /
  8.5.0-rc10*); same-second backup collisions get unique suffixes.
- **Verified on barn2080** (fleet Windows box WITHOUT the game — genuine
  not-found path): headless self-test **17/17 PASS** (count corrected in 0.3.1;
  install/restore
  byte-identity across pre-existing / already-installed / fresh-add-on
  scenarios) + full GUI E2E via remote desktop: not-found state, Browse
  dialog, INSTALL -> warning -> verdict, RESTORE -> what-changed verdict;
  on-disk state verified at every step (addon sha F4A3457D…21541 installed /
  restored byte-identical; ini keys present / removed; manifest + backups +
  log correct). blackflag untouched (Admiral's seat — no window tonight).
- **Repo additions:** `reaper-build/` (the pinned add-on AS A RELEASE FILE —
  3,294,208 B, sha256 f4a3457d…21541 — + SHA256SUMS.txt); `setup/`
  (installer source: template.cs + build_payload.py + build.cmd —
  round-trip-verified: template regenerates the exact tested source);
  `INSTALL.txt` (one page, CLI-free); README restructured — one-click path
  promoted to the top, all PowerShell demoted to an "Advanced" subsection,
  Phase 3 status corrected to seat-trial PASS, upstream PR/issue links
  (RenoDX-DLSS5-Generic#1, DLSS-AiO-Swapper#23).
- **Release v1.0.0-rc1 staged as DRAFT** (exe + add-on + SHA256SUMS.txt +
  INSTALL.txt). NOT published — the publish gate stays with the repo owner.

## 0.2.1 — 2026-12-13 (Phase 3 seat trial: PASS on behavior)

- REAPER ADD-ON DROPPED on the seat (one file, .bak pattern, readback-verified
  sha256 f4a3457d…21541; `ReapStaleFeaturesSeconds=30`; drop-note + one-command
  rollback beside the files). First instrumented trial: 42-min session, 10
  menu↔field toggles.
- RESULT: menu floors flat within every dance window (max within-window step
  +16 MiB; the one +3.7 GB level move spans an 8-min no-toggle field window —
  streaming, not residue). Zero AVs / WER / dumps / over-budget warnings; peak
  17,394 MiB = 74% budget; no fps collapse; clean exit. NR ENGAGED 489/505
  probe rows + 911 evals. Baseline was +15.5 GB/30 min → over budget →
  fps 162→11 → crash.
- Reaper armed + safe (`reaped_declines=0`, `reaped_skip=0`), but FIRING
  UNOBSERVED: session-1 counters lost to ReShade.log rotation at relaunch;
  session-2 had no toggle traffic (reaped=0 structurally expected). Also found:
  the generic-fork build writes no `RenoDX-DLSS5-crash.log` entries (journal
  mtime unchanged) — exit cleanliness rests on event logs + orderly-release
  signature instead.
- Attribution follow-up banked: one more dance, read `reaped=` counters LIVE
  mid-session (before the next launch rotates the log).
- Docs: `evidence/fix-proof-session-2026-12-13.md` (+ 3 figures + JSON),
  README status row, UPSTREAM-PR.md → READY-TO-SUBMIT (submission still gated
  on maintainer license call + operator go).

## 0.2.0 — 2026-12-13 (Phase 3: reaper patch built)

- STALE-FEATURE REAPER patched onto the open-source add-on: opt-in
  `ReapStaleFeaturesSeconds` (default 0) force-releases DLSS/DLSSD features the
  game creates and never releases, closing the create-vs-release accounting gap
  from the add-on side. Safety valves: lock-free evaluate decline, release-skip
  (no double-free), newest-handle exclusion, caps + per-reap logging +
  `reaped=/reaped_declines=/reaped_skip=` telemetry.
- Branches on this repo: `fix/stale-feature-reaper` (generic-fork v8.5dev
  base, commits 0b2847d + 65abbd3) and `reaper/unified-base` (unified-20261011
  generic tree — the buildable base matching the seat's add-on lineage,
  orphan snapshot 2caa058).
- BUILT + VERIFIED: renodx-dlss5.addon64, 3,294,208 bytes, sha256
  f4a3457dab21befca4cd2a91da9dc2f256dde674ffd7ee6f5aa26b71ed421541, MSVC
  BUILD_RC=0 (desktopGG, 2026-12-13). Two compile defects caught and fixed by
  the real compiler (atomic_bool cap flag, const_cast at forced release).
- REBUILD.md: exact toolchain + commands (VS2022 + renodx externals + single
  cl invocation), gotchas banked. UPSTREAM-PR.md: draft PR for the source home
  (not submitted; license stays the maintainer's call).
- Seat test pending the Admiral's window — PASS bar: menu floor flat ±300 MiB
  over 10 toggles, zero AVs, reaped_declines=0. Deploy via the .bak pattern.

## 0.1.3 — 2026-12-13 (replication + mechanism found + A/B armed)

- Session-2 replication (92.6 min): full ratchet reproduced under EnableHooks=2
  (1,711 -> 20,062 MiB, spiral 19:31, clean user exit, zero AV — 3rd consecutive
  AV-free session). Per-cycle table + endgame in evidence/replication-2026-12-13.md.
- MECHANISM FOUND (session-3 FreezeFix capture): NGX CreateFeature is detoured
  inside renodx-dlss5.addon64+0x14AB0; every re-arm hides 5 frame resources from
  the game's create/release accounting -> per-cycle orphaned residue. Add-on's
  own counters agree: create 11->15 vs release 4->7; own_mib reclaims to 0 on
  idle (leak is the hidden resources, not the NR worksets). Also caught: launch
  double-load and a FreezeFix-flagged ExposureTexture anomaly (4 reads, expected 1).
- A/B arm armed 19:50 (add-on renamed .disabled + .bak-starfield-nrleak backup,
  ab-addon-toggle.ps1); result pending in next evidence file.
- Protocol fix banked: FreezeFix log ROTATES at each launch — read it at every
  game exit before the next relaunch (sessions 1+2 markers were lost to rotation).

## 0.1.2 — 2026-12-13 (round two: diff-curve + A/B arm staged)

- Diff-curve analysis of the 0.1.1 session (2 s-resolution CSVs): growth is
  CYCLE-driven, not time-driven — a 12-minute menu-idle plateau (17:08-17:20)
  is dead flat at 10,044 MiB, while floor steps of +0.8-3 GB land on
  menu->field re-entries (DLSS re-arms); menu-state floors step up per cycle
  (10,044 -> 13,084 -> 13,878 -> 15,291 -> 17,215 -> 17,878 MiB). Menu-entry
  releases return 1.5-3.5 GB per cycle but never to the previous floor.
  Per-cycle GB attribution is confounded by area-density changes between
  segments; the exact NGX-create marker join awaits the FreezeFix log
  (write-locked during play, readable at game exit).
- Contamination audit: NO foreign-GPU-client windows in either probe file
  (whole-GPU minus Starfield delta stays at the 3.0-3.3 GB baseline; no WAW
  footprint in the measurement windows). The pass/fail metric is the
  Starfield per-process series, immune to foreign processes by construction.
- Added fix/ab-addon-toggle.ps1: the A/B arm toggle (disable/enable
  renodx-dlss5 add-on) with backup + game-up guard + revert. Parse-checked on
  the target box (0 errors); guard live-tested (refuses with game up, exit 2);
  revert path live-tested (exit 0).
- Session-2 replication in flight (fresh process 17:59:58, NR ENGAGED; probe
  windows 2+3); verdict to be banked in evidence/ when the session ends.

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
## 0.1.4 — 2026-12-13

- probe_stream.ps1: game-gone auto-stop clock now starts only AFTER the game has
  been seen once — a probe launched before a relaunch waits for the game instead
  of dying 90 s in (caught live: first A/B probe launch died this way while the
  seat was between sessions). Fixed on the box + repo, parse-verified.


## Correction (2026-12-14)
Earlier entries described the DLSS5 add-on as "closed-source" - imprecise. It is normally DISTRIBUTED as
prebuilt binaries, but its source (RenoDX, github.com/clshortfuse/renodx) is MIT-licensed; the reaper patch
is built from that MIT source. Attribution + license text accompany the build recipe (REBUILD.md).

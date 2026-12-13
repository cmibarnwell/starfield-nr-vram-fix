# starfield-nr-vram-fix

**Diagnose + fix: Starfield VRAM ratchet on menu↔game transitions with the DLSS 5
Neural Rendering (NR) stack installed (DLSS-AiO-Swapper / ReShade route).**

Symptom: Starfield progressively slows after repeated menu↔game transitions and
eventually crashes — typically 5–10 minutes of toggling with the NR stack active.
The game's dedicated VRAM climbs monotonically toward the card's budget; when it
exceeds budget Windows spills to shared GPU memory, the frame rate collapses
(measured: 162 fps → 11 fps), and the game dies (texture-creation failure or an
access violation in the hook stack).

> **Status: baseline captured 2026-12-13. Fix candidate = `EnableHooks=2` (see
> `fix/`). Post-fix verification session pending.**

---

## Who is affected

All of these at once (the failure needs the whole stack):

| Component | Version pinned at time of proof | Notes |
|---|---|---|
| Game | Starfield 1.16.244 (Steam), DX11 | Creation Engine 2 |
| GPU / driver | RTX 4090 24 GB, driver 617.42 | 40-series (Ada) — NR runtime behavior differs from RTX 50 |
| Display | 7680×2160 (32:9), HDR on, Ultra quality preset | High baseline VRAM load; smaller displays have more headroom but the same ratchet direction |
| Swapper | DLSS AiO Swapper by Machiavelli 3.0.18, **native/DXGI route** | The swapper's ReShade-route install |
| ReShade | 6.8.0.2155 (loaded from the game-folder `dxgi.dll` proxy) | |
| NR add-on | `renodx-dlss5.addon64` v8.5.0-rc10 (file version 0.2026.926.210) | Closed-source; release-candidate build |
| HDR add-on | `renodx-starfield.addon64` v0.2026.1112.413 | RenoDX tone-map/HDR |
| NR runtime | `nvngx_dlssnr.dll` 310.8.SF.0 (SHA-256 `6EB209E7…B3927`, matches the swapper's `payload\legacy-nr\` copy) | |
| Streamline | `sl.*.dll` (8/4/2026 build) — the game's own DLSS path | |
| SFSE mods present | StarfieldFreezeFix 1.6.2, Absolute Control, AbsoluteHOTAS, KeyboardLean | FreezeFix's NGX-create guard is part of the observed behavior (below) |

The game's own in-game DLSS upscaling must be **on** (the menu cycle that
deactivates/re-activates DLSS is the ratchet's engine).

## What we found (evidence in `evidence/`)

1. **The ratchet is real and measured.** StarfieldFreezeFix's own video-memory
   monitor logged dedicated VRAM going **7,231 MiB → 22,781 MiB in ~28 minutes**
   of normal play (budget 23,370 MiB), with an explicit
   *"video memory over budget … Windows moves the rest to shared GPU memory,
   which stutters, and if that runs out too the game can't create textures and
   crashes"* warning at the exact minute the frame rate collapsed
   (ReShade telemetry: 162 fps → 11 fps over 2.5 min). Shared-GPU-memory spill
   also climbed (325 → 608 MiB) and system commit grew ~16 GB.
2. **The ratchet tracks the DLSS feature re-arm cycle, not the neural model.**
   In the baseline session **NR was OFF the entire time** (`NR-VERDICT
   state=OFF reason=nr_disabled missing=root_signature`, `evals=0`,
   `own_mib live=0`) — the add-on never ran a single neural evaluation — yet
   VRAM still ratcheted. The add-on's `CreateFeature` detour sits in the DLSS
   lifecycle path regardless of the NR toggle: every menu→game transition
   re-creates the game's DLSS feature (~10 creates in 35 min), and each create
   leaves **5 "leftover frame resources"** that the FreezeFix guard hides from
   the create call. The allocations are not promptly reclaimed.
3. **NR *engaged* adds a separate, harder crash class.** An earlier session with
   `nr:eval-engaged` crashed with an access violation **inside
   `renodx-dlss5.addon64+0x6d2c1`** after 3.7 minutes. The community documents
   the mechanism: the add-on reads two textures from the last frame when a DLSS
   feature is created; if the game rebuilt its render targets in between (exactly
   what a menu cycle does), those are freed → AV. StarfieldFreezeFix guards that
   specific path; the ecosystem also reports NR memory not released at exit
   (NODIX DLSS-5-MANAGER #107: `releases=0`) and bridge crashes in
   `nvngx_dlssnr.dll` (DLSS5oneclick #143).
4. **A known-bad config was active: `EnableHooks=1`.** The canonical Starfield
   NR guide (Nexus mod 18165, SF-DLSS5) and the RenoDX guidance: `EnableHooks=2`
   = NGX-only (**use this**); `1` = Streamline hooks, which *crash on save load
   in Starfield*. The machine had `EnableHooks=2` as recently as 12-08
   (`dlss5-feed.log`: "EnableHooks=2 (user-set)"); the 12-13 swapper
   restore+reinstall left it at `1`.
5. **The base game is not innocent.** Windows itself logged
   `RADAR_PRE_LEAK_64` for Starfield.exe (12-03), the event log shows repeated
   `AppHang` events and `nvlddmkm` TDR-recovery bursts (Id 153) around the
   hang/crash dates, and a Steam thread documents DLSS-transformer memory
   build-up *per menu open* independent of any add-on. Expect a residual game-side
   component even after the stack-side fixes.

**Honest framing:** the leak is *not* proven to be the neural model's own
allocations (they never ran in the baseline). It is the **DLSS feature
re-arm lifecycle with the closed-source hook stack attached** — each menu cycle
re-creates DLSS and leaves frame resources claimed. The add-on and NR runtime
are closed-source blobs; we can configure, guard, and measure them, but we
cannot patch their internals. If the ratchet survives every stack-side fix, the
residual is the game's own menu/DLSS leak and the mitigation set below is the
ceiling — see `evidence/baseline-2026-12-13.md` §"Named limits".

## The fix

### One-click (recommended)

```powershell
# From an elevated or normal PowerShell, game CLOSED:
.\fix\apply-enablehooks2.ps1 -GameDir "E:\SteamLibrary\steamapps\common\Starfield"
```

The script: refuses to run while Starfield.exe is up → backs up `ReShade.ini`
to `ReShade.ini.bak-starfield-nrleak` → sets `[RenoDX.DLSS5] EnableHooks=2`
(NGX-only) → reads the value back and prints verification. Rollback:
`.\fix\apply-enablehooks2.ps1 -GameDir ... -Revert`.

Manual equivalent: with the game closed, edit `ReShade.ini` in the game folder,
section `[RenoDX.DLSS5]`, set `EnableHooks=2`. Leave everything else alone
(NR master toggle, `NeuralUplift`, HDR preset are preference — see trade-offs).

### Beware: the swapper clobbers this on every Install

The 2026-12-13 baseline box proved it: `ReShade.ini`'s last write before
diagnosis was **15:55:50 — the exact minute of the swapper's restore+reinstall**
(`history.jsonl` install event 15:55:31), and the hook mode had been
`EnableHooks=2 (user-set)` as recently as 12-08 (`dlss5-feed.log`). The swapper
writes its template `[RenoDX.DLSS5]` section on Install, resetting the mode to
its default (`1`). **After any DLSS-AiO-Swapper "Install" for Starfield, re-run
`fix\apply-enablehooks2.ps1`** (it is idempotent — no-ops when already `2`).

### Measurement (prove it on your machine)

```powershell
# Terminal 1, before launching the game:
.\diagnostics\toggle_probe.ps1 -GameDir "E:\SteamLibrary\steamapps\common\Starfield"
# Terminal 2 / in-game: launch Starfield, then repeat your normal routine:
#   load save -> play ~2 min -> open menu -> close menu -> fast travel ->
#   open options -> close -> ... ~10 toggles total.
# Press ENTER in the probe window at every menu open/close to mark toggles.
# Ctrl+C to stop; it prints a per-toggle VRAM delta summary.
```

**The bar:** dedicated VRAM flat (±300 MiB) across 10 toggles, no over-budget
warning, no fps collapse on menu exit. Baseline to beat: +15.5 GB / 28 min with
over-budget warning (see `evidence/`).

### If the ratchet survives `EnableHooks=2` (escalation ladder)

1. **A/B the add-on:** rename `renodx-dlss5.addon64` → `.disabled` (game closed),
   re-run the probe. Flat → the hook stack's DLSS lifecycle is the leak; ratchet
   persists → it's the game's own menu/DLSS leak (step 3).
2. **Keep the add-on current:** the build proven here is an rc; community
   practice is to update `renodx-dlss5.addon64` from the RenoDX channel when a
   newer build lands (the add-on's own troubleshooting guidance says stale
   builds cause faults).
3. **Game-side mitigations (trade-offs — your call, never silently applied):**
   lower Texture Quality or resolution scale (buys VRAM headroom); try a
   different in-game DLSS preset (transformer-model menu build-up is reported);
   restart the game between sittings (VRAM is fully reclaimed at process exit —
   a fresh session always starts at ~7 GB baseline); press the NR toggle (F6)
   to switch NR **off before quitting** the game (community workaround for the
   exit-freeze class, NODIX #107).

## Repo layout

```
diagnostics/   toggle_probe.ps1 (VRAM + event sampler), protocol README
fix/           apply-enablehooks2.ps1 (backup + set + verify + revert), README
evidence/      baseline-2026-12-13.md (scrubbed ratchet data, crash classes,
               correlation tables, named limits)
CHANGELOG.md
```

## License

**UNLICENSED — publish license TBD by the repo owner.** Do not assume any
license for reuse or redistribution until the owner states one.
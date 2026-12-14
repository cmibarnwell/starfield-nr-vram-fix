# fix/ — the configuration fix

## `apply-enablehooks2.ps1`

Sets `[RenoDX.DLSS5] EnableHooks=2` (NGX-only) in the Starfield `ReShade.ini`.

**Why:** `EnableHooks` chooses how the `renodx-dlss5` add-on hooks the game's
DLSS. `1` = Streamline hooks — a **documented save-load crash class on
Starfield** (Nexus mod 18165 / SF-DLSS5 guidance, and the RenoDX channel).
`2` = NGX-only — the pinned-good mode for Starfield. The 2026-12-13 baseline
machine was found on `1` after a swapper restore+reinstall had previously been
on `2` (12-08 `dlss5-feed.log`: "EnableHooks=2 (user-set)").

**Safety:** refuses to run while `Starfield.exe` is up; backs up `ReShade.ini`
to `ReShade.ini.bak-starfield-nrleak` once; edits only the `EnableHooks=` line
inside `[RenoDX.DLSS5]`; verifies by read-back; `-Revert` restores the backup.

```powershell
# apply (game closed):
.\apply-enablehooks2.ps1 -GameDir "E:\SteamLibrary\steamapps\common\Starfield"
# undo:
.\apply-enablehooks2.ps1 -GameDir "..." -Revert
```

## Scope note — what this does NOT do

`EnableHooks=2` removes the Streamline hook crash class and is the correct
baseline config. It is **not** a guarantee that the VRAM ratchet disappears —
the baseline ratchet occurred with the neural model OFF, so the carrier is the
DLSS feature re-arm lifecycle with the (closed-source) hook stack attached.
Run `diagnostics\toggle_probe.ps1` after applying to measure whether the ratchet
flattens. If it does not, follow the escalation ladder in the top-level README
(A/B the add-on, keep it current, then game-side mitigations).

Nothing here changes HDR, the ReShade route, resolution, or quality — your
visual setup is untouched.

## `ab-addon-toggle.ps1`

The A/B arm toggle: disables (or re-enables) `renodx-dlss5.addon64` so the
SAME toggle routine can be measured with and without the closed-source hook
stack attached.

**Why:** the EnableHooks=2 fix killed the AV crash class but the per-toggle
VRAM ratchet survived (0.1.1). This arm isolates whether the residue lives in
the hook stack itself or in the base game's own menu/DLSS path (Windows
`RADAR_PRE_LEAK_64` precedent for Starfield.exe).

**Safety:** refuses to run while `Starfield.exe` is up (the file is locked and
changes only take effect at launch); backs up the add-on to
`renodx-dlss5.addon64.bak-starfield-nrleak` before the first disable;
`-Revert` puts it back. Exactly one variable changes — ReShade core,
renodx-starfield, EnableHooks, HDR and everything else stay as they are.

```powershell
# arm ON (game closed):
.\ab-addon-toggle.ps1 -GameDir "E:\SteamLibrary\steamapps\common\Starfield"
# arm OFF:
.\ab-addon-toggle.ps1 -GameDir "..." -Revert
```

**Caveats:** if the swapper runs an Install while the arm is ON it may re-copy
the add-on (payload trap — see top-level README); re-check the file state after
any swapper Install before trusting the arm. During the arm the NR/DLSS5 layer
is OFF by design; the game falls back to the stock NGX path. Protocol note:
include 2–3 SAME-AREA menu open/close cycles (no fast travel between them) so
residue separates from area-density changes in the VRAM curve.
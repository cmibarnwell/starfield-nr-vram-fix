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
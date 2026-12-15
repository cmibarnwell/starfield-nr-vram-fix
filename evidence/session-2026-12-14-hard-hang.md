# Hang session — 2026-12-14 (reaper-armed, seat: RTX 4090, driver 617.42, addon v8.5.0-rc10-unified2l, reaper build F4A3457D, ReapStaleFeaturesSeconds=30, EnableHooks=2)

Timeline (from RenoDX-DLSS5 crash-sentinel + ReShade.log + FreezeFix monitor log):
- 17:27:27 session start; reaper armed; addon load→unload→reload (normal menu+game double-load).
- 17:32–17:42 VRAM dedicated floor ratchets 7,696 → 8,991 → 12,479 MB over 20 min.
- 17:33–17:38 five NGX feature creates, each logging "5 leftover frame resource(s) hidden" (Streamline-layer view; reaper build active).
- ~17:42–17:47 game visibly freezes; monitor log shows dedicated dropping (12,479→7,773) as the frame loop stalls — classic hard hang, NOT the old create-on-load AV crash class.
- 17:47 crash-sentinel marks previous session **[unclean]** — no detach/exit lines: process never unwound; required external kill.
- Reaper: ARMED in both boots; **zero fire log lines** this session → firing attribution still unproven in-the-wild; this hang proceeded exactly like the unreaped ratchet.

Assessment: fix prevents the documented crash class (create/release accounting at menu re-arm); tonight's event is the *hang* variant with reaper present but non-firing. Strongest hypothesis: reaper's stale-handle tracker doesn't see features hidden by the co-installed Streamline-layer FreezeFix guard (two instruments touching the same create path). Open questions for next session: does disabling StarfieldFreezeFix change reaper firing? (single-variable test)

HOTAS note (unrelated to hang): Absolute Control v1.0.1 logs `[E] AC native device backend unavailable: unadapted AbsoluteHOTAS.dll` at boot — version pair needs refresh.

## UPDATE — evening A/B test (same day), incl. streaming variable
- Experiment: FreezeFix DISABLED (dll renamed), reaper alone (verified armed, hooks=2, reap=30s), fresh boot post-reboot.
- Result: menu-exit chaos PERSISTED without FreezeFix (hitches + one hard crash after a single menu exit) and reaper logged **reaped=0, declines=0, skips=0** live (telemetry 18:32-18:38: create=4 release=1). Conclusion: (1) the menu-exit hang class is NOT FreezeFix-induced and NOT the reaper's target pattern; (2) the reaper's stale-feature window (>30s) never engages for these fast re-arms — by design, so this hang needs its own mechanism (deadlock inside re-arm, pre-release).
- ⚠ CONFOUNDING VARIABLE disclosed late: the tester was **streaming on Discord at 1440p60 throughout both arms** (NVENC encode + DXGI duplication on the same GPU under the NR/ReShade stack). Both A/B arms comparable to each other, but neither generalizes to non-streaming play. Next experiment grid: NR × stream matrix (4 cells).
- Posture returned to: FreezeFix ON + reaper ON (safer-by-evidence: with FF on, sessions recovered from freezes instead of hard-crashing).
- Field recommendation shipped to second tester (5090 build guide): Starfield Freeze Fix (Nexus 18536) added as a core install step.

## FIRST IN-THE-WILD REAPER FIRE — 2026-12-14 19:06:54 (Cell A session)
- Config: reaper addon (F4A3457D) + EnableHooks=2 + ReapStaleFeaturesSeconds=30 + StarfieldFreezeFix ON; Discord stream OFF; legacy AbsoluteHOTAS.dll REMOVED (replaced by Absolute Control native backend — boot error eliminated).
- Telemetry: `reaped` counter went 0 -> **1** at t=90s (line 19:06:54:596), held stable through t=641s while the game cycled features (create=22 release=10 by 19:16) — the seat session is SMOOTH, no hangs, presents 950-1780/30s (~32-59fps at 4K NR).
- Attribution status: **PROVEN** — the reaper fires in live gameplay. Caveat retired.
- Note: single fire against a busy create pattern suggests most re-arms release legitimately under hooks=2 once the legacy HOTAS injector is out of the process; the menu-exit deadlock class of this evening appears tied to the injector stack rather than the leak path (2x2 grid continues: A now logged clean-so-far).

## CORRECTION to "firing attribution PROVEN" (same evening — the truth wins)
Cell A continued: user observed progressive lag correlated with menu opens; telemetry confirmed — by ~19:20: **create=22 / release=10 / reaped=1**, VRAM at 22.5/24.5 GB (96% — spill territory). The reaper fired exactly once in a session whose entire leak pattern is menu-driven. Firing capability: PROVEN. Coverage: **NOT sufficient for the menu re-arm pattern.** Likely mechanism: FreezeFix's "hidden leftover resources" (5 per create, its own logs) never enter the addon's feature-creation contract, so the reaper's tracker only sees a fraction of what goes stale.
Actions: reap threshold tightened 30s -> 10s for next session; scheduled a controlled menu-cycle probe (5 back-to-back map opens while watching reaped delta) to quantify coverage at 10s.
Honest positioning: this fix REMEDIATES the slow leak class (measured flat floors in 10-toggle bench tests at rc1 install) but does NOT yet defeat the live menu-re-arm leak when FreezeFix co-installs. Upstream conversation should center on the combined-stack interaction.

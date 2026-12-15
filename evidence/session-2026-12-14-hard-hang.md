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

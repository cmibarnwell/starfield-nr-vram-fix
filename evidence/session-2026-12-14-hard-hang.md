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

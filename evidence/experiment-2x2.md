# NR Stability Test Grid — plan + live ledger (opened 2026-12-14)

Goal (owner's primary): **DLSS5 Neural Rendering runs stably** on RTX 4090 + ReShade + HDR stack, Discord 1440p60 streaming viable.
Current guards: reaper addon (this repo) + Starfield Freeze Fix (Nexus 18536) + EnableHooks=2.

## Variables
- NR: ON (swapper/addon chain active) | OFF (Neural Rendering disabled at source)
- Stream: ON (Discord 1440p60) | OFF (no call)

## Cells & status
| Cell | NR | Stream | Other posture | Sessions | Outcome |
|---|---|---|---|---|---|
| A | ON | OFF | overlays OFF, FF+reaper | tonight | pending |
| B | ON | ON | overlays OFF, FF+reaper, HOTAS 5.1.0 paired | pending | pending |
| C | OFF | ON | overlays OFF, baseline sanity | later | pending |
| D | OFF | OFF | stock-ish control | later | optional |

## Known confounders logged today
- LiveKernelEvent 141 (GPU watchdog) at 18:27 — driver-level timeout occurred OUTSIDE a game session; monitor driver version (617.42) + consider clean reinstall via DDU if 141s recur.
- Razer Synapse crashed mid-session 18:25 (injector); Discord game overlay (injector) pending manual OFF by owner.
- AbsoluteHOTAS 8/22 build mismatched vs Absolute Control 1.0.1 panel ("unadapted dll" boot error) — 5.1.0 pairing in progress tonight.
- 18:36 death: APPCRASH c0000005 @ ntdll (heap-corruption signature), full dump saved (Starfield.exe.31800.dmp, 222MB) — autopsy candidate if crashes persist post-cleanup.

## Instrumentation
`sf_session_profile.ps1` runs on the seat: captures game running state, NR verdict from ReShade.log, stream state (Discord voice call), loaded third-party DLLs in Starfield process, and appends one row to this ledger's session table. Owner asks Captain to "profile the session" any time; results land here.

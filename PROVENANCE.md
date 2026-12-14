# reaper/unified-base — patched source snapshot

Stale-feature reaper patch (STARFIELD-NR-PHASE3) applied to the
`unified-20261011` generic tree from
`Yukikaze20170315/endfield-dlss5-vulkan-plugin` (main @ a570027, MIT —
see the tree's own LICENSE files).  This branch is an orphan snapshot:
no shared history with the upstream repo, only the patched tree plus
this file, so it pushes clean.

## What changed (vs the pristine tree)

- `src/unified-20261011/generic/src/addons/dlss5/dlssnr.hpp`
- `src/unified-20261011/generic/src/addons/dlss5/d3d11_bridge.hpp`

Same patch as branch `fix/stale-feature-reaper` (generic-fork base);
this base is the one the build box compiles against because its version
string (v8.5.0-rc10-unified2l) matches the add-on lineage the seat runs.
Build recipe: REBUILD.md on `main`.

Built DLL verified 2026-12-13: renodx-dlss5.addon64, 3,294,208 bytes,
sha256 f4a3457dab21befca4cd2a91da9dc2f256dde674ffd7ee6f5aa26b71ed421541,
MSVC cl /std:c++20 /O2 /MT /bigobj, BUILD_RC=0.

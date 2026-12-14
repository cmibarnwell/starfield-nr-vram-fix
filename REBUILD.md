# REBUILD.md — rebuild `renodx-dlss5.addon64` with the reaper patch

Verified recipe, exercised 2026-12-13 (build box: desktopGG, VS 2022
Community, `BUILD_RC=0`). The add-on is one translation unit
(`addon.cpp` pulls in everything), shipped with precompiled shaders in
`generated/embed/` — no shader toolchain needed for the generic target.

## Source bases (this repo)

| Branch | Base | Notes |
|---|---|---|
| `reaper/unified-base` | `unified-20261011` generic tree (Yukikaze20170315/endfield-dlss5-vulkan-plugin, MIT) | **The buildable one.** Version string v8.5.0-rc10-unified2l matches the add-on lineage the seat runs. Orphan snapshot: `src/unified-20261011/{generic,common}` + PROVENANCE.md. |
| `fix/stale-feature-reaper` | RenoDX-DLSS5-Generic v8.5.0-rc10 (source-only fork) | Same patch, generic-fork base. Source-only fork: no build system of its own; needs a compatible full checkout. |

## Prerequisites (Windows x64)

1. **Visual Studio 2022** (Community or Build Tools) with *Desktop development
   with C++* (MSVC v143, x64).
2. **Git.**
3. **A RenoDX checkout with initialized submodules** — it supplies Detours and
   the SDK headers the add-on includes:

   ```bat
   git clone https://github.com/clshortfuse/renodx.git
   cd renodx
   git submodule update --init --recursive --depth 1
   ```

   Detours must be *built* (`external\Detours\lib.X64\detours.lib`). Easiest
   way: configure and build it through renodx's own CMake (this also works as
   a toolchain smoke test):

   ```bat
   cmake --preset vs-x64
   cmake --build build.vs --config Release --target detours
   ```

4. **This repo, `reaper/unified-base` branch** (the patched tree).

## Build (single `cl` invocation — mirrors the author's `build-unified1s.cmd generic`)

```bat
set "GDEPS=C:\path\to\renodx\external"
set "NRSDK=C:\path\to\renodx\external\DLSS\include"
set "SRC=C:\path\to\this-repo\src\unified-20261011\generic"
set "OUT=C:\path\to\reaper-out"
if not exist "%OUT%" mkdir "%OUT%"

call "C:\Program Files\Microsoft Visual Studio\2022\Community\VC\Auxiliary\Build\vcvarsall.bat" x64

pushd "%SRC%"
rc /nologo /fo "%OUT%\version.res" generated\resource.rc || goto :fail
cl /nologo /std:c++20 /EHsc /utf-8 /O2 /MT /bigobj /DNOMINMAX /DNDEBUG ^
   /I generated ^
   /I "%NRSDK%" ^
   /I "%GDEPS%\Detours\include" ^
   /I "%GDEPS%\json\include" ^
   /I "%GDEPS%\frozen\include" ^
   /I "%GDEPS%\gtl\include" ^
   /I "%GDEPS%\Streamline\include" ^
   /I "%GDEPS%\DLSS\include" ^
   /I "%GDEPS%\reshade" ^
   /LD src\addons\dlss5\addon.cpp ^
   /Fo"%OUT%\addon.obj" /Fe"%OUT%\renodx-dlss5.addon64" ^
   /link "%OUT%\version.res" "%GDEPS%\Detours\lib.X64\detours.lib" ^
     kernel32.lib user32.lib gdi32.lib winspool.lib shell32.lib ole32.lib ^
     oleaut32.lib uuid.lib comdlg32.lib advapi32.lib bcrypt.lib /INCREMENTAL:NO
popd
```

Gotchas hit on the way (all fixed in this recipe):

- **Streamline header location varies by checkout.** renodx's submodule keeps
  `sl_*.h` under `external\Streamline\include\`; some trees keep them at
  `external\Streamline\` root. Match the `-I` to your checkout.
- **The `common/` headers are required.** `dlssnr.hpp` includes
  `../../../../common/panel-locale.hpp` — keep the `generic/` + `common/`
  directory layout from the `reaper/unified-base` branch.
- **AppleDouble junk.** If you tar the source from macOS, delete `._*` files
  before building (they break the shader/slang steps if you build the full
  renodx CMake target instead of the single-`cl` recipe above).
- The `/DELAYLOAD:winhttp.dll` LNK4229 warning comes from the author's
  prebuilt `version.res` and is ignored by the linker — harmless, present in
  the author's own builds.

## Verify the output

1. Binary carries the patch (any hex/strings tool):
   - `ReapStaleFeaturesSeconds` (the ini key)
   - `stale-feature reaper` (log strings)
   - `reaped_declines` (telemetry fields)
2. Runtime, with `ReapStaleFeaturesSeconds=30` in `[RenoDX.DLSS5]`:
   - ReShade.log: `stale-feature reaper armed: DLSS/DLSSD features unreleased for 30s ...`
   - Telemetry line gains `reaped=N reaped_declines=N reaped_skip=N`
   - A healthy session: `reaped` climbs once per leak, `reaped_declines=0`
     (a climbing decline count = the reaper misfired; set the key to 0).

## Reference build (2026-12-13)

- `renodx-dlss5.addon64` — 3,294,208 bytes
- SHA-256 `f4a3457dab21befca4cd2a91da9dc2f256dde674ffd7ee6f5aa26b71ed421541`
- MSVC v143, `/std:c++20 /O2 /MT /bigobj /DNDEBUG`, `BUILD_RC=0`
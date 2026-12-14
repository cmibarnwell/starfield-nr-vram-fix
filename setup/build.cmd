@echo off
REM StarfieldNR-Reaper-Setup build (desktopGG recipe; same toolchain family as REBUILD.md)
REM Prereq: python3 on PATH + .NET Framework 4.x csc
REM Input:  StarfieldNR-Reaper-Setup.template.cs + pinned ..\renodx-dlss5.addon64

set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" echo csc not found at %CSC% & exit /b 1

python build_payload.py ..\renodx-dlss5.addon64 || exit /b 1

"%CSC%" /nologo /target:winexe /out:StarfieldNR-Reaper-Setup.exe StarfieldNR-Reaper-Setup.full.cs || exit /b 1
"%CSC%" /nologo /target:exe /out:ReaperSelfTest.exe StarfieldNR-Reaper-Setup.full.cs || exit /b 1

echo.
echo Built: StarfieldNR-Reaper-Setup.exe + ReaperSelfTest.exe
echo Verify before shipping: ReaperSelfTest.exe --selftest  (expect "RESULT: PASS (all 18 checks)")

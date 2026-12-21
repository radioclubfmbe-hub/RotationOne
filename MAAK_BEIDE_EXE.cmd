@echo off
setlocal EnableExtensions
cd /d "%~dp0"
set "VER="
for /f "usebackq delims=" %%V in (`powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Build\Get-Version.ps1"`) do set "VER=%%V"
if not defined VER (echo FOUT: versienummer kon niet uit RotationOne.csproj worden gelezen.& pause & exit /b 1)
title Rotation One %VER% - compatibele complete build

echo ============================================================
echo   ROTATION ONE %VER% - COMPLETE BUILD
 echo ============================================================
echo.
echo Deze oude helpernaam is behouden voor compatibiliteit.
echo Vanaf 1.5.29 bouwt hij exact dezelfde 4 onderdelen als MAAK_ALLE_EXE.cmd:
echo   - Remote Client
echo   - Server Client
echo   - Rotation One Server
echo   - Server Console
echo.
call "%~dp0MAAK_ALLE_EXE.cmd"
exit /b %errorlevel%

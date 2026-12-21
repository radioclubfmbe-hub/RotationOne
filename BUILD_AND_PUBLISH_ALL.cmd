@echo off
setlocal EnableExtensions
cd /d "%~dp0"
set "VER="
for /f "usebackq delims=" %%V in (`powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Build\Get-Version.ps1"`) do set "VER=%%V"
if not defined VER (echo FOUT: versienummer kon niet uit RotationOne.csproj worden gelezen.& pause & exit /b 1)
title Rotation One %VER% - complete publish

echo ============================================================
echo   ROTATION ONE %VER% - COMPLETE BUILD EN PUBLISH
 echo ============================================================
echo.
echo Deze helper verwijst vanaf 1.5.29 naar de gecontroleerde complete build.
echo Zo kan er niet per ongeluk een ServerClient ontbreken.
echo.
call "%~dp0MAAK_ALLE_EXE.cmd"
exit /b %errorlevel%

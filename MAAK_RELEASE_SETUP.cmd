@echo off
setlocal EnableExtensions
cd /d "%~dp0"
set "VER="
for /f "usebackq delims=" %%V in (`powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Build\Get-Version.ps1"`) do set "VER=%%V"
if not defined VER (echo FOUT: versienummer kon niet uit RotationOne.csproj worden gelezen.& pause & exit /b 1)
title Rotation One - professionele release maken

echo ============================================================
echo   ROTATION ONE - SETUP + UPDATE RELEASE BUILDER
echo ============================================================
echo.
echo Nieuwe versie: %VER%
echo.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Build\Build-Release-Setup.ps1" -Version "%VER%"
if errorlevel 1 goto :fail

echo.
echo Release succesvol gemaakt.
explorer "%~dp0RELEASES\%VER%"
pause
exit /b 0

:fail
echo.
echo RELEASE BUILD MISLUKT. Bekijk de fout hierboven.
pause
exit /b 1

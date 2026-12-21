@echo off
setlocal EnableExtensions
cd /d "%~dp0"
set "VER="
for /f "usebackq delims=" %%V in (`powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Build\Get-Version.ps1"`) do set "VER=%%V"
if not defined VER (echo FOUT: versienummer kon niet uit RotationOne.csproj worden gelezen.& pause & exit /b 1)
title Rotation One - ALLEEN Server Console updaten

echo ============================================================
echo   ROTATION ONE %VER% - ALLEEN SERVER CONSOLE EXE
echo ============================================================
echo.
echo Dit bouwt ALLEEN de Server Console.
echo Client en RotationOne.Server.exe worden NIET opnieuw gebouwd.
echo.
call "%~dp0MAAK_SERVER_CONSOLE_EXE.cmd"
exit /b %errorlevel%

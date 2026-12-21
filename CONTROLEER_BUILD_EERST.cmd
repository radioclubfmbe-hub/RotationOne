@echo off
setlocal EnableExtensions
cd /d "%~dp0"
set "VER="
for /f "usebackq delims=" %%V in (`powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Build\Get-Version.ps1"`) do set "VER=%%V"
if not defined VER (echo FOUT: versienummer kon niet uit RotationOne.csproj worden gelezen.& pause & exit /b 1)
title Rotation One %VER% - snelle compilecontrole

echo ============================================================
echo   ROTATION ONE %VER% - COMPILECONTROLE
 echo ============================================================
echo.
where dotnet >nul 2>&1
if errorlevel 1 (echo FOUT: .NET 8 SDK niet gevonden.& pause & exit /b 1)
for %%D in (bin obj "RotationOne.Server\bin" "RotationOne.Server\obj" "RotationOne.ServerConsole\bin" "RotationOne.ServerConsole\obj") do if exist "%%~D" rmdir /s /q "%%~D"
dotnet restore "RotationOne.sln" || goto :fail
dotnet build "RotationOne.sln" -c Release --no-restore -p:DebugType=None -p:DebugSymbols=false || goto :fail
echo.
echo ============================================================
echo   COMPILECONTROLE GESLAAGD
 echo ============================================================
echo De client, server en console compileren. Je kunt nu MAAK_ALLE_EXE.cmd starten.
pause
exit /b 0
:fail
echo.
echo COMPILECONTROLE MISLUKT. Stuur de EERSTE rode fout door.
pause
exit /b 1

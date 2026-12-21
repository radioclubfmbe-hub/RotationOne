@echo off
setlocal EnableExtensions
cd /d "%~dp0"
set "VER="
for /f "usebackq delims=" %%V in (`powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Build\Get-Version.ps1"`) do set "VER=%%V"
if not defined VER (echo FOUT: versienummer kon niet uit RotationOne.csproj worden gelezen.& pause & exit /b 1)
title Rotation One - Server Console EXE maken

set "OUT=%CD%\EXE_Publish\Server\Console"

echo ============================================================
echo   ROTATION ONE %VER% - SERVER CONSOLE EXE MAKEN
echo ============================================================
echo.

where dotnet >nul 2>&1
if errorlevel 1 (
  echo FOUT: .NET 8 SDK niet gevonden.
  pause
  exit /b 1
)

if exist "RotationOne.ServerConsole\bin" rmdir /s /q "RotationOne.ServerConsole\bin"
if exist "RotationOne.ServerConsole\obj" rmdir /s /q "RotationOne.ServerConsole\obj"
if exist "%OUT%" rmdir /s /q "%OUT%"
mkdir "%OUT%" >nul 2>&1

echo [1/2] Packages herstellen...
dotnet restore "RotationOne.ServerConsole\RotationOne.ServerConsole.csproj"
if errorlevel 1 goto :fail

echo [2/2] Server Console publiceren...
dotnet publish "RotationOne.ServerConsole\RotationOne.ServerConsole.csproj" ^
  -c Release ^
  -r win-x64 ^
  --self-contained true ^
  -p:PublishSingleFile=false ^
  -p:DebugType=None ^
  -p:DebugSymbols=false ^
  -o "%OUT%"
if errorlevel 1 goto :fail

if not exist "%OUT%\RotationOne.ServerConsole.exe" goto :fail

echo.
echo ============================================================
echo   KLAAR - SERVER CONSOLE EXE GEMAAKT
echo ============================================================
echo %OUT%\RotationOne.ServerConsole.exe
explorer "%OUT%"
pause
exit /b 0

:fail
echo.
echo BUILD MISLUKT. Bekijk de fout hierboven.
pause
exit /b 1

@echo off
setlocal EnableExtensions
cd /d "%~dp0"
set "VER="
for /f "usebackq delims=" %%V in (`powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Build\Get-Version.ps1"`) do set "VER=%%V"
if not defined VER (echo FOUT: versienummer kon niet uit RotationOne.csproj worden gelezen.& pause & exit /b 1)
title Rotation One - Client EXE maken

set "OUT=%CD%\EXE_Publish\Client"

echo ============================================================
echo   ROTATION ONE %VER% - CLIENT EXE MAKEN
echo ============================================================
echo.

where dotnet >nul 2>&1
if errorlevel 1 goto :nodotnet

echo [1/4] Oude client-buildcache opruimen...
if exist "%CD%\bin" rmdir /s /q "%CD%\bin"
if exist "%CD%\obj" rmdir /s /q "%CD%\obj"
if exist "%OUT%" rmdir /s /q "%OUT%"
mkdir "%OUT%" >nul 2>&1

echo [2/4] Packages herstellen...
dotnet restore "RotationOne.csproj"
if errorlevel 1 goto :fail

echo [3/4] Client publiceren voor Windows x64...
dotnet publish "RotationOne.csproj" ^
  -c Release ^
  -r win-x64 ^
  --self-contained true ^
  -p:PublishSingleFile=false ^
  -p:DebugType=None ^
  -p:DebugSymbols=false ^
  -o "%OUT%"
if errorlevel 1 goto :fail

echo [4/4] Client-tools controleren...
if exist "ClientTools" xcopy /E /I /Y "ClientTools" "%OUT%\Tools" >nul

if not exist "%OUT%\RotationOne.exe" goto :noexe
if not exist "%OUT%\bass.dll" echo WAARSCHUWING: bass.dll ontbreekt in de publishmap.
if not exist "%OUT%\bassmix.dll" echo WAARSCHUWING: bassmix.dll ontbreekt in de publishmap.
if not exist "%OUT%\bass_fx.dll" echo WAARSCHUWING: bass_fx.dll ontbreekt in de publishmap.

echo.
echo ============================================================
echo   KLAAR - CLIENT EXE GEMAAKT
echo ============================================================
echo.
echo EXE:
echo   %OUT%\RotationOne.exe
echo.
echo Kopieer de HELE map Client naar de client-pc.
echo De client-pc heeft geen aparte .NET 8 Runtime nodig.
echo.
explorer "%OUT%"
pause
exit /b 0

:nodotnet
echo FOUT: .NET SDK niet gevonden.
echo Installeer Visual Studio 2022 met '.NET desktop development'
echo of installeer de .NET 8 SDK.
goto :endfail

:noexe
echo FOUT: publish eindigde zonder RotationOne.exe.
goto :endfail

:fail
echo.
echo FOUT: de client-build/publish is mislukt.
echo Bekijk de foutmelding hierboven.

:endfail
echo.
pause
exit /b 1

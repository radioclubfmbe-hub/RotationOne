@echo off
setlocal EnableExtensions
cd /d "%~dp0"
set "VER="
for /f "usebackq delims=" %%V in (`powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Build\Get-Version.ps1"`) do set "VER=%%V"
if not defined VER (echo FOUT: versienummer kon niet uit RotationOne.csproj worden gelezen.& pause & exit /b 1)
title Rotation One %VER% - Server Client EXE
where dotnet >nul 2>&1
if errorlevel 1 (echo FOUT: .NET 8 SDK niet gevonden.& pause & exit /b 1)
if exist "EXE_Publish\Server\ServerClient" rmdir /s /q "EXE_Publish\Server\ServerClient"
mkdir "EXE_Publish\Server\ServerClient" >nul 2>&1
dotnet publish "RotationOne.csproj" -c Release -r win-x64 --self-contained true -p:AssemblyName=RotationOne.ServerClient -p:Product="Rotation One Server Client" -p:PublishSingleFile=false -p:DebugType=None -p:DebugSymbols=false -o "%CD%\EXE_Publish\Server\ServerClient"
if errorlevel 1 (echo BUILD MISLUKT.& pause & exit /b 1)
echo KLAAR: EXE_Publish\Server\ServerClient\RotationOne.ServerClient.exe
explorer "%CD%\EXE_Publish\Server\ServerClient"
pause

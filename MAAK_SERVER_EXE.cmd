@echo off
setlocal EnableExtensions
cd /d "%~dp0"
set "VER="
for /f "usebackq delims=" %%V in (`powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Build\Get-Version.ps1"`) do set "VER=%%V"
if not defined VER (echo FOUT: versienummer kon niet uit RotationOne.csproj worden gelezen.& pause & exit /b 1)
title Rotation One %VER% - volledige servermap maken
set "OUT=%CD%\EXE_Publish\Server"

echo ============================================================
echo   ROTATION ONE %VER% - SERVER + SERVER CLIENT + CONSOLE
 echo ============================================================
echo.
where dotnet >nul 2>&1
if errorlevel 1 (echo FOUT: .NET 8 SDK niet gevonden.& pause & exit /b 1)

for %%D in (bin obj "RotationOne.Server\bin" "RotationOne.Server\obj" "RotationOne.ServerConsole\bin" "RotationOne.ServerConsole\obj" "%OUT%") do if exist "%%~D" rmdir /s /q "%%~D"
mkdir "%OUT%\Console" >nul 2>&1
mkdir "%OUT%\ServerClient" >nul 2>&1

echo [1/6] Packages herstellen...
dotnet restore "RotationOne.sln" || goto :fail

echo [2/6] Client/server/console broncode eerst compileren...
dotnet build "RotationOne.sln" -c Release --no-restore -p:DebugType=None -p:DebugSymbols=false || goto :fail

echo [3/6] Rotation One Server publiceren...
dotnet publish "RotationOne.Server\RotationOne.Server.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:DebugType=None -p:DebugSymbols=false -o "%OUT%" || goto :fail

echo [4/6] Volledige Server Client publiceren...
dotnet publish "RotationOne.csproj" -c Release -r win-x64 --self-contained true -p:AssemblyName=RotationOne.ServerClient -p:Product="Rotation One Server Client" -p:PublishSingleFile=false -p:DebugType=None -p:DebugSymbols=false -o "%OUT%\ServerClient" || goto :fail

echo [5/6] Server Console publiceren...
dotnet publish "RotationOne.ServerConsole\RotationOne.ServerConsole.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:DebugType=None -p:DebugSymbols=false -o "%OUT%\Console" || goto :fail

echo [6/6] Controleren en tools kopieren...
if exist "RotationOne.Server\Tools" xcopy /E /I /Y "RotationOne.Server\Tools" "%OUT%\Tools" >nul
if not exist "%OUT%\RotationOne.Server.exe" goto :fail
if not exist "%OUT%\ServerClient\RotationOne.ServerClient.exe" goto :fail
if not exist "%OUT%\Console\RotationOne.ServerConsole.exe" goto :fail

echo.
echo KLAAR:
echo   Server:        %OUT%\RotationOne.Server.exe
echo   Server Client: %OUT%\ServerClient\RotationOne.ServerClient.exe
echo   Console:       %OUT%\Console\RotationOne.ServerConsole.exe
echo.
explorer "%OUT%"
pause
exit /b 0

:fail
echo.
echo BUILD MISLUKT. Bekijk de EERSTE fout hierboven.
pause
exit /b 1

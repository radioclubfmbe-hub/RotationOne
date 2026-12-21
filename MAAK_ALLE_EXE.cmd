@echo off
setlocal EnableExtensions
cd /d "%~dp0"
set "VER="
for /f "usebackq delims=" %%V in (`powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Build\Get-Version.ps1"`) do set "VER=%%V"
if not defined VER (echo FOUT: versienummer kon niet uit RotationOne.csproj worden gelezen.& pause & exit /b 1)
title Rotation One - ALLE EXE maken

echo ============================================================
echo   ROTATION ONE %VER% - ALLE EXE MAKEN
echo ============================================================
echo.
where dotnet >nul 2>&1
if errorlevel 1 (echo FOUT: .NET 8 SDK niet gevonden.& pause & exit /b 1)

echo [1/9] Oude buildcache opruimen...
for %%D in (bin obj "RotationOne.Server\bin" "RotationOne.Server\obj" "RotationOne.ServerConsole\bin" "RotationOne.ServerConsole\obj" EXE_Publish) do if exist "%%~D" rmdir /s /q "%%~D"
mkdir "EXE_Publish\Client" >nul 2>&1
mkdir "EXE_Publish\Server" >nul 2>&1
mkdir "EXE_Publish\Server\Console" >nul 2>&1
mkdir "EXE_Publish\Server\ServerClient" >nul 2>&1

echo [2/9] Solution herstellen...
dotnet restore "RotationOne.sln"
if errorlevel 1 goto :fail

echo [3/9] ALLE PROJECTEN EERST COMPILEREN...
dotnet build "RotationOne.sln" -c Release --no-restore -p:DebugType=None -p:DebugSymbols=false
if errorlevel 1 goto :fail

echo [4/9] Gewone remote Client publiceren...
dotnet publish "RotationOne.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:DebugType=None -p:DebugSymbols=false -o "%CD%\EXE_Publish\Client"
if errorlevel 1 goto :fail

echo [5/9] Volledige Server Client publiceren...
dotnet publish "RotationOne.csproj" -c Release -r win-x64 --self-contained true -p:AssemblyName=RotationOne.ServerClient -p:Product="Rotation One Server Client" -p:PublishSingleFile=false -p:DebugType=None -p:DebugSymbols=false -o "%CD%\EXE_Publish\Server\ServerClient"
if errorlevel 1 goto :fail

echo [6/9] Server publiceren...
dotnet publish "RotationOne.Server\RotationOne.Server.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:DebugType=None -p:DebugSymbols=false -o "%CD%\EXE_Publish\Server"
if errorlevel 1 goto :fail

echo [7/9] Server Console publiceren...
dotnet publish "RotationOne.ServerConsole\RotationOne.ServerConsole.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:DebugType=None -p:DebugSymbols=false -o "%CD%\EXE_Publish\Server\Console"
if errorlevel 1 goto :fail

echo [8/9] Tools en handleiding kopieren...
if exist "ClientTools" xcopy /E /I /Y "ClientTools" "%CD%\EXE_Publish\Client\Tools" >nul
if exist "RotationOne.Server\Tools" xcopy /E /I /Y "RotationOne.Server\Tools" "%CD%\EXE_Publish\Server\Tools" >nul
if exist "README.md" copy /Y "README.md" "%CD%\EXE_Publish\README.md" >nul

if not exist "%CD%\EXE_Publish\Client\RotationOne.exe" goto :fail
if not exist "%CD%\EXE_Publish\Server\RotationOne.Server.exe" goto :fail
if not exist "%CD%\EXE_Publish\Server\ServerClient\RotationOne.ServerClient.exe" goto :fail
if not exist "%CD%\EXE_Publish\Server\Console\RotationOne.ServerConsole.exe" goto :fail

echo [9/9] Klaar.
echo.
echo ============================================================
echo   ALLE ROTATION ONE EXE'S ZIJN GEMAAKT
echo ============================================================
echo Remote Client: EXE_Publish\Client\RotationOne.exe
echo Server:        EXE_Publish\Server\RotationOne.Server.exe
echo Server Client: EXE_Publish\Server\ServerClient\RotationOne.ServerClient.exe
echo Console:       EXE_Publish\Server\Console\RotationOne.ServerConsole.exe
echo API-poort:     5500
echo Webpoort:      5501
echo.
explorer "%CD%\EXE_Publish"
pause
exit /b 0
:fail
echo.
echo BUILD MISLUKT. Bekijk de fout hierboven.
pause
exit /b 1

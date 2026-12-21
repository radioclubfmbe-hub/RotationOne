@echo off
setlocal
cd /d "%~dp0.."
set "VER="
for /f "usebackq delims=" %%V in (`powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0..\..\Build\Get-Version.ps1"`) do set "VER=%%V"
if not defined VER set "VER=?"
echo ============================================================
echo   ROTATION ONE SERVER %VER%
echo ============================================================
if not exist "RotationOne.Server.exe" (
  echo RotationOne.Server.exe niet gevonden in:
  echo %CD%
  echo.
  echo Publiceer eerst het serverproject of gebruik BUILD_AND_PUBLISH_ALL.cmd.
  pause
  exit /b 1
)
"RotationOne.Server.exe"
if not %errorlevel%==0 (
  echo.
  echo Rotation One Server stopte met foutcode %errorlevel%.
  pause
)

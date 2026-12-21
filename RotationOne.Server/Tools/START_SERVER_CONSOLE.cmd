@echo off
cd /d "%~dp0.."
if not exist "Console\RotationOne.ServerConsole.exe" (
  echo RotationOne.ServerConsole.exe niet gevonden in Server\Console.
  pause
  exit /b 1
)
start "" "Console\RotationOne.ServerConsole.exe"

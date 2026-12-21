@echo off
cd /d "%~dp0.."
if not exist serverconfig.json (
  echo serverconfig.json niet gevonden.
  pause
  exit /b 1
)
start "" notepad.exe "%CD%\serverconfig.json"

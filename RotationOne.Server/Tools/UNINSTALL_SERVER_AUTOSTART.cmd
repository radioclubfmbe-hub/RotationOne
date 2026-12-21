@echo off
net session >nul 2>&1
if not %errorlevel%==0 (
  powershell -NoProfile -ExecutionPolicy Bypass -Command "Start-Process -FilePath '%ComSpec%' -Verb RunAs -ArgumentList '/c','""%~f0""'"
  exit /b
)
schtasks /Delete /TN "Rotation One Server" /F
echo Automatisch starten verwijderd.
pause

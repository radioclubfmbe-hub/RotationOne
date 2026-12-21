@echo off
net session >nul 2>&1
if not %errorlevel%==0 (
  powershell -NoProfile -ExecutionPolicy Bypass -Command "Start-Process -FilePath '%ComSpec%' -Verb RunAs -ArgumentList '/c','""%~f0""'"
  exit /b
)
set EXE=%~dp0..\RotationOne.Server.exe
if not exist "%EXE%" (
  echo RotationOne.Server.exe niet gevonden.
  pause
  exit /b 1
)
schtasks /Create /TN "Rotation One Server" /TR "\"%EXE%\"" /SC ONSTART /RL HIGHEST /F
echo.
echo Rotation One Server zal vanaf nu automatisch starten bij Windows-start.
pause

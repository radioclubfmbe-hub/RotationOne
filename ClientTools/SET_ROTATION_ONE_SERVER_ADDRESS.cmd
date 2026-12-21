@echo off
setlocal
echo ============================================================
echo   ROTATION ONE CLIENT - SERVERADRES INSTELLEN
echo ============================================================
set /p SERVER=Serveradres, bv http://192.168.1.50:5090: 
if "%SERVER%"=="" exit /b 1
powershell -NoProfile -ExecutionPolicy Bypass -Command "$folder=Join-Path $env:LOCALAPPDATA 'VersuzMusicPlanner'; New-Item -ItemType Directory -Force -Path $folder|Out-Null; @{UseServer=$true;ServerAddress='%SERVER%'}|ConvertTo-Json|Set-Content -Encoding UTF8 (Join-Path $folder 'remote-client.json'); Write-Host 'Opgeslagen.'"
pause

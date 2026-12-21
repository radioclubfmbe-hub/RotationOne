@echo off
cd /d "%~dp0.."
for /f %%P in ('powershell -NoProfile -Command "(Get-Content -Raw 'serverconfig.json' | ConvertFrom-Json).Port"') do set PORT=%%P
echo Test http://127.0.0.1:%PORT%/api/health
powershell -NoProfile -ExecutionPolicy Bypass -Command "try { Invoke-RestMethod -Uri 'http://127.0.0.1:%PORT%/api/health' -TimeoutSec 5 ^| ConvertTo-Json -Depth 6 } catch { Write-Host ('MISLUKT: ' + $_.Exception.Message) -ForegroundColor Red; exit 1 }"
pause

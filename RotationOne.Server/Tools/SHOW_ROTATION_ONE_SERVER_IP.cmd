@echo off
cd /d "%~dp0.."
for /f %%P in ('powershell -NoProfile -Command "$c=Get-Content -Raw 'serverconfig.json'^|ConvertFrom-Json;$c.Port"') do set APIPORT=%%P
for /f %%P in ('powershell -NoProfile -Command "$c=Get-Content -Raw 'serverconfig.json'^|ConvertFrom-Json;$c.WebPort"') do set WEBPORT=%%P
echo ============================================================
echo   ROTATION ONE - SERVERADRESSEN
 echo ============================================================
powershell -NoProfile -Command "$ips=Get-NetIPAddress -AddressFamily IPv4 -ErrorAction SilentlyContinue ^| Where-Object {$_.IPAddress -notlike '127.*' -and $_.IPAddress -notlike '169.254.*'} ^| Select-Object -ExpandProperty IPAddress -Unique; foreach($ip in $ips){Write-Host ('Client/API: http://' + $ip + ':%APIPORT%');Write-Host ('Web:        http://' + $ip + ':%WEBPORT%');Write-Host ''}"
echo Op server zelf: API http://127.0.0.1:%APIPORT%  Web http://127.0.0.1:%WEBPORT%
pause

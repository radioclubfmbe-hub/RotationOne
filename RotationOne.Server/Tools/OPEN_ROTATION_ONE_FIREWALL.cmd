@echo off
setlocal EnableExtensions
net session >nul 2>&1
if not %errorlevel%==0 (
  powershell -NoProfile -ExecutionPolicy Bypass -Command "Start-Process -FilePath '%ComSpec%' -Verb RunAs -ArgumentList '/c','""%~f0""'"
  exit /b
)
cd /d "%~dp0.."
for /f %%P in ('powershell -NoProfile -Command "(Get-Content -Raw 'serverconfig.json' ^| ConvertFrom-Json).Port"') do set APIPORT=%%P
for /f %%P in ('powershell -NoProfile -Command "$c=Get-Content -Raw 'serverconfig.json' ^| ConvertFrom-Json; if($c.WebPort){$c.WebPort}else{[int]$c.Port+1}"') do set WEBPORT=%%P
netsh advfirewall firewall delete rule name="Rotation One API" >nul 2>&1
netsh advfirewall firewall delete rule name="Rotation One Web" >nul 2>&1
netsh advfirewall firewall add rule name="Rotation One API" dir=in action=allow protocol=TCP localport=%APIPORT% profile=any enable=yes
netsh advfirewall firewall add rule name="Rotation One Web" dir=in action=allow protocol=TCP localport=%WEBPORT% profile=any enable=yes
echo.
echo Rotation One firewall klaar:
echo   API/client TCP %APIPORT%
echo   Web        TCP %WEBPORT%
echo.
echo Bij een externe/cloud firewall of router moeten deze poorten daar ook toegestaan/doorgestuurd worden.
pause

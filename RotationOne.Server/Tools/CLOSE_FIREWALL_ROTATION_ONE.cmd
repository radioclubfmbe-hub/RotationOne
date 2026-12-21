@echo off
net session >nul 2>&1
if not %errorlevel%==0 (powershell -NoProfile -ExecutionPolicy Bypass -Command "Start-Process -FilePath '%ComSpec%' -Verb RunAs -ArgumentList '/c','""%~f0""'" & exit /b)
netsh advfirewall firewall delete rule name="Rotation One API" >nul 2>&1
netsh advfirewall firewall delete rule name="Rotation One Web" >nul 2>&1
netsh advfirewall firewall delete rule name="Rotation One API 5500" >nul 2>&1
netsh advfirewall firewall delete rule name="Rotation One Web 5501" >nul 2>&1
netsh advfirewall firewall delete rule name="Rotation One Server TCP" >nul 2>&1
echo Rotation One firewallregels verwijderd.
pause

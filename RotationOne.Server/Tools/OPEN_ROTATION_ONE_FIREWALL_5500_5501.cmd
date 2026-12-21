@echo off
setlocal
net session >nul 2>&1
if not %errorlevel%==0 (powershell -NoProfile -Command "Start-Process -FilePath '%ComSpec%' -Verb RunAs -ArgumentList '/c','""%~f0""'" & exit /b)
netsh advfirewall firewall delete rule name="Rotation One API 5500" >nul 2>&1
netsh advfirewall firewall delete rule name="Rotation One Web 5501" >nul 2>&1
netsh advfirewall firewall add rule name="Rotation One API 5500" dir=in action=allow protocol=TCP localport=5500 profile=any enable=yes
netsh advfirewall firewall add rule name="Rotation One Web 5501" dir=in action=allow protocol=TCP localport=5501 profile=any enable=yes
echo API 5500 en Web 5501 zijn geopend in Windows Firewall.
pause

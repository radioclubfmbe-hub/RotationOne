@echo off
setlocal
cd /d "%~dp0.."
for /f %%P in ('powershell -NoProfile -Command "(Get-Content -Raw 'serverconfig.json' | ConvertFrom-Json).Port"') do set PORT=%%P
set DEFAULTURL=http://127.0.0.1:%PORT%
powershell -NoProfile -ExecutionPolicy Bypass -Command ^
  "$url=Read-Host 'Serveradres [%DEFAULTURL%]'; if(-not $url){$url='%DEFAULTURL%'};" ^
  "$admin=Read-Host 'Admin gebruikersnaam [admin]'; if(-not $admin){$admin='admin'};" ^
  "$sec=Read-Host 'Admin wachtwoord' -AsSecureString; $pwd=[Runtime.InteropServices.Marshal]::PtrToStringAuto([Runtime.InteropServices.Marshal]::SecureStringToBSTR($sec));" ^
  "$login=Invoke-RestMethod -Method Post -Uri ($url.TrimEnd('/') + '/api/auth/login') -ContentType 'application/json' -Body (@{userName=$admin;password=$pwd}|ConvertTo-Json);" ^
  "$name=Read-Host 'Nieuwe gebruikersnaam'; $display=Read-Host 'Weergavenaam'; $nsec=Read-Host 'Nieuw wachtwoord' -AsSecureString; $npwd=[Runtime.InteropServices.Marshal]::PtrToStringAuto([Runtime.InteropServices.Marshal]::SecureStringToBSTR($nsec)); $isAdmin=(Read-Host 'Administrator? j/n') -match '^[jJyY]';" ^
  "$headers=@{Authorization=('Bearer ' + $login.token)}; $body=@{userName=$name;displayName=$display;password=$npwd;isAdministrator=$isAdmin;enabled=$true;permissions=@()}|ConvertTo-Json; Invoke-RestMethod -Method Post -Uri ($url.TrimEnd('/') + '/api/admin/users') -Headers $headers -ContentType 'application/json' -Body $body | Out-Host; Write-Host 'Gebruiker opgeslagen.'"
pause

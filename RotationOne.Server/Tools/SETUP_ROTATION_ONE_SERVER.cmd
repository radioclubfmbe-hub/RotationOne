@echo off
setlocal EnableExtensions
net session >nul 2>&1
if not %errorlevel%==0 (powershell -NoProfile -ExecutionPolicy Bypass -Command "Start-Process -FilePath '%ComSpec%' -Verb RunAs -ArgumentList '/c','""%~f0""'" & exit /b)
cd /d "%~dp0.."
set "VER="
for /f "usebackq delims=" %%V in (`powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0..\..\Build\Get-Version.ps1"`) do set "VER=%%V"
if not defined VER set "VER=?"
echo ============================================================
echo   ROTATION ONE SERVER %VER% - SETUP
echo ============================================================
echo API/client standaard 5500 - Web standaard 5501.
echo ENTER behoudt de huidige waarde.
echo.
powershell -NoProfile -ExecutionPolicy Bypass -Command ^
  "$p='serverconfig.json'; $c=Get-Content -Raw $p|ConvertFrom-Json;" ^
  "if(-not $c.PSObject.Properties['WebPort']){$c|Add-Member -NotePropertyName WebPort -NotePropertyValue 5501}; if(-not $c.PSObject.Properties['ServerMairListDatabasePath']){$c|Add-Member -NotePropertyName ServerMairListDatabasePath -NotePropertyValue ''}; if(-not $c.PSObject.Properties['ServerMairListReadOnly']){$c|Add-Member -NotePropertyName ServerMairListReadOnly -NotePropertyValue $true}; if(-not $c.PSObject.Properties['UseOriginalMairListPathsDirectly']){$c|Add-Member -NotePropertyName UseOriginalMairListPathsDirectly -NotePropertyValue $true}; if(-not $c.PSObject.Properties['WebUiEnabled']){$c|Add-Member -NotePropertyName WebUiEnabled -NotePropertyValue $true}; if(-not $c.PSObject.Properties['PlayoutPathRoot']){$c|Add-Member -NotePropertyName PlayoutPathRoot -NotePropertyValue $c.ExportRoot}; if(-not $c.PSObject.Properties['PlayoutPathMappings']){$c|Add-Member -NotePropertyName PlayoutPathMappings -NotePropertyValue @()};" ^
  "$v=Read-Host ('API/clientpoort ['+$c.Port+']');if($v){$c.Port=[int]$v};$v=Read-Host ('Webpoort ['+$c.WebPort+']');if($v){$c.WebPort=[int]$v};" ^
  "$v=Read-Host ('Centraal VMP ['+$c.ProjectPath+']');if($v){$c.ProjectPath=$v};$v=Read-Host ('mAirList .mldb op deze server ['+$c.ServerMairListDatabasePath+']');if($v){$c.ServerMairListDatabasePath=$v};$v=Read-Host ('UploadAudioRoot ['+$c.UploadAudioRoot+']');if($v){$c.UploadAudioRoot=$v};$v=Read-Host ('TrafficRoot ['+$c.TrafficRoot+']');if($v){$c.TrafficRoot=$v};$v=Read-Host ('ExportRoot fysiek ['+$c.ExportRoot+']');if($v){$c.ExportRoot=$v};$v=Read-Host ('PlayoutPathRoot ['+$c.PlayoutPathRoot+']');if($v){$c.PlayoutPathRoot=$v};" ^
  "$c|ConvertTo-Json -Depth 10|Set-Content -Encoding UTF8 $p; Write-Host 'Configuratie veilig opgeslagen.'"
call "%~dp0OPEN_ROTATION_ONE_FIREWALL.cmd"

@echo off
setlocal
cd /d "%~dp0.."
set "VER="
for /f "usebackq delims=" %%V in (`powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0..\..\Build\Get-Version.ps1"`) do set "VER=%%V"
if not defined VER set "VER=?"
echo ============================================================
echo   ROTATION ONE %VER% - CONTROLE SERVER MUZIEKPADEN
echo ============================================================
echo.
powershell -NoProfile -ExecutionPolicy Bypass -Command ^
  "$cfg = Get-Content -Raw 'serverconfig.json' | ConvertFrom-Json;" ^
  "Write-Host 'TOEGESTANE AUDIOMAPPEN:' -ForegroundColor Cyan;" ^
  "foreach($r in @($cfg.AllowedAudioRoots)){ if(Test-Path -LiteralPath $r){Write-Host ('  OK   ' + $r) -ForegroundColor Green}else{Write-Host ('  FOUT ' + $r) -ForegroundColor Red} };" ^
  "Write-Host '';" ^
  "Write-Host 'PADVERTALINGEN:' -ForegroundColor Cyan;" ^
  "if(-not $cfg.AudioPathMappings -or @($cfg.AudioPathMappings).Count -eq 0){Write-Host '  Geen server-padmappings ingesteld.' -ForegroundColor Yellow}else{foreach($m in @($cfg.AudioPathMappings)){ $dest=Test-Path -LiteralPath $m.ServerRoot; if($dest){$c='Green';$s='OK  '}else{$c='Red';$s='FOUT'}; Write-Host ('  ' + $s + '  ' + $m.SourceRoot + '  -->  ' + $m.ServerRoot) -ForegroundColor $c }};" ^
  "Write-Host '';" ^
  "Write-Host ('Automatisch uniek-bestandsnaamherstel: ' + [bool]$cfg.FileNameRecoveryEnabled);" ^
  "Write-Host '';" ^
  "Write-Host 'Als hier FOUT staat, pas de paden aan via SETTINGS > Server muziekopslag / Media Check of voer SETUP_ROTATION_ONE_SERVER.cmd opnieuw uit.'"
echo.
pause

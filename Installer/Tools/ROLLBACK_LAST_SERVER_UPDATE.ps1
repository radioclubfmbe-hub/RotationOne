$ErrorActionPreference = 'Stop'
function Is-Administrator {
    $identity=[Security.Principal.WindowsIdentity]::GetCurrent()
    $principal=New-Object Security.Principal.WindowsPrincipal($identity)
    return $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}
if(-not (Is-Administrator)) {
    $args="-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`""
    Start-Process powershell.exe -Verb RunAs -ArgumentList $args
    exit
}
$reg='HKLM:\Software\RotationOne'
if(!(Test-Path $reg)){ throw 'Geen Rotation One Setup-installatie gevonden.' }
$install=(Get-ItemProperty $reg -Name InstallPath -ErrorAction Stop).InstallPath
$backupRoot=Join-Path $env:ProgramData 'RotationOne\Updates\ServerBackups'
if(!(Test-Path $backupRoot)){ throw 'Er is nog geen serverupdate-backup gevonden.' }
$backup=Get-ChildItem $backupRoot -Directory | Sort-Object LastWriteTimeUtc -Descending | Select-Object -First 1
if(!$backup){ throw 'Er is nog geen serverupdate-backup gevonden.' }
if(Get-Process -Name 'RotationOne.Server' -ErrorAction SilentlyContinue){ throw 'Stop RotationOne.Server eerst gecontroleerd.' }
$dest=Join-Path $install 'Server'
robocopy $backup.FullName $dest /E /COPY:DAT /DCOPY:T /R:1 /W:1 /XJ /XD ServerClient Data Music Projects Backups Logs Updates | Out-Host
if($LASTEXITCODE -ge 8){ throw "Serverrollback mislukt (Robocopy $LASTEXITCODE)." }
Set-ItemProperty $reg -Name ServerVersion -Value $backup.Name
Write-Host "Serverrollback klaar: $($backup.Name). serverconfig.json en data zijn niet teruggezet." -ForegroundColor Green
Read-Host 'Druk Enter om te sluiten'

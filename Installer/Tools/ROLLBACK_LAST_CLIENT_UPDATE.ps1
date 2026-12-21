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
$backupRoot=Join-Path $env:ProgramData 'RotationOne\Updates\ClientBackups'
if(!(Test-Path $backupRoot)){ throw 'Er is nog geen clientupdate-backup gevonden.' }

$backup=Get-ChildItem $backupRoot -Directory | Sort-Object LastWriteTimeUtc -Descending | Select-Object -First 1
if(!$backup){ throw 'Er is nog geen clientupdate-backup gevonden.' }

$running=Get-Process -Name 'RotationOne','RotationOne.ServerClient' -ErrorAction SilentlyContinue
if($running){ throw 'Sluit Rotation One en Rotation One Server Client eerst volledig af en probeer opnieuw.' }

Write-Host "Rotation One clientrollback naar backup $($backup.Name)" -ForegroundColor Cyan
$clientBackup=Join-Path $backup.FullName 'Client'
$serverClientBackup=Join-Path $backup.FullName 'ServerClient'
if(Test-Path $clientBackup){
    robocopy $clientBackup (Join-Path $install 'Client') /E /COPY:DAT /DCOPY:T /R:1 /W:1 /XJ | Out-Host
    if($LASTEXITCODE -ge 8){ throw "Clientrollback mislukt (Robocopy $LASTEXITCODE)." }
}
if(Test-Path $serverClientBackup){
    robocopy $serverClientBackup (Join-Path $install 'Server\ServerClient') /E /COPY:DAT /DCOPY:T /R:1 /W:1 /XJ | Out-Host
    if($LASTEXITCODE -ge 8){ throw "Server Client rollback mislukt (Robocopy $LASTEXITCODE)." }
}

Set-ItemProperty $reg -Name Version -Value $backup.Name
Write-Host "Rollback klaar. Rotation One-versie is teruggezet naar $($backup.Name)." -ForegroundColor Green
Read-Host 'Druk Enter om te sluiten'

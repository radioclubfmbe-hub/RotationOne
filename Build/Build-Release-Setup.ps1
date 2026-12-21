param(
    [Parameter(Mandatory=$false)][string]$Version = "",
    [string]$PreviousPublishManifest = "",
    [switch]$SkipBuild
)

$ErrorActionPreference = 'Stop'
$Root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
[xml]$project = Get-Content -Raw (Join-Path $Root 'RotationOne.csproj')
$ProjectVersion = [string](@($project.Project.PropertyGroup.Version | Where-Object { $_ }) | Select-Object -First 1)
if ([string]::IsNullOrWhiteSpace($ProjectVersion)) { throw 'Version ontbreekt in RotationOne.csproj.' }
if ([string]::IsNullOrWhiteSpace($Version)) {
    $Version = $ProjectVersion
}
elseif ($Version -ne $ProjectVersion) {
    throw "Versiemismatch: releasebuilder kreeg $Version, maar RotationOne.csproj staat op $ProjectVersion. Pas alleen RotationOne.csproj aan en bouw daarna opnieuw."
}
$PublishRoot = Join-Path $Root 'EXE_Publish'
$ReleaseDir = Join-Path $Root (Join-Path 'RELEASES' $Version)
$StageRoot = Join-Path $ReleaseDir 'UPDATE_Stage'
$ClientStage = Join-Path $StageRoot 'ClientUpdate'
$ServerStage = Join-Path $StageRoot 'ServerUpdate'

function Step([string]$s) { Write-Host "`n==> $s" -ForegroundColor Cyan }
function Fail([string]$s) { throw $s }
function Rel([string]$base,[string]$file) {
    $baseFull = [IO.Path]::GetFullPath($base).TrimEnd('\') + '\'
    $fileFull = [IO.Path]::GetFullPath($file)
    $baseUri = New-Object System.Uri($baseFull)
    $fileUri = New-Object System.Uri($fileFull)
    return [System.Uri]::UnescapeDataString($baseUri.MakeRelativeUri($fileUri).ToString()).Replace('/', '\')
}
function Hash([string]$file) { return (Get-FileHash $file -Algorithm SHA256).Hash.ToLowerInvariant() }
function EnsureDir([string]$p) { New-Item -ItemType Directory -Path $p -Force | Out-Null }

function Find-Iscc {
    $candidates = @(
        "$env:ProgramFiles\Inno Setup 7\ISCC.exe",
        "${env:ProgramFiles(x86)}\Inno Setup 7\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
    )
    foreach($p in $candidates) { if($p -and (Test-Path $p)) { return $p } }
    return $null
}

function Find-SignTool {
    $roots=@(
        "$env:ProgramFiles(x86)\Windows Kits\10\bin",
        "$env:ProgramFiles\Windows Kits\10\bin"
    )
    foreach($root in $roots) {
        if(!$root -or !(Test-Path $root)) { continue }
        $candidate=Get-ChildItem $root -Filter signtool.exe -Recurse -ErrorAction SilentlyContinue |
            Where-Object { $_.FullName -match '\\x64\\signtool\.exe$' } |
            Sort-Object FullName -Descending | Select-Object -First 1
        if($candidate){ return $candidate.FullName }
    }
    return $null
}

function Sign-ReleaseFiles([string[]]$files) {
    $thumb=[string]$env:ROTATIONONE_SIGN_THUMBPRINT; $thumb=$thumb.Trim()
    $pfx=[string]$env:ROTATIONONE_SIGN_PFX; $pfx=$pfx.Trim()
    if(!$thumb -and !$pfx) {
        Write-Host 'Geen code-signingcertificaat ingesteld. EXE''s blijven functioneel maar Windows SmartScreen kan extra waarschuwen.' -ForegroundColor Yellow
        return
    }
    $signtool=Find-SignTool
    if(!$signtool){ Fail 'Code signing is ingesteld, maar signtool.exe werd niet gevonden.' }
    $timestamp=[string]$env:ROTATIONONE_TIMESTAMP_URL; $timestamp=$timestamp.Trim()
    foreach($file in $files | Where-Object { Test-Path $_ }) {
        $args=@('sign','/fd','SHA256')
        if($thumb){ $args += @('/sha1',$thumb) }
        else {
            $args += @('/f',$pfx)
            if($env:ROTATIONONE_SIGN_PASSWORD){ $args += @('/p',$env:ROTATIONONE_SIGN_PASSWORD) }
        }
        if($timestamp){ $args += @('/tr',$timestamp,'/td','SHA256') }
        $args += $file
        & $signtool @args
        if($LASTEXITCODE -ne 0){ Fail "Ondertekenen mislukt: $file" }
    }
}

function Copy-Tree([string]$source,[string]$dest) {
    if(!(Test-Path $source)) { Fail "Bronmap ontbreekt: $source" }
    EnsureDir $dest
    Get-ChildItem $source -Recurse -File | ForEach-Object {
        $r=Rel $source $_.FullName
        $d=Join-Path $dest $r
        EnsureDir ([IO.Path]::GetDirectoryName($d))
        Copy-Item $_.FullName $d -Force
    }
}

function Build-Manifest([string]$root) {
    $rows=@()
    if(Test-Path $root) {
        Get-ChildItem $root -Recurse -File | Sort-Object FullName | ForEach-Object {
            $rows += [pscustomobject]@{ path=(Rel $root $_.FullName).Replace('\','/'); sha256=(Hash $_.FullName); size=$_.Length }
        }
    }
    return $rows
}

function Copy-Changed([string]$source,[string]$dest,[hashtable]$previous,[string]$prefix,[string[]]$excludeNames=@(),[string[]]$excludePrefixes=@()) {
    EnsureDir $dest
    Get-ChildItem $source -Recurse -File | ForEach-Object {
        $rel=(Rel $source $_.FullName).Replace('\','/')
        if($excludeNames -contains $_.Name) { return }
        foreach($ep in $excludePrefixes) { if($rel.StartsWith($ep,[StringComparison]::OrdinalIgnoreCase)) { return } }
        $key=($prefix.TrimEnd('/')+'/'+$rel).ToLowerInvariant()
        $sha=Hash $_.FullName
        if($previous.Count -gt 0 -and $previous.ContainsKey($key) -and $previous[$key] -eq $sha) { return }
        $target=Join-Path $dest $rel
        EnsureDir ([IO.Path]::GetDirectoryName($target))
        Copy-Item $_.FullName $target -Force
    }
}

Step "Releasemap voorbereiden"
if(Test-Path $ReleaseDir) { Remove-Item $ReleaseDir -Recurse -Force }
EnsureDir $ReleaseDir
EnsureDir $ClientStage
EnsureDir $ServerStage

if(-not $SkipBuild) {
    Step ".NET solution herstellen en compileren"
    Push-Location $Root
    try {
        dotnet restore 'RotationOne.sln'; if($LASTEXITCODE -ne 0){ Fail 'dotnet restore mislukt' }
        dotnet build 'RotationOne.sln' -c Release --no-restore -p:DebugType=None -p:DebugSymbols=false; if($LASTEXITCODE -ne 0){ Fail 'dotnet build mislukt' }

        if(Test-Path $PublishRoot){ Remove-Item $PublishRoot -Recurse -Force }
        EnsureDir (Join-Path $PublishRoot 'Client')
        EnsureDir (Join-Path $PublishRoot 'Server')
        EnsureDir (Join-Path $PublishRoot 'Server\Console')
        EnsureDir (Join-Path $PublishRoot 'Server\ServerClient')

        Step "Remote Client publiceren"
        dotnet publish 'RotationOne.csproj' -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:DebugType=None -p:DebugSymbols=false -o (Join-Path $PublishRoot 'Client'); if($LASTEXITCODE -ne 0){ Fail 'Client publish mislukt' }
        Step "Server Client publiceren"
        dotnet publish 'RotationOne.csproj' -c Release -r win-x64 --self-contained true -p:AssemblyName=RotationOne.ServerClient -p:Product='Rotation One Server Client' -p:PublishSingleFile=false -p:DebugType=None -p:DebugSymbols=false -o (Join-Path $PublishRoot 'Server\ServerClient'); if($LASTEXITCODE -ne 0){ Fail 'Server Client publish mislukt' }
        Step "Server publiceren"
        dotnet publish 'RotationOne.Server\RotationOne.Server.csproj' -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:DebugType=None -p:DebugSymbols=false -o (Join-Path $PublishRoot 'Server'); if($LASTEXITCODE -ne 0){ Fail 'Server publish mislukt' }
        Step "Server Console publiceren"
        dotnet publish 'RotationOne.ServerConsole\RotationOne.ServerConsole.csproj' -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:DebugType=None -p:DebugSymbols=false -o (Join-Path $PublishRoot 'Server\Console'); if($LASTEXITCODE -ne 0){ Fail 'Console publish mislukt' }

        if(Test-Path (Join-Path $Root 'ClientTools')) { Copy-Item (Join-Path $Root 'ClientTools\*') (Join-Path $PublishRoot 'Client') -Recurse -Force }
        if(Test-Path (Join-Path $Root 'RotationOne.Server\Tools')) { EnsureDir (Join-Path $PublishRoot 'Server\Tools'); Copy-Item (Join-Path $Root 'RotationOne.Server\Tools\*') (Join-Path $PublishRoot 'Server\Tools') -Recurse -Force }
    }
    finally { Pop-Location }
}

if(!(Test-Path (Join-Path $PublishRoot 'Client\RotationOne.exe'))) { Fail 'EXE_Publish\Client\RotationOne.exe ontbreekt.' }
if(!(Test-Path (Join-Path $PublishRoot 'Server\RotationOne.Server.exe'))) { Fail 'EXE_Publish\Server\RotationOne.Server.exe ontbreekt.' }
if(!(Test-Path (Join-Path $PublishRoot 'Server\ServerClient\RotationOne.ServerClient.exe'))) { Fail 'Server Client ontbreekt.' }

Step "Publish-manifest maken"
$fullManifest=Build-Manifest $PublishRoot
$manifestObject=[pscustomobject]@{ product='Rotation One'; version=$Version; createdUtc=[DateTimeOffset]::UtcNow.ToString('o'); files=$fullManifest }
$manifestObject | ConvertTo-Json -Depth 6 | Set-Content (Join-Path $ReleaseDir 'publish-manifest.json') -Encoding UTF8

if(!$PreviousPublishManifest) {
    $releaseRoot=Join-Path $Root 'RELEASES'
    if(Test-Path $releaseRoot) {
        $candidates=@()
        Get-ChildItem $releaseRoot -Directory -ErrorAction SilentlyContinue | ForEach-Object {
            $manifest=Join-Path $_.FullName 'publish-manifest.json'
            if($_.Name -ne $Version -and (Test-Path $manifest)) {
                try { $parsed=[Version]$_.Name; $candidates += [pscustomobject]@{ Version=$parsed; Manifest=$manifest } } catch { }
            }
        }
        $previousRelease=$candidates | Sort-Object Version -Descending | Select-Object -First 1
        if($previousRelease) {
            $PreviousPublishManifest=$previousRelease.Manifest
            Write-Host "Vorige release automatisch gevonden: $($previousRelease.Version)" -ForegroundColor DarkCyan
        }
    }
}

$previous=@{}
if($PreviousPublishManifest -and (Test-Path $PreviousPublishManifest)) {
    Step "Vorige publish-manifest vergelijken"
    $old=Get-Content $PreviousPublishManifest -Raw | ConvertFrom-Json
    foreach($f in $old.files){ $previous[$f.path.ToLowerInvariant()]=$f.sha256.ToLowerInvariant() }
} else {
    Write-Host "Geen vorige publish-manifest: deze eerste updater bevat alle veilige programmabestanden." -ForegroundColor Yellow
}

Step "Client UPDATE staging maken"
Copy-Changed (Join-Path $PublishRoot 'Client') (Join-Path $ClientStage 'Client') $previous 'Client'
Copy-Changed (Join-Path $PublishRoot 'Server\ServerClient') (Join-Path $ClientStage 'ServerClient') $previous 'Server/ServerClient'

# Zorg dat de primaire executable altijd aanwezig is, ook wanneer alleen metadata veranderde.
if(!(Test-Path (Join-Path $ClientStage 'Client\RotationOne.exe'))) { Copy-Item (Join-Path $PublishRoot 'Client\RotationOne.exe') (Join-Path $ClientStage 'Client\RotationOne.exe') -Force }
if(!(Test-Path (Join-Path $ClientStage 'ServerClient\RotationOne.ServerClient.exe'))) { Copy-Item (Join-Path $PublishRoot 'Server\ServerClient\RotationOne.ServerClient.exe') (Join-Path $ClientStage 'ServerClient\RotationOne.ServerClient.exe') -Force }

Step "Server UPDATE staging maken"
$serverExclude=@('serverconfig.json')
$serverPrefixes=@('ServerClient/','Console/','Tools/')
Copy-Changed (Join-Path $PublishRoot 'Server') $ServerStage $previous 'Server' $serverExclude $serverPrefixes
if(!(Test-Path (Join-Path $ServerStage 'RotationOne.Server.exe'))) { Copy-Item (Join-Path $PublishRoot 'Server\RotationOne.Server.exe') (Join-Path $ServerStage 'RotationOne.Server.exe') -Force }

(Build-Manifest $ClientStage) | ConvertTo-Json -Depth 5 | Set-Content (Join-Path $ReleaseDir 'client-update-files.json') -Encoding UTF8
(Build-Manifest $ServerStage) | ConvertTo-Json -Depth 5 | Set-Content (Join-Path $ReleaseDir 'server-update-files.json') -Encoding UTF8

Step "ZIP pakketten maken"
Compress-Archive -Path (Join-Path $PublishRoot '*') -DestinationPath (Join-Path $ReleaseDir "RotationOne_${Version}_FULL.zip") -CompressionLevel Optimal
Compress-Archive -Path (Join-Path $ClientStage '*') -DestinationPath (Join-Path $ReleaseDir "RotationOne_${Version}_UPDATE.zip") -CompressionLevel Optimal

Step "Installer-introtekst controleren"
$bootstrapPath = Join-Path $Root ("Installer\BOOTSTRAP_{0}.txt" -f $Version)
if(!(Test-Path $bootstrapPath)) {
    @"
ROTATION ONE $Version – INSTALLATIE / UPDATE

INSTALLATIEMAP
De Setup toont altijd de Rotation One-hoofdmap. Je kunt de voorgestelde map wijzigen of een bestaande Rotation One-map kiezen.

BESTAANDE ROTATION ONE-INSTALLATIE?
Kies de bestaande hoofdmap waarin Client en/of Server staat. Een bestaande Server\serverconfig.json en bestaande data worden niet blind vervangen.

OUDE INSTELLINGEN?
De FULL Setup kan optioneel een andere/oude Rotation One-map lezen en veilige instellingen/data importeren. Bestaande doelbestanden worden niet stilzwijgend overschreven.

NIEUWE PC?
Gebruik de voorgestelde installatiemap of kies zelf een andere locatie.

Deze tekst is automatisch door de Rotation One release-builder aangemaakt omdat voor deze versie nog geen specifieke BOOTSTRAP-tekst aanwezig was.
"@ | Set-Content $bootstrapPath -Encoding UTF8
}

Step "Installerbestanden valideren"
$requiredInstallerFiles = @(
    (Join-Path $Root 'Installer\RotationOne.Full.iss'),
    (Join-Path $Root 'Installer\RotationOne.ClientUpdate.iss'),
    (Join-Path $Root 'Installer\RotationOne.ServerUpdate.iss'),
    (Join-Path $Root 'Installer\Tools\IMPORT_OLD_SETTINGS.ps1'),
    (Join-Path $Root 'Installer\Tools\ROLLBACK_LAST_CLIENT_UPDATE.ps1'),
    (Join-Path $Root 'Installer\Tools\ROLLBACK_LAST_SERVER_UPDATE.ps1'),
    $bootstrapPath
)
foreach($required in $requiredInstallerFiles) {
    if(!(Test-Path $required)) { Fail "Vereist installerbestand ontbreekt: $required" }
}

Step "Inno Setup EXE's compileren"
$iscc=Find-Iscc
if(!$iscc){ Fail 'ISCC.exe niet gevonden. Installeer Inno Setup 6/7 op deze build-pc.' }
& $iscc "/DAppVersion=$Version" "/DBuildRoot=$PublishRoot" "/O$ReleaseDir" (Join-Path $Root 'Installer\RotationOne.Full.iss'); if($LASTEXITCODE -ne 0){ Fail 'FULL Setup compile mislukt' }
& $iscc "/DAppVersion=$Version" "/DUpdateRoot=$ClientStage" "/O$ReleaseDir" (Join-Path $Root 'Installer\RotationOne.ClientUpdate.iss'); if($LASTEXITCODE -ne 0){ Fail 'Client Update compile mislukt' }
& $iscc "/DAppVersion=$Version" "/DUpdateRoot=$ServerStage" "/O$ReleaseDir" (Join-Path $Root 'Installer\RotationOne.ServerUpdate.iss'); if($LASTEXITCODE -ne 0){ Fail 'Server Update compile mislukt' }

Step "Optionele Authenticode code signing"
Sign-ReleaseFiles @(
    (Join-Path $ReleaseDir "RotationOne_Setup_${Version}.exe"),
    (Join-Path $ReleaseDir "RotationOne_Update_${Version}.exe"),
    (Join-Path $ReleaseDir "RotationOne_Server_Update_${Version}.exe")
)

Step "Checksums en server-publicatiemetadata"
$checks=@()
Get-ChildItem $ReleaseDir -File | Where-Object {$_.Name -ne 'checksums.txt'} | Sort-Object Name | ForEach-Object { $checks += "$(Hash $_.FullName)  $($_.Name)" }
$checks | Set-Content (Join-Path $ReleaseDir 'checksums.txt') -Encoding ASCII
$updateExe=Join-Path $ReleaseDir "RotationOne_Update_${Version}.exe"
if(Test-Path $updateExe){
    [pscustomobject]@{
        version=$Version; minimumClientVersion='0.0.0'; mandatory=$false; enabled=$true;
        packageFileName=[IO.Path]::GetFileName($updateExe); sha256=Hash $updateExe; sizeBytes=(Get-Item $updateExe).Length;
        releaseNotes='Vul release notes in via Rotation One Web > Updates.'; publishedUtc=[DateTimeOffset]::UtcNow.ToString('o')
    } | ConvertTo-Json -Depth 4 | Set-Content (Join-Path $ReleaseDir 'current-release.example.json') -Encoding UTF8
}

Write-Host "`n============================================================" -ForegroundColor Green
Write-Host " ROTATION ONE $Version RELEASE KLAAR" -ForegroundColor Green
Write-Host "============================================================" -ForegroundColor Green
Write-Host "FULL setup:    RotationOne_Setup_$Version.exe"
Write-Host "Client update: RotationOne_Update_$Version.exe"
Write-Host "Server update: RotationOne_Server_Update_$Version.exe"
Write-Host "Map: $ReleaseDir"

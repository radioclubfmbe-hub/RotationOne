param(
    [Parameter(Mandatory=$true)][string]$OldInstallPath,
    [Parameter(Mandatory=$true)][string]$NewInstallPath,
    [int]$ImportServerConfig = 1,
    [int]$ImportServerData = 1,
    [int]$ImportProjectData = 0
)

$ErrorActionPreference = 'Stop'
$OldInstallPath = [IO.Path]::GetFullPath($OldInstallPath).TrimEnd('\')
$NewInstallPath = [IO.Path]::GetFullPath($NewInstallPath).TrimEnd('\')
$LogDir = Join-Path $NewInstallPath 'MigrationLogs'
New-Item -ItemType Directory -Path $LogDir -Force | Out-Null
$LogPath = Join-Path $LogDir ("settings-import-{0:yyyyMMdd-HHmmss}.log" -f (Get-Date))

function Write-Log([string]$Message) {
    $line = "[{0:yyyy-MM-dd HH:mm:ss}] {1}" -f (Get-Date), $Message
    Add-Content -LiteralPath $LogPath -Value $line -Encoding UTF8
}

function Copy-FileIfMissing([string]$Source, [string]$Destination) {
    if (!(Test-Path -LiteralPath $Source -PathType Leaf)) { return }
    if (Test-Path -LiteralPath $Destination -PathType Leaf) {
        Write-Log "BEHOUDEN bestaand doelbestand: $Destination"
        return
    }
    $parent = Split-Path -Parent $Destination
    if ($parent) { New-Item -ItemType Directory -Path $parent -Force | Out-Null }
    Copy-Item -LiteralPath $Source -Destination $Destination
    Write-Log "GEIMPORTEERD bestand: $Source -> $Destination"
}

function Copy-TreeMissing([string]$SourceRoot, [string]$DestinationRoot) {
    if (!(Test-Path -LiteralPath $SourceRoot -PathType Container)) { return }
    New-Item -ItemType Directory -Path $DestinationRoot -Force | Out-Null
    Get-ChildItem -LiteralPath $SourceRoot -Recurse -File -Force -ErrorAction Stop | ForEach-Object {
        $relative = $_.FullName.Substring($SourceRoot.Length).TrimStart('\')
        $target = Join-Path $DestinationRoot $relative
        if (Test-Path -LiteralPath $target -PathType Leaf) {
            Write-Log "BEHOUDEN bestaand doelbestand: $target"
        }
        else {
            $parent = Split-Path -Parent $target
            if ($parent) { New-Item -ItemType Directory -Path $parent -Force | Out-Null }
            Copy-Item -LiteralPath $_.FullName -Destination $target
            Write-Log "GEIMPORTEERD: $($_.FullName) -> $target"
        }
    }
}

try {
    Write-Log "Rotation One settings import gestart."
    Write-Log "Bron: $OldInstallPath"
    Write-Log "Doel: $NewInstallPath"

    if ($OldInstallPath.Equals($NewInstallPath, [StringComparison]::OrdinalIgnoreCase)) {
        Write-Log 'Bron en doel zijn gelijk; niets kopieren nodig. Bestaande settings blijven op hun plaats.'
        exit 0
    }

    if (!(Test-Path -LiteralPath $OldInstallPath -PathType Container)) {
        throw "Oude installatiemap bestaat niet: $OldInstallPath"
    }

    if ($ImportServerConfig -eq 1) {
        $configCandidates = @(
            (Join-Path $OldInstallPath 'Server\serverconfig.json'),
            (Join-Path $OldInstallPath 'serverconfig.json')
        )
        $sourceConfig = $configCandidates | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
        if ($sourceConfig) {
            Copy-FileIfMissing $sourceConfig (Join-Path $NewInstallPath 'Server\serverconfig.json')
        }
        else {
            Write-Log 'Geen oude serverconfig.json gevonden; standaardconfig van de nieuwe installatie blijft behouden.'
        }
    }

    if ($ImportServerData -eq 1) {
        # Beide historische locaties worden ondersteund en relatief behouden.
        Copy-TreeMissing (Join-Path $OldInstallPath 'ServerData') (Join-Path $NewInstallPath 'ServerData')
        Copy-TreeMissing (Join-Path $OldInstallPath 'Server\ServerData') (Join-Path $NewInstallPath 'Server\ServerData')
    }

    if ($ImportProjectData -eq 1) {
        foreach ($name in @('Data','Projects','Templates','Presets','Traffic')) {
            Copy-TreeMissing (Join-Path $OldInstallPath $name) (Join-Path $NewInstallPath $name)
        }

        # Losse project/databasebestanden in de hoofdmap: alleen wanneer het doelbestand nog niet bestaat.
        Get-ChildItem -LiteralPath $OldInstallPath -File -Force -ErrorAction SilentlyContinue |
            Where-Object { $_.Extension -in @('.vmp','.mldb') } |
            ForEach-Object { Copy-FileIfMissing $_.FullName (Join-Path $NewInstallPath $_.Name) }
    }

    Write-Log 'Import voltooid. Bestaande doelbestanden zijn bewust niet overschreven.'
    Write-Log 'Lokale clientprofielen onder %LOCALAPPDATA%\VersuzMusicPlanner blijven op dezelfde Windows-pc automatisch behouden.'
    exit 0
}
catch {
    Write-Log ("FOUT: " + $_.Exception.Message)
    Write-Log $_.ScriptStackTrace
    exit 1
}

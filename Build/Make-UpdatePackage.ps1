param(
    [string]$Version = "",
    [string]$OutputDir = "$PSScriptRoot\UpdatePackage"
)

$ErrorActionPreference = 'Stop'
$RepoRoot = Split-Path -Parent $PSScriptRoot

if ([string]::IsNullOrWhiteSpace($Version)) {
    [xml]$csproj = Get-Content (Join-Path $RepoRoot "RotationOne.csproj")
    $Version = ($csproj.Project.PropertyGroup.Version | Select-Object -First 1).Trim()
}

$PublishDir = Join-Path $OutputDir "publish"
if (Test-Path $PublishDir) { Remove-Item $PublishDir -Recurse -Force }
New-Item -ItemType Directory -Path $OutputDir -Force | Out-Null

Write-Host "1. Tests draaien..." -ForegroundColor Cyan
dotnet test (Join-Path $RepoRoot "RotationOne.Tests\RotationOne.Tests.csproj") -c Release

Write-Host "2. Rotation One ($Version) publiceren..." -ForegroundColor Cyan
dotnet publish (Join-Path $RepoRoot "RotationOne.csproj") -c Release -r win-x64 --self-contained false -p:Version=$Version -o $PublishDir

$ZipName = "RotationOne_$Version.zip"
$ZipPath = Join-Path $OutputDir $ZipName
if (Test-Path $ZipPath) { Remove-Item $ZipPath -Force }

Write-Host "3. Zip maken: $ZipName" -ForegroundColor Cyan
Compress-Archive -Path "$PublishDir\*" -DestinationPath $ZipPath -Force

$Hash = (Get-FileHash -Path $ZipPath -Algorithm SHA256).Hash
$ManifestPath = Join-Path $OutputDir "latest.json"
@{
    version      = $Version
    downloadUrl  = $ZipName
    sha256       = $Hash
    releaseNotes = "Rotation One $Version"
} | ConvertTo-Json | Set-Content -Path $ManifestPath -Encoding UTF8

Write-Host "Klaar! Upload deze 2 bestanden naar je GitHub Release:" -ForegroundColor Green
Write-Host " - $ZipPath"
Write-Host " - $ManifestPath"

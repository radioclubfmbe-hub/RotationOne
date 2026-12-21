$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
[xml]$project = Get-Content -Raw (Join-Path $root 'RotationOne.csproj')
$version = @($project.Project.PropertyGroup.Version | Where-Object { $_ }) | Select-Object -First 1
if ([string]::IsNullOrWhiteSpace([string]$version)) { throw 'Version ontbreekt in RotationOne.csproj.' }
[string]$version

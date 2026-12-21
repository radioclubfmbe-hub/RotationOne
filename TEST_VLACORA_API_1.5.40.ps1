param(
  [string]$BaseUrl = "http://127.0.0.1:5500",
  [string]$Key = "",
  [string]$StationId = ""
)

$ErrorActionPreference = "Stop"
$BaseUrl = $BaseUrl.TrimEnd('/')
if ([string]::IsNullOrWhiteSpace($Key)) {
  $secure = Read-Host "Rotation One Integration API key" -AsSecureString
  $ptr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure)
  try { $Key = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($ptr) }
  finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ptr) }
}
$headers = @{ Authorization = "Bearer $Key" }

function Test-Get([string]$Label, [string]$Path) {
  Write-Host "\n=== $Label ===" -ForegroundColor Cyan
  try {
    $result = Invoke-RestMethod -Uri "$BaseUrl$Path" -Headers $headers -Method Get -TimeoutSec 30
    $result | ConvertTo-Json -Depth 20
    return $result
  }
  catch {
    Write-Host "MISLUKT: $($_.Exception.Message)" -ForegroundColor Red
    return $null
  }
}

Write-Host "ROTATION ONE 1.5.40 - VLACORA API TEST" -ForegroundColor Green
Write-Host "Base URL: $BaseUrl"

Test-Get "Health (publiek)" "/api/v1/health" | Out-Null
$cap = Test-Get "Capabilities" "/api/v1/integration/capabilities"
$stations = Test-Get "Stations" "/api/v1/stations"

if ([string]::IsNullOrWhiteSpace($StationId) -and $stations) {
  $first = @($stations)[0]
  if ($first) { $StationId = [string]$first.id }
}
if (-not [string]::IsNullOrWhiteSpace($StationId)) {
  Write-Host "\nStation voor detailtests: $StationId" -ForegroundColor Yellow
  Test-Get "Combined revisions" "/api/v1/stations/$([uri]::EscapeDataString($StationId))/revisions" | Out-Null
  Test-Get "Music folders" "/api/v1/stations/$([uri]::EscapeDataString($StationId))/music/folders" | Out-Null
  Test-Get "Charts" "/api/v1/stations/$([uri]::EscapeDataString($StationId))/charts" | Out-Null
}
else {
  Write-Host "\nGeen station gevonden; stationdetailtests overgeslagen." -ForegroundColor Yellow
}

Write-Host "\nKlaar. Laat WriteCharts tijdens de eerste tests uit." -ForegroundColor Green

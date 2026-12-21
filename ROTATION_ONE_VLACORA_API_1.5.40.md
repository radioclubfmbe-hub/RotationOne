# Rotation One 1.5.40 – VLACORA API sneltest

Gebruik dezelfde Bearer-key als voor de bestaande Integration API.

```powershell
$base = "http://127.0.0.1:5500"
$key = "JOUW_KEY"
$h = @{ Authorization = "Bearer $key" }
```

## Capabilities

```powershell
Invoke-RestMethod "$base/api/v1/integration/capabilities" -Headers $h | ConvertTo-Json -Depth 10
```

## Stations

```powershell
Invoke-RestMethod "$base/api/v1/stations" -Headers $h | ConvertTo-Json -Depth 10
```

Vervang hieronder `VersuzHits` door een station-ID uit die response.

## Revisions

```powershell
Invoke-RestMethod "$base/api/v1/stations/VersuzHits/revisions" -Headers $h | ConvertTo-Json -Depth 10
```

## Muziekmappen

```powershell
$folders = Invoke-RestMethod "$base/api/v1/stations/VersuzHits/music/folders" -Headers $h
$folders | ConvertTo-Json -Depth 10
```

Kies een `id` uit de mapresponse:

```powershell
Invoke-RestMethod "$base/api/v1/stations/VersuzHits/music/folders/123/songs" -Headers $h | ConvertTo-Json -Depth 10
```

## Hitlijsten

```powershell
$charts = Invoke-RestMethod "$base/api/v1/stations/VersuzHits/charts" -Headers $h
$charts | ConvertTo-Json -Depth 20
```

Daarna met een `chartId` uit de response:

```powershell
$editions = Invoke-RestMethod "$base/api/v1/stations/VersuzHits/charts/CHART_ID/editions" -Headers $h
$editions | ConvertTo-Json -Depth 20
```

En met een `editionId`:

```powershell
Invoke-RestMethod "$base/api/v1/stations/VersuzHits/charts/CHART_ID/editions/EDITION_ID" -Headers $h | ConvertTo-Json -Depth 30
```

## Write-test

Doe dit pas met een key waarvoor **WriteCharts** aanstaat en liefst eerst op een testeditie.

```powershell
$edition = Invoke-RestMethod "$base/api/v1/stations/VersuzHits/charts/CHART_ID/editions/EDITION_ID" -Headers $h
$body = @{
  baseRevision = $edition.revision
  validFrom = $edition.validFrom
  validTo = $edition.validTo
  size = $edition.size
  entries = $edition.entries
} | ConvertTo-Json -Depth 30

Invoke-RestMethod -Method Put `
  -Uri "$base/api/v1/stations/VersuzHits/charts/CHART_ID/editions/EDITION_ID" `
  -Headers $h `
  -ContentType "application/json" `
  -Body $body | ConvertTo-Json -Depth 20
```

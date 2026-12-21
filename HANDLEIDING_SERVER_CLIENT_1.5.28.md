# Rotation One 1.5.28 — Safe Restore

## Basis
Deze build is rechtstreeks gemaakt vanaf de aangeleverde Rotation One 1.5.23 Remote Save Hotfix. De projectmapping en laadvolgorde zijn niet vervangen door de experimentele loaders uit 1.5.24–1.5.27.

## Grote projecten
- Desktop: `.vmp` rechtstreeks via FileStream naar het bestaande SaveModel.
- Opslaan: rechtstreeks naar FileStream; lokale validatie bouwt geen tweede volledige SaveModel.
- Web stationselector: lichte stationindex, zonder Songs/playlisturen in RAM te laden.
- Web playlist/mix/templatefuncties: zelfde 1.5.23 JsonObject-logica, maar bestand wordt rechtstreeks als stream geopend.
- Server projectupload: 1.5.23 streaming uploadhotfix en `MaxUploadBytes` blijven behouden.

## Playout One
Het `/api/v1/...` en SignalR-contract is hetzelfde gebleven als in 1.5.23. Update Playout One niet voor deze herstelrelease.

## Build
Gebruik `BUILD_AND_PUBLISH_ALL.cmd`. Dit publiceert Client, Server, ServerClient en Console in `EXE_Publish`.

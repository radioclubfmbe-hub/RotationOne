# Rotation One 1.5.20 ↔ Playout One 0.11.0

## Server
Rotation One Server blijft de bron van waarheid voor planning, externe items, nieuws, opgenomen shows en mixpunten.

Standaard:
- API: `http://<rotation-server>:5500`
- Web Control Center: `http://<rotation-server>:5501`
- SignalR: `/hubs/playout`
- Schedule cache horizon: 7 dagen

`RotationOne.Server/serverconfig.json` bevat:

```json
{
  "PlayoutIntegrationEnabled": true,
  "IntegrationAllowLoopbackWithoutKey": true,
  "IntegrationApiKey": "",
  "IntegrationScheduleDays": 7,
  "PlayoutHeartbeatTimeoutSeconds": 35,
  "ExternalItemLockMinutes": 30
}
```

Bij de eerste serverstart wordt een lege `IntegrationApiKey` automatisch gevuld met een random key en terug opgeslagen. Gebruik die key in Playout One wanneer Playout One niet op dezelfde computer draait.

## Belangrijkste endpoints
- `GET /api/v1/health`
- `GET /api/v1/stations`
- `GET /api/v1/stations/{station}/schedule?from=...&to=...`
- `GET /api/v1/stations/{station}/schedule/revision`
- `GET /api/v1/stations/{station}/schedule/coverage`
- `GET /api/v1/assets/{assetId}`
- `GET /api/v1/assets/{assetId}/content`
- `POST /api/v1/playout/heartbeat`
- `POST /api/v1/playout/item-started`
- `POST /api/v1/playout/item-finished`
- `POST /api/v1/playout/item-failed`
- `GET /api/v1/control-center`

Remote API-verkeer gebruikt header `X-RotationOne-Key`.

## DJ-opnames
1. Maak/gebruik een extern profiel van type `Opgenomen show`.
2. Voeg DJ's toe in de DJ-bibliotheek.
3. Geef elke DJ een eigen `SourceFolder` en eventueel `FilePattern`.
4. Kies de DJ in de dropdown van de juiste weekdag.
5. `UseNewestMatchingFile` zorgt dat het nieuwste geldige bestand uit die map wordt gekozen.
6. Binnen `ExternalItemLockMinutes` voor uitzending wordt de gekozen opname vastgezet.

## Fail-safe
Playout One bewaart zelf een lokale schedule/media-cache. Een tijdelijke Rotation One API-storing mag de draaiende StationEngine nooit stoppen of herstarten.

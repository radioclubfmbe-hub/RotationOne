# Rotation One ↔ Playout One Integration API 1.5.37

## API-key beheren

Open op de server-pc:

1. `RotationOne.ServerConsole.exe`
2. **Integration API-sleutels beheren**
3. Klik **+ Nieuwe API-key**
4. Geef de key een herkenbare naam, bv. `Playout One - Versuz`
5. Laat voor een normale Playout One-koppeling alle rechten actief.
6. Klik **Opslaan** en herstart `RotationOne.Server`.

Gebruik de gegenereerde sleutel in Playout One als:

- header `X-RotationOne-Key: <key>`, of
- `Authorization: Bearer <key>`.

Voor de SignalR-hub blijft `access_token=<key>` ondersteund.

## Aanbevolen sleutelverdeling

Gebruik niet één sleutel voor alles. Maak bijvoorbeeld aparte keys voor:

- `Playout One productie`
- `RadioHub`
- `Test / ontwikkeling`

Als één koppeling wordt vervangen of een sleutel lekt, kun je alleen die key roteren of intrekken.

## Rechten

| Recht | Betekenis |
|---|---|
| Status | algemene integration/capabilities/control-center lezen |
| Stations | stations en playout-config lezen |
| Playlists | schedules, revision, coverage en diagnostics lezen |
| Media | assets en media-resolve gebruiken |
| Playout→RO | heartbeat, item-started, item-finished en item-failed sturen |
| Planning write | schedule-change meldingen en toekomstige schedule-write endpoints |
| Realtime | `/hubs/playout` SignalR-hub gebruiken |

## Migratie vanaf 1.5.36

De bestaande `IntegrationApiKey` wordt automatisch als **Standaard / legacy** opgenomen met alle rechten. Playout One hoeft daardoor niet meteen een nieuwe key te krijgen.

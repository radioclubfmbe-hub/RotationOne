# Rotation One 1.5.40 – VLACORA / RadioHub Integration API

## Doel
Rotation One blijft de **source of truth** voor muziek, muziekmappen, schedules en hitlijsten. VLACORA/RadioHub kan deze data nu rechtstreeks via de bestaande Integration API lezen in plaats van demo- of dubbel opgeslagen data te gebruiken.

## Nieuwe read-only API voor muziek

- `GET /api/v1/stations/{stationId}/music/folders`
- `GET /api/v1/stations/{stationId}/music/folders/{folderId}/songs`
- `GET /api/v1/stations/{stationId}/music/songs/{songId}`

De folders en songs komen rechtstreeks uit het actieve centrale `.vmp`-project. De songresponse bevat o.a. artiest, titel, Rotation One-folders, duur, energie, genre, taal, jaar, BPM, ISRC, Spotify-ID en station-specifieke actief/categorie-informatie.

## Nieuwe hitlijst-API

- `GET /api/v1/stations/{stationId}/charts`
- `GET /api/v1/stations/{stationId}/charts/revision`
- `GET /api/v1/stations/{stationId}/charts/{chartId}/editions`
- `GET /api/v1/stations/{stationId}/charts/{chartId}/editions/{editionId}`
- `PUT /api/v1/stations/{stationId}/charts/{chartId}/editions/{editionId}`

Wekelijkse `RankedList`-edities worden per `ChartName` als één hitlijstfamilie aangeboden. Een editie behoudt zijn bestaande Rotation One GUID als `editionId`.

## Veilige write-back

Hitlijstwijzigingen via `PUT`:

- delen dezelfde centrale mutatie-gate als de bestaande webplaylisteditor;
- maken eerst een projectbackup in de bestaande server-backupmap;
- worden via een tijdelijk bestand + validatie atomisch opgeslagen;
- behouden bestaande stabiele songlinks waar mogelijk;
- vullen stabiele linkmetadata aan wanneer VLACORA een geldige `SongId` meestuurt;
- schrijven een auditregel naar `ServerData/integration-history.jsonl`;
- sturen na succes `ChartRevisionChanged` en `IntegrationDomainChanged` via de bestaande SignalR-hub.

`BaseRevision` is optioneel. Als VLACORA later een edition-revision meestuurt, kan Rotation One een gelijktijdige wijziging als HTTP 409 blokkeren.

## Zuinig revision-endpoint

- `GET /api/v1/stations/{stationId}/revisions`

Geeft kleine tokens terug voor:

- `schedule`
- `music`
- `charts`
- `project`

Zo kan VLACORA eerst revisions vergelijken en pas daarna een volledige lijst, map of schedule ophalen.

## Capabilities

`GET /api/v1/integration/capabilities` meldt nu ook:

- `supportsMusicFolders`
- `supportsMusicSongs`
- `supportsCharts`
- `supportsChartEditions`
- `supportsChartWrite`
- `supportsCombinedRevisions`

plus de route-templates.

## API-keyrechten

Nieuwe rechten in Rotation One Server Console:

- `ReadMusic`
- `ReadCharts`
- `WriteCharts`

De knop **Alleen lezen** geeft Music/Charts read, maar zet `WriteCharts` uit. Bestaande keys uit 1.5.39 blijven backwards-compatible. `ReadMusic` en `ReadCharts` staan bij migratie leesbaar, maar het nieuwe `WriteCharts` staat **standaard uit** totdat je dit bewust in Server Console inschakelt. Maak voor VLACORA bij voorkeur een aparte sleutel en schakel alleen de nodige rechten in.

## Projectformaat

Geen nieuw verplicht `.vmp`-projectformaat. Bestaande `Songs`, `LocalFolders` en `RankedLists` worden rechtstreeks gebruikt.

# Rotation One 1.5.45 — Late-binding External Item API

Datum: 2026-09-03

## Doel

1.5.45 vormt de serverhelft van Playout One 0.11.22 voor nieuws, opgenomen programma's, DJ-files en andere dynamische externe audio.

## Nieuwe endpoint

`GET /api/v1/stations/{stationId}/external-items/{itemId}/resolve?sourceHourUtc=...`

Deze endpoint:

- zoekt exact het geplande item in zijn logische Rotation One-bronuur;
- gebruikt de bestaande `ExternalSourceFolder`, `ExternalFilePattern` en `ExternalUseNewestFile`-instellingen;
- resolveert het actuele bestand zonder de volledige 7-daagse schedule te bouwen;
- geeft een nieuwe AssetId terug op basis van pad + bestandsgrootte + wijzigingsdatum;
- retourneert last-write, leeftijd, stale-status, fallbackstatus en verwachte duur;
- blijft licht beschikbaar naast de planner-prioritylogica.

## Immutable AssetId

Een AssetId mag vanaf 1.5.45 nooit ineens andere bytes gaan leveren wanneer een extern systeem hetzelfde pad overschrijft. De asset-download valideert daarom opnieuw lengte + LastWriteUtc. Is de bron na resolve veranderd, dan wordt de oude asset niet meer geserveerd en laat Playout One de volgende poll de nieuwe revisie ophalen.

## Contractuitbreiding

De schedule API stuurt nu ook door:

- `ExternalFallbackMode`
- `ExternalFallbackFileName`
- `ExternalExpectedDurationSeconds`

De bestaande externe velden uit 1.5.04+ blijven behouden.

## Behouden

- 1.5.44 centrale versiebron en geïntegreerde VoiceTrack Studio.
- 1.5.43 songexport op ieder toestel.
- 1.5.42 uurcheckpoints/rolling planning history.
- 1.5.41 planning-priority en retry.

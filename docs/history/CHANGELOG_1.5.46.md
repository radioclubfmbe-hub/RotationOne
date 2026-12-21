# Rotation One 1.5.46 — Dynamic External Cue Metadata

## Externe resolver koppelt cues aan de actuele file
De endpoint

`GET /api/v1/stations/{stationId}/external-items/{itemId}/resolve?sourceHourUtc=...`

retourneert vanaf 1.5.46 naast de actuele AssetId ook:

- `CueRevision`
- `CueSource`
- `CueInSeconds`
- `FadeInSeconds`
- `StartNextSeconds`
- `FadeOutSeconds`
- `FadeEndSeconds`
- `CueOutSeconds`

## Companion MMD
Rotation One zoekt bij de werkelijk geresolvde externe audio naar zowel `bestand.ext.mmd` als `bestand.mmd`. Een bruikbare MMD krijgt een revision op basis van sidecar-grootte + `LastWriteTimeUtc`.

Als geen geldige MMD bestaat, retourneert de resolver `CueSource = safe-full-file`. Playout One 0.11.23 gebruikt dan zijn conservatieve AutoCue op de gedownloade actuele audio en valt desnoods terug op de fysieke volledige duur.

## Waarom dit nodig is
Een dynamische bron kan dezelfde bestandsnaam blijven gebruiken terwijl de inhoud en duur verandert. De geplande cueposities mogen dan niet uit de eerdere file blijven komen. Audio revision en cue revision worden daarom voortaan afzonderlijk bijgehouden.

## Behouden uit 1.5.45
- lightweight per-item late-binding resolver;
- geen volledige 7-daagse schedule-materialisatie voor externe refresh;
- immutable AssetId-validatie op lengte + wijzigingsdatum;
- fallback/age/status metadata;
- alle planner-priority/checkpoint/versioning/VoiceTrack-functionaliteit uit eerdere releases.

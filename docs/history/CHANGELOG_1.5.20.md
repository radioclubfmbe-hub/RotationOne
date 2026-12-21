# Rotation One 1.5.20 – Control Center, DJ delivery & Playout One API

## Control Center
- Eén webpagina voor alle stations met playlistdekking, plannerstatus, laatste export, nieuws, opgenomen shows en Playout One-status.
- Playlistdekking wordt getoond als exacte eindtijd, uren en dagen.
- Waarschuwingen voor ontbrekende/stale externe items, mislukte planning, te korte playlistdekking en ontbrekende Playout-heartbeats.
- Drill-down naar de playlist van een station vanuit dezelfde webpagina.

## DJ / opgenomen shows
- Een showdag kan rechtstreeks een DJ kiezen via een dropdown.
- Elke DJ kan een eigen serverbronmap en bestandspatroon krijgen.
- Rotation One kiest automatisch het nieuwste geldige audiobestand uit die DJ-map.
- De oude weekrotatie-CSV blijft beschikbaar als backwards-compatible fallback.
- Dynamische shows kunnen tot kort vóór uitzending opnieuw worden geresolved; binnen de ingestelde lock-window wordt het gekozen bestand vastgezet.
- Ontbrekende shows en nieuws verschijnen in het Control Center.

## Native Playout One integratie
- Nieuwe `/api/v1` REST API en `/hubs/playout` SignalR hub in RotationOne.Server zelf.
- 7-daagse schedule-feed inclusief cue/fade/start-next/gain/sweeper/markerdata.
- Asset-ID's en range-enabled media endpoint voor remote Playout One caches.
- API-key authenticatie voor remote verkeer; loopback kan expliciet zonder key worden toegestaan.
- Playout One kan heartbeats en item-start/item-finish/item-fail events terugmelden.
- TPI/MMD export blijft behouden voor mAirList en andere bestaande workflows.

## Compatibiliteit
- SaveFormatVersion is 1.5.20.
- Bestaande externe profielen zonder DJ-selectie blijven werken via de oude weekrotatie.
- Bestaande nieuws- en externe itemprofielen blijven behouden.

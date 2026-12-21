# Rotation One → Playout One external item contract (1.5.04)

Rotation One plant externe bronnen logisch. Playout One hoort ze vlak voor airtime opnieuw te resolven wanneer `resolveAtPlayout=true`.

Per externe positie zijn er twee metadata-dragers:

1. TPI `R`-comment met prefix `ROEXTERNAL1:` gevolgd door Base64URL JSON.
2. Een sibling `.roexternal.json` naast de uur-TPI.

Belangrijke velden:
- `profileId`: blijvende Rotation One profiel-ID.
- `kind`: Nieuws / Opgenomen show / Extern audio.
- `targetDate` / `start`: bedoelde uitzenddatum/tijd.
- `sourceFolder` + `filePattern`.
- `useNewestFile`.
- `resolveAtPlayout`.
- `maxAgeMinutes`.
- `preloadMinutes` / `pollSeconds`.
- `fallbackMode` / `fallbackFile`.
- `dj` / `rds`.
- `expectedDurationSeconds` / `plannedDurationSeconds`.

## Gewenst gedrag in Playout One
- Begin `preloadMinutes` vóór start met resolven.
- Hercontroleer om de `pollSeconds` tot de bron READY is of de startgrens is bereikt.
- Voor nieuws: wijs materiaal ouder dan `maxAgeMinutes` af.
- Controleer dat het audiobestand leesbaar is vóór TAKE/START.
- Bij `Reservebestand` gebruik fallbackFile wanneer de hoofdbron ontbreekt/ongeldig is.
- Bij `Normale muziek` activeer een vooraf voorbereide automation/filler fallback; laat nooit stilte ontstaan.
- De server/StationEngine blijft master en de encoder/stream wordt niet herstart.

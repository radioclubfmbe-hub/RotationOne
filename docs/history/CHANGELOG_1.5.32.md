# Rotation One 1.5.32 — Logical source hour + safer TPI import

## API: logisch playlistuur blijft behouden
De Playout One API levert nu voor elk schedule-item `SourceHourStartUtc` naast `AirTimeUtc`.

`SourceHourStartUtc` is het uur waar het item structureel in Rotation One bij hoort. `AirTimeUtc` blijft de berekende starttijd binnen de uitgewerkte tijdlijn.

Dit voorkomt dat een uitgelopen item uit bijvoorbeeld het 13:00-log, met een berekende start om 14:02, door Playout One opnieuw onder het echte 14:00-log wordt gegroepeerd.

De schedule-revision hash bevat het bronuur, zodat wijzigingen in uur-eigendom ook als inhoudswijziging worden gezien.

## TPI / advertising: één ontbrekende audiofile stopt de periode niet meer
Bij remote/server-client TPI-import kan het uitlezen van een spotduur mislukken wanneer de file niet binnen `AllowedAudioRoots` ligt of tijdelijk niet bereikbaar is.

Vanaf 1.5.32:
- blijft het originele TPI-pad op het playlistitem bewaard;
- wordt de resolverfout als warning opgenomen;
- gebruikt Rotation One tijdelijk de bestaande 30-secondenfallback voor de duur;
- gaat de rest van de TPI/periode-import gewoon verder.

Zodra de server-audiomappen correct staan, wordt bij een volgende import opnieuw de echte audiolengte gebruikt.

## Compatibiliteit
Voor de volledige bronuurfix hoort deze release samen met Playout One 0.11.10 gebruikt te worden. Oudere Playout One-versies negeren het extra API-veld.

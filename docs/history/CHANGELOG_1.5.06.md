# Rotation One 1.5.06 – Server Media Check & padmigratie

Gebaseerd op v1.5.05 Server/Client via IP.

## Nieuw

- Apart `ServerFileName` en `ServerPathResolutionInfo` per song.
- Bestaande `FileName`, `LocalFileName` en `ManualLocalFileName` blijven behouden.
- Nieuwe server-media-instellingen:
  - meerdere toegestane audiomappen;
  - meerdere oud-pad → serverpad mappings;
  - optioneel automatisch herstel op unieke bestandsnaam.
- Nieuwe API-routes op `RotationOne.Server`:
  - `GET /api/media/config`
  - `PUT /api/media/config`
  - `POST /api/media/index/rebuild`
  - `POST /api/media/check`
- `/api/audio` en `/api/audio/info` lossen oude paden nu automatisch op via de server-mediaresolver.
- Volledige Media Check vanuit SETTINGS.
- Statussen: Exact, Mapped, Recovered, Ambiguous en Missing.
- Dubbele bestandsnamen worden nooit automatisch gekoppeld.
- Resultaten kunnen als CSV worden geëxporteerd.
- Gevonden serverpaden kunnen automatisch aan songs worden gekoppeld en centraal in het `.vmp` worden opgeslagen.
- Serverpad en serverstatus zichtbaar in de databasegrid.
- Server healthcheck toont aantal audiomappen en mappings.
- Serverconsole toont audiomappen, mappings en status van bestandsnaamherstel.
- `SETUP_ROTATION_ONE_SERVER.cmd` kan bij eerste installatie meteen één oude→nieuwe padmapping aanmaken.
- Nieuwe tools:
  - `CHECK_ROTATION_ONE_MEDIA_ROOTS.cmd`
  - `OPEN_SERVER_CONFIG.cmd`

## Veiligheid

De migratie is niet-destructief. Het oorspronkelijke mAirList-/bronpad wordt niet vervangen door het serverpad. Het serverpad wordt als extra veld opgeslagen. Daardoor kan een v1.5.06-project zijn oorspronkelijke paden blijven gebruiken indien nodig.

## Compatibiliteit

Bestaande v1.5.04/v1.5.05 `.vmp`-projecten kunnen worden geopend. Ontbrekende nieuwe velden krijgen lege/defaultwaarden en kunnen daarna via Media Check worden ingevuld.

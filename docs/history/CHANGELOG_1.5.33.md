# Rotation One 1.5.33 — multi-client save guard + authoritative server media roots

## Centrale projectveiligheid

- Server Client houdt bij welke fysieke projectrevision hij heeft geladen (pad, lengte en LastWriteUtc).
- Een Server Client met een oudere in-memory snapshot mag een nieuwer centraal `.vmp` niet meer overschrijven.
- De revision wordt nogmaals gecontroleerd vlak vóór de atomische `File.Move`, zodat ook een websave tijdens een grote serialisatie veilig is.
- Bij conflict wordt de save geblokkeerd met `STALE PROJECT WRITE GEBLOKKEERD`; de nieuwere web/serverplanning blijft behouden.
- Afsluiten van de Server Client schrijft het centrale project alleen nog wanneer er werkelijk lokale projectwijzigingen zijn. Alleen afsluiten is nooit meer een reden om een oud snapshot terug te schrijven.

## Server audioresolver

`AllowedAudioRoots` is vanaf 1.5.33 niet alleen een beveiligingslijst, maar ook de centrale zoekruimte voor playoutaudio.

Resolvervolgorde:
1. exact serverpad;
2. expliciete `AudioPathMappings`;
3. relatief pad onder elke `AllowedAudioRoot`;
4. langste unieke padstaart onder de roots (handig bij oude driveletters/shares);
5. ontbrekende extensie herstellen met ondersteunde audio-extensies;
6. unieke bestandsnaamindex als laatste fallback.

Voorbeeld: `jingles\\Versuz radio.wav` kan rechtstreeks gevonden worden als `C:\\RADIOCNO` in `AllowedAudioRoots` staat. Ook een oud pad zoals `G:\\Andere computers\\...\\RADIOCNO\\jingles\\Versuz radio.wav` kan via de unieke `jingles\\...`-staart worden teruggevonden.

## Playout One integration

- Nieuw authenticated endpoint: `GET /api/v1/media/resolve?path=...`.
- Een resolve registreert meteen een downloadbaar asset-ID voor Playout One.
- Wijzigingen aan media roots/index verhogen een aparte mediarevision (`mN`) en invalideren de schedulecache, zodat Playout One de nieuwe bereikbaarheid ziet zonder projectwijziging.
- Media Check rapporteert nu ook `RootRelative`, `SuffixRecovered` en `ExtensionRecovered`.

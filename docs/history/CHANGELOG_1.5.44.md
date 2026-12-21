# Rotation One 1.5.44 — centrale versiebron + geïntegreerde VoiceTrack Studio

Datum: 2026-09-03

## Versienummers eindelijk centraal

In oudere releases stonden op verschillende plaatsen nog handmatig ingevulde versies. Daardoor kon de installer al een nieuwe versie hebben terwijl een venstertitel, issue report, MMD-bestand, serverstatus of buildhelper nog een ouder nummer toonde.

Vanaf 1.5.44 is `RotationOne.csproj` de build-bron voor het actuele applicatieversienummer:

- Client, Server en Server Console staan op 1.5.44.
- De zichtbare clientversie wordt uit de draaiende assembly gelezen via `AppVersion1544`.
- Server/API/webstatus lezen de serverversie uit de serverassembly.
- MMD/exportmetadata en issue reports gebruiken de draaiende clientversie.
- Build-CMD's lezen de versie automatisch uit `RotationOne.csproj`.
- De releasebuilder stopt bij een expliciete versie die niet overeenkomt met `RotationOne.csproj`.
- Inno Setup krijgt dezelfde projectversie mee en schrijft die ook als Windows product/file version en registryversie.

`SaveFormatVersion = 1.5.29` blijft bewust ongewijzigd: dit is een compatibiliteits-/schema-indicator van het projectbestand, niet het actuele applicatieversienummer. Ook `X-RotationOne-FastSync/FastPlaylist = 1.5.29` blijven protocolmarkers en zijn dus geen UI-versienummers.

## VoiceTrack Studio volledig in Rotation One

De vroegere basisrecorder is uitgebreid tot een geïntegreerde VoiceTrack Studio. Er is geen aparte VoiceTrack-app nodig.

Workflow:

1. Open een uur in PLAYLISTS of DJ STUDIO.
2. Selecteer het item waarachter de voice track komt.
3. Kies **VoiceTrack Studio**.
4. Rotation One haalt de vorige/outro en volgende/intro lokaal of via de beveiligde server-auditioncache op.
5. Kies microfoon, neem op, luister terug en test vorige → voice track → volgende.
6. Sla op; in remote modus uploadt Rotation One de WAV naar de centrale server.
7. Optioneel opent Rotation One onmiddellijk vorige + VT + volgende in de Mix Editor voor overlap, ducking, cue/fade en timing.

### DJ Studio

- Nieuwe knop **VoiceTrack Studio** bij het geselecteerde DJ-uur.
- Nieuwe contextmenuactie **VoiceTrack Studio na dit item**.
- Playlistvenster behoudt dezelfde actie.

### Context-preview

- Vorige/outro beluisteren.
- Volgende/intro beluisteren.
- Voice track afzonderlijk terugluisteren.
- Volledige overgang vorige → VT → volgende testen.
- Voor de outgoing preview gebruikt Rotation One bij voorkeur Start Next, daarna Fade Out, Cue Out of het media-einde.
- Voor de incoming preview start Rotation One bij Cue In wanneer beschikbaar.

### Mix Editor

De Mix Editor ondersteunt vanaf 1.5.44 ook directe playlistaudio zonder `SongId`, vooral voice tracks:

- lokale WAV/MP3/etc. via `PlaylistItem.FileName`;
- `SERVER:`-audio via het fysieke serverpad op de Server Client of via beveiligde auditioncache op een remote client;
- waveformcache voor voice tracks;
- voice tracks doen mee in multitrack-preview;
- na opslaan kan automatisch exact vorige + VT + volgende als afmixselectie worden geopend.

## Behouden uit 1.5.43 en 1.5.42

- exporteer één of meerdere songs naar een lokale map op ieder toestel;
- server/client songdownload zonder SMB-share;
- uurcheckpoints en OOM-bescherming;
- rolling planning history over uren en dagen;
- planning-priority en automatische retry;
- cross-hour/cross-day planningregels blijven ongewijzigd.

## Buildstatus

De bron is in de Linux-controleomgeving statisch gevalideerd. Een echte Windows .NET/WPF/Inno-compile moet nog op de Windows build-pc worden uitgevoerd met `CONTROLEER_BUILD_EERST.cmd` en daarna `MAAK_RELEASE_SETUP.cmd`.

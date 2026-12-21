# Rotation One 1.5.47

## Fast Week Planning
Rotation One 1.5.47 versnelt week- en multi-stationplanning zonder de chronologische separation/historylogica binnen een station los te laten. RotationOne.Server kan meerdere stations in geïsoleerde workers tegelijk plannen, verdeelt het CPU-budget en beperkt automatisch parallelisme bij hoge geheugenbehoefte. Daarnaast worden Coming Up-hooks bij meerdere Turbo-varianten pas op de winnende variant gerenderd en worden kleine progress-file writes gebatched.

Zie `CHANGELOG_1.5.47.md`.

---

# Rotation One 1.5.46

## Late-bound cue metadata voor externe audio
Rotation One 1.5.46 breidt de lichte per-item resolver van 1.5.45 uit met cue-metadata voor de **actuele** externe file. Voor nieuws, opgenomen programma's, DJ-files en generieke externe audio wordt een companion MMD naast de werkelijk geresolvde bron gelezen. De API retourneert een aparte `CueRevision` plus Cue In, Fade In, Start Next, Fade Out, Fade End en Cue Out.

Hierdoor kan Playout One 0.11.23 een nieuw bulletin/showbestand nooit meer combineren met cueposities van de vorige file. Is er geen bruikbare MMD, dan meldt Rotation One `safe-full-file` en laat Playout One de actuele audio conservatief analyseren. Een MMD-wijziging kan bovendien worden opgepikt zonder de audio opnieuw te downloaden.

De immutable AssetId-beveiliging van 1.5.45 blijft behouden.

Zie `CHANGELOG_1.5.46.md`.

---

# Rotation One 1.5.44

## Centrale versienummers + VoiceTrack Studio
Rotation One gebruikt voortaan de draaiende assembly/projectversie voor de zichtbare versie-informatie. De releasebuilder leest `RotationOne.csproj` en weigert een afwijkende installer-versie. Hierdoor kunnen client, server, webstatus, MMD/issue metadata en setup niet meer ongemerkt op verschillende releaseversies blijven staan.

VoiceTrack Studio is volledig geïntegreerd in PLAYLISTS en DJ STUDIO: vorige/outro en volgende/intro voorbeluisteren, microfoonopname, overgangstest, centrale remote upload en optioneel meteen vorige + voice track + volgende openen in de Mix Editor. De Mix Editor ondersteunt daarvoor nu ook directe audio-items zonder SongId, inclusief waveform en multitrack-preview.

Zie `CHANGELOG_1.5.44.md`, `VERSIONING_1.5.44.md` en `VOICETRACK_STUDIO_1.5.44.md`.

---

# Rotation One 1.5.43

## 1.5.43 songexport op elk toestel
Selecteer in de database één of meerdere songs en kies **Exporteer selectie**. De doelmap is een map op de pc waarop de Rotation One Client draait. In server/clientmodus wordt ontbrekende audio rechtstreeks via Rotation One Server naar dat toestel gestreamd; een gedeelde netwerkschijf is niet nodig. Losse database-mapvensters ondersteunen dezelfde multi-select export. Bestaande bestanden worden niet overschreven.

De uurcheckpointplanner, rolling planning history en alle cross-hour/cross-day regels van 1.5.42 blijven ongewijzigd.

Zie `CHANGELOG_1.5.43.md`.

---

# Rotation One 1.5.42

## 1.5.42 planner stability
Serverplanning gebruikt nu veilige uurcheckpoints en kan bij dezelfde projectsnapshot hervatten. De rolling planning history blijft actief, zodat song-/artiestafstand, SameHourOfDayProtection, SlidingDayOffsetWindow en de stationbrede anti-klokcyclus niet per uur resetten. De 97%-publish gebruikt BEST-uurfragmenten en vermijdt de vroegere dubbele full-project geheugenpiek.
Deze release voegt de **VLACORA / RadioHub Integration API** toe bovenop de volledige 1.5.39-basis. Rotation One blijft de bron van waarheid; de HUB kan nu echte muziekfolders, songs en hitlijsten uitlezen.

- echte muziekfolders + songs per station via de Integration API;
- echte `RankedList` hitlijsten en edities via REST;
- optionele veilige hitlijst-write-back met backup + atomische save;
- gecombineerde revisions voor zuinige synchronisatie;
- aparte API-keyrechten `ReadMusic`, `ReadCharts` en `WriteCharts`;
- capabilities vertellen VLACORA automatisch welke functies beschikbaar zijn;
- bestaande schedules, Playout One-koppeling, Voice Track Recorder, installerpad/settingsimport en projectdata blijven behouden.

Zie `CHANGELOG_1.5.42.md` en `ROTATION_ONE_VLACORA_API_1.5.42.md`.

---

# Rotation One 1.5.38

Deze release voegt een **ingebouwde Voice Track Recorder** toe aan de bestaande Rotation One Client, zonder de planner, Mix Editor, API-keylaag of het projectformaat te vervangen.

- Rechtermuisknop op een playlistitem → **🎙 Voice track opnemen na dit item**.
- Microfoon/input kiezen, live meter, opnemen, stoppen, terugluisteren en opnieuw opnemen.
- Playlist wijzigt pas na **Opslaan in playlist**.
- Lokale WAV-opslag per station/datum; in server/clientmodus wordt de bestaande centrale audio-upload hergebruikt.
- Opname wordt als het bestaande itemtype `Voice track` opgeslagen.

Zie `CHANGELOG_1.5.38.md`.

---

# Rotation One 1.5.36

Deze release voegt de professionele Setup/Updater en centrale clientupdate-distributie toe bovenop de volledige 1.5.35-functionaliteit.

## 1.5.36 – centrale Setup, updates en clientmeldingen

- FULL Setup + aparte Client Update + aparte Server Update via Inno Setup.
- Rotation One Server is de centrale update authority en bewaart installer + SHA256 + versiebeleid.
- Alle ingelogde clients melden hun versie en krijgen updates realtime via SignalR, met HTTP-fallback.
- Optionele en verplichte updates, compatibiliteitsgrens, downloadprogress en lokale SHA256-controle.
- Nieuwe Web > Updates-pagina met release upload, clientversie-overzicht, release intrekken en maintenance-meldingen.
- Componentgerichte backups en rollbackhelpers zonder project/config/database/muziek te overschrijven.
- `MAAK_RELEASE_SETUP.cmd` bouwt de professionele releaseoutput.

**1.5.36 is de bootstraprelease:** installeer deze één keer via de FULL Setup op bestaande 1.5.35-pc's. Vanaf 1.5.38 kunnen die clients zichzelf via de centrale server laten bijwerken.

Zie `CHANGELOG_1.5.36.md` en `UPDATE_SYSTEM_1.5.36.md`.


## 1.5.35 – online TPI, playlistversies en Playout One-style Web Mix Editor

- Online TPI-refresh leest uitsluitend de TPI-map op Rotation One Server en resolveert reclame-audio via de server-audioroots.
- Reclameblokken kunnen in bestaande playlists worden ververst zonder de muziek opnieuw te plannen.
- Per online planningjob kan 1–50 playlistversies worden gekozen.
- De online Mix Editor is herbouwd volgens de werkende Playout One-browserarchitectuur: IndexedDB-audiocache, WebAudio, waveforms, playhead, PFL, slepen van B/Start Next, sweepers, zoom en server-side opslaan.

Zie `CHANGELOG_1.5.35.md` voor details.


## 1.5.34 – vaste API/snapshot-planning + veilig gelijktijdig werken

- Elke serverplanning start met één volledige actuele projectsnapshot; de planner gebruikt nooit nog oude projectdata uit warm geheugen.
- Andere gebruikers mogen tijdens de planning via Web, externe client of Server Client blijven opslaan; de lopende job wordt niet opnieuw gestart.
- Na afloop worden alleen de berekende playlisturen in het actuele centrale project gemerged. Templates, regels, rooster en andere nieuwere wijzigingen blijven onaangeroerd.
- Als exact hetzelfde playlistuur tijdens de job gewijzigd werd, wordt dat uur niet overschreven en verschijnt het als conflict.
- Web Client en Server Client tonen projectrevision, snapshotrevision en wijzigings-/conflictstatus.
- Full-project uploads krijgen vlak vóór commit nogmaals een revisioncontrole zodat een oude client nieuwere serverwijzigingen niet kan overschrijven.

Zie `CHANGELOG_1.5.34.md` voor de volledige technische wijzigingen.


## 1.5.33 – veilige multi-client saves + server media roots

- Server Client kan nieuwere web/serverwijzigingen niet meer met een oud snapshot overschrijven.
- Afsluiten zonder lokale wijzigingen schrijft het centrale `.vmp` niet meer terug.
- `AllowedAudioRoots` wordt nu actief gebruikt voor relatief pad-, suffix- en extensieherstel.
- Native Playout API kan audio live laten resolven via `/api/v1/media/resolve`.

## 1.5.32 – Playout hour ownership + TPI resilience
- De API geeft `SourceHourStartUtc` door, zodat Playout One het originele logische Rotation One-uur behoudt, ook wanneer de berekende starttijd over het hele uur heen loopt.
- TPI-import blijft doorgaan als één server-audiofile tijdelijk niet bereikbaar is; het originele pad blijft bewaard en de duur krijgt tijdelijk de veilige 30-secondenfallback.
- Gebruik samen met Playout One 0.11.10 voor de volledige live-logfix.

Belangrijkste toevoegingen:
- centraal multi-station Control Center;
- DJ-dropdown en nieuwste opname uit de eigen DJ-map;
- nieuws/opgenomen-show/planning/exportbewaking;
- REST API + SignalR voor Playout One;
- `/api/v1/stations` als live bron voor de Playout One New Station-wizard;
- `/api/v1/stations/{stationId}/playout-config` voor veilige validatie van de koppeling;
- één centrale Rotation One API voor alle zenders;
- TPI/MMD blijft beschikbaar als fallback.

Start met `CONTROLEER_BUILD_EERST.cmd` en daarna `MAAK_ALLE_EXE.cmd`.

Zie `CHANGELOG_1.5.22.md` en `PLAYOUT-ONE-INTEGRATION-1.5.22.md`.

### 1.5.47 planner-performance
Bij server-side MultiStation/weekplanning kunnen verschillende zenders in geïsoleerde workers parallel lopen. Uren binnen één zender blijven chronologisch. Coming Up-/hookaudio gebruikt bovendien een gedeelde, atomische cross-process cache: als twee zenders dezelfde hook nodig hebben, rendert slechts één worker de MP3 en hergebruikt de andere het resultaat. Bestaande serverconfiguratie blijft behouden bij gebruik van de UPDATE-package; ontbrekende `ParallelPlanningStations` gebruikt automatisch de veilige standaardwaarde 2.

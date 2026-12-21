# 1.5.47
- Snellere server-side weekplanning: meerdere stations parallel in geïsoleerde planner-workers; uren binnen één station blijven strikt chronologisch.
- CPU-budget en memory guard voorkomen oversubscription; standaard 2 station-workers, configureerbaar 1-4.
- Turbo multi-variant planning rendert Coming Up-hooks pas voor de gekozen BEST-variant.
- Cross-process shared hookcache + exclusieve file-lock voorkomt dubbele hookrenders tussen stations.
- Verschillende hooklengtes van dezelfde song krijgen aparte bestanden; 10 s behoudt de historische naam.
- Uurcheckpoints, rolling history, dynamic external cues en alle 1.5.46-functionaliteit blijven behouden.

# 1.5.44
- Actueel versienummer centraal uit assembly/project; UI, Server/API/web, MMD, issue reports, buildhelpers en installer lopen niet meer ongemerkt uiteen.
- Releasebuilder weigert een versie die afwijkt van `RotationOne.csproj`; project-/protocolmarkers zoals SaveFormatVersion 1.5.29 blijven bewust apart.
- VoiceTrack Studio volledig ingebouwd in PLAYLISTS en DJ STUDIO met vorige/outro, volgende/intro, overgangstest, remote upload en directe Mix Editor-workflow.
- Mix Editor ondersteunt nu ook directe playlistaudio zonder SongId, inclusief remote SERVER:-audio, waveform en multitrack-preview.

# 1.5.43
- Eén of meerdere database-songs exporteren naar een lokale map op elk Rotation One-toestel.
- Remote clients downloaden audio rechtstreeks en geauthenticeerd via Rotation One Server; geen SMB/netwerkschijf nodig.
- Hoofddatabase en losse mapvensters ondersteunen multi-select export; bestaande bestanden worden niet overschreven.

# 1.5.42
- Uurcheckpointplanner voor Range/Day/Period/MultiStation; retries hervatten geldige uren bij dezelfde snapshotrevision.
- Rolling history bewaart alle cross-hour/cross-day regels, inclusief SameHourOfDayProtection en anti-klokcyclus.
- Publish/finalize leest BEST-uurfragmenten en vermijdt een tweede volledig plannerproject in RAM; extra OOM/guard-page recovery.
- Planningqueue toont checkpoint- en resume-status.

# Rotation One 1.5.41 — Planning Priority / Auto Retry

Datum: 2026-09-01

## Waarom deze release

Bij serverplanning kon een dagjob rond 97% mislukken terwijl meerdere Playout One engines tegelijk zware 7-daagse `/schedule` requests uitvoerden. In de productielog liepen zulke requests tientallen seconden, kwamen HTTP 499 annuleringen voor en meldde Kestrel thread-pool starvation. Daarnaast werd op Windows een `A new guard page for the stack cannot be created` systeemfout gezien in Playout One.

## Planning krijgt nu voorrang

- Rotation One houdt tijdens `Queued`/`Running` planning de gedeelde `%TEMP%\RotationOne-Planning-Priority.lock` lease actueel.
- `/schedule/revision` blijft licht en beschikbaar.
- Dezelfde revision-response bevat nu `planningPriority`, `planningJobId`, `planningQueued` en `planningRetryWait`; dit werkt ook als Playout One op een andere pc of onder een ander Windows-account draait.
- Zware `/schedule` calls krijgen tijdens planning HTTP 503 + `Retry-After: 10` in plaats van de planner te belasten.
- Zware schedule-renders worden buiten planning async geserialiseerd zodat wachtende requests geen Kestrel worker threads/stacks vasthouden.
- Control Center en coverage schakelen tijdens planning over naar een lichte statusweergave en bouwen niet opnieuw de volledige planning.

## Automatische planning-retry

- Resource-/host-/I/O-/timeout-/stack-/memoryfouten worden automatisch opnieuw geprobeerd.
- Back-off standaard: 30s → 60s → 120s → 240s → maximaal 300s.
- `PlanningMaxAutomaticRetries = 0` betekent onbeperkt voor retrybare fouten; duidelijke permanente configuratiefouten falen direct.
- Een retry staat als `RetryWait` in de planningqueue en kan gewoon geannuleerd worden.
- De exacte fout, fase, poging, retrytelling en volgende retrytijd blijven zichtbaar in de webqueue.

## Extra bescherming van de laatste 3%

Wanneer de planner de berekening klaar heeft en de job op 97% staat, probeert Rotation One publish/finalize eerst lokaal opnieuw (0/2/5/10 seconden) op dezelfde voltooide jobsnapshot. Een tijdelijke file-lock hoeft daardoor niet opnieuw een hele dag/week te berekenen.

## Veiliger performanceprofiel

De planner gebruikt `AboveNormal` in plaats van `High` process priority. De ThreadPool-minima zijn begrensd (workers max 64, I/O max 32) zodat planning voorrang krijgt zonder honderden thread-stacks te reserveren of web/OS threads uit te hongeren.

## Logging

Nieuwe dagelijkse plannerlog: `ServerData\Logs\planner-YYYYMMDD.log` met ENQUEUE, START, RETRY_WAIT, FAILED en COMPLETED.

## Nieuwe/uitgebreide API

- `GET /api/v1/planning/priority`
- `GET /api/v1/stations/{station}/schedule/revision` bevat planning-priority metadata.
- `/api/v1/integration/capabilities` meldt planning-priority en auto-retry ondersteuning.

## Compatibiliteit

Ontworpen voor Playout One 0.11.21. Playout One 0.11.20 blijft dezelfde lokale lock herkennen; 0.11.21 gebruikt daarnaast het remote `planningPriority` veld uit `/schedule/revision`.

---

# Rotation One 1.5.40

## 1.5.40 – VLACORA / RadioHub Integration API

- echte muziekfolders en songs via `/api/v1/stations/{stationId}/music/...`;
- echte Rotation One-hitlijsten/edities via `/api/v1/stations/{stationId}/charts/...`;
- veilige chart write-back met backup, atomische save, conflictoptie en auditlog;
- gecombineerd revision-endpoint om VLACORA zuinig te laten synchroniseren;
- nieuwe API-keyrechten voor Muziek, Hitlijsten en Hitlijst write;
- capabilities uitgebreid met alle nieuwe endpoints.

Zie `CHANGELOG_1.5.40.md`.

---

# Rotation One 1.5.39

## 1.5.39 – Installatiemappen + veilige oude-settingsimport

- Installatiemap altijd zichtbaar in FULL Setup.
- Client/Server updater laten de bestaande doelmap kiezen en valideren die vóór update.
- Optionele veilige import van serverconfig, ServerData en project-/datamappen.
- Bestaande doelbestanden blijven behouden; bronmap is read-only.
- Releasebuilder valideert installerhulpmiddelen vóór Inno Setup.

Zie `CHANGELOG_1.5.39.md`.

---

# Rotation One 1.5.38

## 1.5.38 – Ingebouwde Voice Track Recorder

- Voice tracks rechtstreeks opnemen in de bestaande Rotation One Client.
- Geen nieuw projectformaat en geen wijziging aan planner-/Mix Editor-logica.
- Bestaande NAudio en server-upload worden hergebruikt.
- Een opname wordt pas na expliciet opslaan als playlistitem toegevoegd.

Zie `CHANGELOG_1.5.38.md`.

---

# Rotation One 1.5.36

## 1.5.36 – Centrale Setup, updater en clientmeldingen

- Professionele FULL/Client Update/Server Update EXE-build met Inno Setup.
- Centrale update authority op Rotation One Server met SHA256 en release policy.
- Realtime `UpdateAvailable` naar alle geopende clients via SignalR + HTTP fallback.
- Client heartbeat/versie-overzicht in Web > Updates.
- Optionele/verplichte updates en echte compatibiliteitsgrens.
- Verplichte update vóór edit-lock; niet te omzeilen via het sluitkruis.
- Componentgerichte backup/rollback en behoud van project/config/database/muziek/licenties.
- Eenmalige bootstrap via FULL Setup; daarna centrale updates vanaf 1.5.38.

Zie `CHANGELOG_1.5.36.md`.

---

# Rotation One 1.5.35


## 1.5.35 – Online TPI, playlistversies & Web Mix Editor

- TPI-reclame kan online per station/periode server-side in bestaande playlists worden ververst.
- TPI-bron = `TrafficRoot\Advert\<station>`; audio wordt alleen via server mappings/AllowedAudioRoots opgelost.
- Playlistmuziek blijft staan bij TPI-refresh; alleen reclameblokken worden vervangen.
- Online planningjobs ondersteunen 1–50 playlistversies, ook voor Hour/Range.
- Web Mix Editor herbouwd op de Playout One-browseraanpak met IndexedDB, WebAudio, waveforms, PFL, playhead, zoom, sleepbare B/Start Next en sweepers.

Zie `CHANGELOG_1.5.35.md`.

---

## 1.5.34 – Snapshot Planning & Concurrent Editing

- Iedere serverplanning legt bij start één volledige actuele `.vmp`-snapshot vast.
- De warme plannerhost herlaadt voor elke job alle projectdata uit die snapshot.
- Andere gebruikers mogen tijdens de job blijven werken; de planning wordt niet automatisch herstart.
- De worker schrijft nooit meer zijn volledige jobsnapshot terug als centraal project.
- Alleen de gevraagde playlisturen worden na afloop in het actuele project gemerged.
- Templates, regels, muziekblokken, toewijzingsroosters en andere wijzigingen die tijdens de job gemaakt zijn blijven behouden.
- Exact dezelfde playlisturen worden revision-safe beschermd en bij gelijktijdige edit als conflict overgeslagen.
- Raw/gzip full-project uploads controleren de base revision opnieuw op het echte commitmoment.
- Web en Server Client tonen snapshotrevision, actuele projectrevision, actieve gebruikers en conflictstatus.

Zie `CHANGELOG_1.5.34.md`.

---

# Rotation One 1.5.33

## 1.5.33

- stale Server Client overwrite geblokkeerd;
- geen blind full-project autosave meer bij Server Client afsluiten;
- AllowedAudioRoots actief als centrale serverzoekroots;
- live media-resolve endpoint + mediarevision voor Playout One.


- Native Playout API preserves the original/logical VMP audio path from 1.5.31.
- New `SourceHourStartUtc` keeps each API item attached to its logical Rotation One hour even when calculated airtime crosses into the next clock hour.
- Schedule hashing includes logical source-hour ownership so hour-placement changes propagate correctly.
- TPI/advertising import no longer aborts an entire period when one remote/server audio duration probe fails; the canonical TPI path is retained, a warning is logged and the existing 30-second duration fallback is used for that item.
- All 1.5.30/1.5.31 API performance, source-path, export verification and WPF shutdown fixes remain intact.

Recommended pair: Playout One 0.11.10.

---

# Rotation One 1.5.29 – Remote Fast Sync + Playout API refresh

Deze release bouwt verder op de stabiele 1.5.28-projectloader. De projectstructuur en Playout-contracten worden niet vervangen.

## Remote Fast Sync
- Remote saves blokkeren niet langer op de internetupload. Eerst wordt de lokale cache veilig opgeslagen; daarna loopt de server-sync in een background worker.
- Snel opeenvolgende saves worden samengevoegd: alleen de nieuwste wachtende snapshot wordt verzonden.
- De .vmp blijft hetzelfde JSON-projectformaat. Voor transport wordt de snapshot met snelle gzip gecomprimeerd.
- Bij tijdelijke netwerk- of planningsdruk blijven wijzigingen lokaal veilig staan en worden ze automatisch opnieuw geprobeerd.
- De client toont Gesynchroniseerd / wachtend / upload / conflict in de statusbalk.
- Bij afsluiten wordt een openstaande sync gecontroleerd zodat wijzigingen niet stilletjes verloren gaan.

## Rotation One -> Playout One API
- Projectcache wordt na iedere succesvolle centrale save expliciet ongeldig gemaakt.
- Schedule generation en project revision zijn toegevoegd aan schedule/revision responses.
- Nieuwe centrale playlists triggeren zowel `SchedulePublished` als `ForceFullSync`.
- De projectwatcher gebruikt naast lengte/timestamp ook een signature van de projectheader, zodat een atomische snelle save niet als 'ongewijzigd' kan worden gezien.
- Nieuw diagnose-endpoint: `/api/v1/stations/{stationId}/schedule/diagnostics`.
- Een remote raw of gzip-projectsave meldt Playout direct na de atomische replace; er hoeft niet op een toevallige watcher-poll gewacht te worden.

## Veiligheid
- Een bestaand gevuld project wordt niet automatisch vervangen door een verdachte 0-song/0-station snapshot.
- Bestaande serverbackups, temp-save en atomische replace blijven behouden.
- Projectloader/web/planner-datamodel blijven op de stabiele 1.5.28-basis.

## Aanbevolen Playout One
Gebruik Playout One 0.11.4 voor de robuuste refresh-kant: SchedulePublished forceert daar een echte cache refresh, de stationmapping wordt gecontroleerd en de Rotation API blijft de primaire bron als die is ingeschakeld.

# Rotation One 1.5.28

Safe Restore release, opnieuw opgebouwd vanaf de aangeleverde werkende 1.5.23-bron.
Zie `CHANGELOG_1.5.28.md`.

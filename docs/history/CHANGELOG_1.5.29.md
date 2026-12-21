# Rotation One 1.5.29 – Remote Fast Sync + Playout API refresh

Deze release bouwt verder op de stabiele 1.5.28-projectloader. De projectstructuur en Playout-contracten worden niet vervangen.

## Remote Fast Sync
- Remote saves blokkeren niet langer op de internetupload. Eerst wordt de lokale cache veilig opgeslagen; daarna loopt de server-sync in een background worker.
- Snel opeenvolgende saves worden samengevoegd: alleen de nieuwste wachtende snapshot wordt verzonden.
- Ook wijzigingen die alleen de globale project-dirty vlag zetten (o.a. drag/drop, mixpunt- en veldwijzigingen) starten nu automatisch de debounced background-sync; een aparte Opslaan-klik is niet nodig.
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

## Fast Playlist Lane (definitieve 1.5.29 build)
- `PlannedPlaylists` worden als apart gzip-pakket naar `/api/project/playlists-fast-sync` gestuurd vóór de zware volledige projectsave klaar is.
- De server houdt deze complete planning tijdelijk als autoritatieve overlay voor `/api/v1/.../schedule`; ontbrekende uren vallen niet terug op een oudere centrale playlist.
- Elke fast-playlist apply verhoogt de schedule-generation en broadcast `PlaylistFastSyncApplied`, `ScheduleRevisionChanged` en `SchedulePublished`.
- Zodra de volledige `.vmp` atomisch is gecommit, wordt de overlay gewist en volgt opnieuw een `SchedulePublished` + `ForceFullSync`.
- Ook een planningjob die rechtstreeks op de Rotation One Server klaar is, triggert nu onmiddellijk `ScheduleRevisionChanged` en `SchedulePublished`.
- Het lichte `/schedule/revision` endpoint kan daardoor frequent gepolld worden zonder telkens de volledige 7-daagse planning te bouwen.

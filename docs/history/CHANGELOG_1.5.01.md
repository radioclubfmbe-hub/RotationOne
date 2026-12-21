# Rotation One 1.5.01 — Hook Stability & Resume

Deze versie richt zich op langdurige Auto Hook- en hook-MP3-jobs die Rotation One urenlang kunnen belasten.

## Stabiliteit
- De globale GC-modus is teruggezet van `SustainedLowLatency` naar `Interactive`, geschikter voor een lang draaiende desktopapp.
- Alleen tijdens zware hookbatches schakelt Rotation One tijdelijk naar `Batch` en daarna automatisch terug.
- Hookanalyse, hookrendering en planner-hookcache worden via één exclusieve jobpoort uitgevoerd zodat twee zware hookjobs niet tegelijk dezelfde native/audio-resources belasten.
- De automatische projectbackup van 10 minuten wordt tijdens actieve hookanalyse/rendering overgeslagen. De normale backup hervat vanzelf zodra de hookjob klaar is.
- Geheugengebruik wordt tijdens de job gevolgd. Rotation One toont working-set en managed memory en voert alleen bij echte geheugendruk een zwaardere cleanup uit.

## Herstel na crash / onverwacht afsluiten
- Na elk afgewerkt hookitem wordt atomair een klein checkpoint opgeslagen in `%LOCALAPPDATA%\VersuzMusicPlanner\HookJobs`.
- Het checkpoint bewaart de positie in de job én de relevante Hook In/Out/Fade-markers en hookcachegegevens van reeds afgewerkte songs.
- Bij een crash wordt hoogstens het item dat op dat moment bezig was opnieuw uitgevoerd.
- Wanneer hetzelfde project opnieuw wordt geopend, biedt Rotation One automatisch aan de onderbroken hookjob te hervatten vanaf het volgende item.
- Kies je bij die melding `Nee`, dan wordt de oude herstelstatus verwijderd.

## Diagnostiek
- De hookstatus vermeldt tijdens grote jobs voortgang, RAM en managed memory.
- `rotationone-errors.log` bevat voortaan ook de actieve hookjob, voortgang en process-memory op het moment van een opgevangen crash.

De snelle BASS-audition en Stable Fast Audio-instellingen van 1.5.00 blijven behouden.

## Build hotfix
- `Song.Id` is in Rotation One a `long`; de hook-resume checkpointstructuur gebruikte per ongeluk `int`.
- `SongIds` en `HookSongSnapshot1501.SongId` gebruiken nu `long`, waardoor CS1929, CS0029 en CS0266 verdwijnen.

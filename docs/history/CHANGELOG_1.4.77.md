# Rotation One 1.4.77 – Official mAirList TPI Hook Import Fix

## Waarom deze versie
Versie 1.4.76 gebruikte bij hook-F-regels een niet-officiële combinatie van TPI ImportTasks (`MMD,...,Loudness,...`). De officiële mAirList TPI-specificatie noemt de companion-metadata importtaak **`MDD`** en kent geen `Loudness`-taak.

## Wijzigingen
- Hook-F-regels gebruiken voortaan exact: `ImportTasks = MDD,Duration`.
- `AutoCue` staat voor hooks bewust uit, zodat mAirList de door Rotation One geschreven Cue In/Cue Out/Start Next niet opnieuw berekent.
- `Normalize` staat voor hooks bewust uit. Rotation One schrijft de gemeten hook-loudness en berekende `Amplification` al in de companion MMD; mAirList hoeft die niet opnieuw te vervangen.
- `DatabaseLookup` staat voor hooks bewust uit, zodat een toevallig bestaand mAirListDB-record voor hetzelfde bestand de companion MMD niet kan overrulen.
- Na iedere hook-F-regel wordt `ImportTasks = *` hersteld voor normale songs.
- De TPI bevat nu twee `R`-debugregels vóór iedere hook: de actieve ImportTasks en of `<hook>.mp3.mmd` op exportmoment werkelijk bestaat. `R`-regels worden door mAirList genegeerd en zijn alleen voor diagnose.

## Waarom lokale Rotation One-songs wél nieuwe cuepoints krijgen
Rotation One-songs hebben een negatieve lokale ID en worden als **F (File)** naar TPI geëxporteerd. mAirList moet die file dus als bestand importeren en kan de companion MMD direct lezen. Songs die al in mAirListDB bestaan hebben een positieve ID en worden als **I (database ID)** geëxporteerd; dan gebruikt mAirList de metadata/cuepoints uit zijn database-record. Een gewijzigde sidecar MMD van zo'n bestaande databasesong wordt daarom niet automatisch de bron voor die I-regel totdat mAirListDB die metadata opnieuw inleest/synchroniseert.

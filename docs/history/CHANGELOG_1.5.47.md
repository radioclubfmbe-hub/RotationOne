# Rotation One 1.5.47 — Fast Week Planning

Datum: 2026-09-11

## Doel
Week- en multi-stationplanning versnellen zonder artiest-, titel-, categorie-, hit-, taal-, itemplanning- of andere cross-hour/cross-day regels te doorbreken. Binnen één station blijven uren daarom strikt chronologisch; parallelisme gebeurt alleen waar de state veilig gescheiden is.

## Parallelle stations op RotationOne.Server
- `MultiStation` jobs kunnen vanaf nu over meerdere geïsoleerde `RotationOne.ServerClient` planner-workers tegelijk lopen.
- Veilige standaard: **2 parallelle stations** (`ParallelPlanningStations` in `serverconfig.json`, bereik 1–4).
- Iedere worker krijgt een eigen CPU-budget zodat twee planners niet elk opnieuw alle CPU-kernen claimen.
- Een conservatieve memory guard verlaagt automatisch naar minder workers wanneer de projectsnapshot groot is.
- Iedere station-worker gebruikt dezelfde immutable projectsnapshot maar zijn eigen planningstate, historycache en checkpointmap. Daardoor kan stationdata nooit tussen parallelle workers lekken.
- Na afloop worden alleen de `BEST`-uurcheckpoints van de station-workers samengevoegd en daarna in één veilige publish naar het actuele project gemerged.

## Regels blijven chronologisch correct
Binnen ieder station blijft de volgorde:

`ma 00 → ma 01 → ... → zo 23`

De rolling planning history blijft dus actief voor o.a. song-/artiestafstand, SameHourOfDayProtection, SlidingDayOffsetWindow, exposure, itemplanning, taal/genre/energie en category turnover. Er worden geen uren van hetzelfde station parallel gekozen.

## Minder werk per variant
Bij Turbo-planning met meerdere playlistvarianten wordt Coming Up-hookaudio niet meer voor elk uur van elke niet-winnende variant opnieuw gerenderd. De placeholder reserveert de timing al; de hook wordt één keer gerenderd nadat de beste variant gekozen is. De uiteindelijke `BEST`-checkpoints blijven volledig en publiceerbaar.


## Shared hookcache tussen station-workers
- Parallelle stationworkers gebruiken nu een procesoverschrijdende hook-lock (`FileShare.None`) per song/audio/maxduur. Daardoor kunnen twee zenders nooit tegelijk dezelfde Coming Up-/hook-MP3 analyseren of renderen.
- Naast een gerenderde hook wordt atomisch een kleine `.hookcache.json` sidecar opgeslagen met audio-payloadidentiteit, Hook In/Out/Fade, cachekey en bestandslengte/timestamp.
- Een tweede worker controleert de shared cache opnieuw nadat hij de lock krijgt. Als worker A de hook al maakte, neemt worker B de exacte markers/cachekey over en slaat de volledige BASS/Media Foundation-render over.
- De bestaande `HookCacheKey` in het Song-model blijft backwards-compatible; oude projecten en bestaande hook-MP3's blijven bruikbaar.
- Handmatige hookwijzigingen verwijderen alle duurvarianten + shared sidecars van die song, zodat verouderde audio nooit onterecht wordt hergebruikt.
- Hooks met verschillende maximumduur krijgen vanaf 1.5.47 een eigen bestandspad (10 s behoudt de historische naam). Daardoor kunnen bijvoorbeeld een 6 s- en 10 s-hook van dezelfde song elkaar bij parallelle zenders niet overschrijven.
- Shared cache-hits bewaren bestaande projectmarkers; een kortere render mag de originele Hook Out/Fade van de song niet afknippen.

## Minder kleine disk-I/O
- Uurcheckpoints blijven **ieder uur atomisch** opgeslagen voor crash/retry-veiligheid.
- Alleen `progress.json` wordt tijdens een variant minder vaak herschreven (ongeveer per 4 uren + einde).
- Candidate/rule/source caches blijven over de volledige performance-session hergebruikt.

## CPU-begrenzing
`MaxCpuCores` wordt nu ook tijdens periode-/weekplanning gerespecteerd. Dit is nodig voor de parallelle station-workers en voorkomt CPU-oversubscription.

## Behouden uit 1.5.46
- Dynamic External Cue Metadata;
- late-binding externe audio;
- immutable AssetId;
- uurcheckpoints + rolling planning history;
- server retry/publish protections;
- VoiceTrack Studio en bestaande plannerregels.

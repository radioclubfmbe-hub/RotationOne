# Rotation One 1.5.42 — Hourly Checkpoint Planner / OOM Recovery

## Waarom deze release
Bij grote serverplanningen kon de job rond 97% eindigen met `System.OutOfMemoryException`. De oude flow hield tijdens publish/finalize tegelijk een volledige berekende projectsnapshot en het actuele centrale project als grote JSON-objecten in geheugen. Daarnaast moest een mislukte job vaak een volledige dag/periode opnieuw berekenen.

## Nieuwe checkpointplanner
- Range-, dag-, periode- en multistationplanning schrijft ieder afgewerkt uur onmiddellijk als klein checkpointfragment naar `DataFolder\PlanningJobs\<job>.job.json.checkpoints`.
- Per playlistvariant worden de uren afzonderlijk bewaard; de beste variant wordt daarna als `BEST`-uurset gemarkeerd.
- Een retry met exact dezelfde projectsnapshot hergebruikt reeds geldige uurcheckpoints en hervat in plaats van blind opnieuw vanaf 00:00 te beginnen.
- Als de projectsnapshot intussen wijzigde, worden oude checkpoints niet hergebruikt. Zo kunnen oude regel-/templatebeslissingen nooit in een nieuwe revision lekken.
- De planningqueue toont checkpointvoortgang, hervatte uren en het laatste veilige checkpoint.

## Planningregels blijven doorlopen
Checkpointing reset de planner NIET per uur. Voor iedere variant wordt een rolling planning history opgebouwd uit:
1. bestaande planning/historie van eerdere kalenderdagen;
2. reeds gekozen BEST-dagen uit dezelfde periodejob;
3. reeds gecheckpointte eerdere uren van de actuele variant.

Daardoor blijven onder meer behouden:
- minimum song-/track-/titelafstand;
- artiestseparatie en collab-separatie;
- maximum plays per uur/dag;
- category/folder/metadataregels;
- exposure/turnover;
- `SameHourOfDayProtection`;
- `SlidingDayOffsetWindow`;
- stationbrede same-hour balans (standaard 7 dagen / ±45 min bij Balanced Rotation);
- templatepositie-/contextbalans;
- anti-klokcyclus en score-/optimumregels.

Dus: per uur veilig opslaan betekent nadrukkelijk NIET dat ieder uur met een leeg regelgeheugen begint.

## 97%-OutOfMemory fix
- De worker serialiseert op 95–97% niet langer het volledige snapshotproject opnieuw.
- RotationOne.Server publiceert de kleine `BEST`-uurfragmenten rechtstreeks in het actuele project.
- Bij snapshotconflictcontrole wordt alleen `PlannedPlaylists` gematerialiseerd; de enorme Songs/template-secties worden door System.Text.Json overgeslagen.
- Vóór planning/publish wordt een eventuele zware webprojectcache losgelaten.
- Na planningpublish wordt de full-project cache opnieuw vrijgegeven zodat het geheugen kan terugvallen.
- Bij `OutOfMemoryException`, guard-page/stack- of vergelijkbare memory-pressure fouten wordt de plannerhost volledig vernieuwd en wordt vóór retry extra geheugen vrijgemaakt.

## Retry / prioriteit
De 1.5.41 producer-first bescherming blijft behouden:
- planning heeft voorrang boven zware Playout One schedule reads;
- lichte revision/heartbeat calls blijven werken;
- retrybare fouten gebruiken backoff;
- publish/finalize probeert eerst dezelfde reeds berekende checkpoints opnieuw te publiceren;
- geen Windows HIGH-priority; plannerhost blijft veilig `AboveNormal`.

## Diagnostiek
Naast `DataFolder\Logs\planner-YYYYMMDD.log` schrijft de worker per job een kleine `*.checkpoint.log` met uur/variant, save/resume en managed/private/working-set geheugenwaarden.

## Compatibiliteit
- Projectformaat blijft compatibel met 1.5.40/1.5.41.
- Bestaande `.vmp`, muziek, databases, stations, regels, templates, presets, gebruikers, API-keys en serverconfig blijven behouden.
- Playout One 0.11.21 blijft de aanbevolen companion en hoeft voor deze plannerwijziging niet opnieuw aangepast te worden.

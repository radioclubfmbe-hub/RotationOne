# Rotation One 1.4.93 – Turbo Week Planning

## Doel
Versnelt dag-, week-/periode- en gedeeltelijke herplanning zonder de radio-regels uit te schakelen. Uren blijven chronologisch gepland omdat artiest-/song-/categorie-afstanden afhankelijk zijn van eerder geplande muziek, maar het zware kandidaatwerk gebruikt de beschikbare CPU veel efficiënter.

## Nieuw
- **Turbo bulkplanning** in Settings > Performance-engine (standaard aan in Maximum/Professioneel).
- Tijdens bulkplanning tijdelijk **High process priority** (nooit Realtime) en throughput-gerichte GC-instelling.
- ThreadPool wordt voor de planningsrun agressiever voorbereid op het ingestelde aantal CPU-kernen.
- **Rule cache over varianten heen**: de toepasselijke regelset voor dezelfde song/station/uur/template wordt niet telkens opnieuw uit de volledige rule tree opgebouwd.
- **Kandidaatbron-cache**: dezelfde muziekmap + energie/duurfilters worden gedurende een planningsrun maar één keer opgebouwd.
- **Random-folder cache** voor vaste mapbronnen.
- Rule tree wordt één keer afgevlakt per bulkplanningsrun in plaats van per playlistpositie.
- **Slimme parallelisatiedrempel**: kleine pools (bv. 40–50 songs) worden niet meer met dure PLINQ-overhead opgestart; grotere pools gebruiken wel alle ingestelde CPU-kernen.
- **Coming Up-hooks worden in Turbo pas na keuze van de beste dagvariant één keer gerenderd/gefinaliseerd.** De placeholder reserveert tijdens de variantplanning al tijd, zodat muziekselectie en harde regels intact blijven.
- Minder WPF Dispatcher-switches tijdens Turbo, maar annuleren blijft per uur gecontroleerd.
- Periodeplanning toont na afloop de echte rekentijd en schrijft Turbo/cache-statistieken in het plannerlog.

## Behouden
- PlanningVariants blijft ongewijzigd: Maximum blijft standaard 15 volledige varianten vergelijken.
- Alle harde regels, score-/optimumregels, fallback/rescue-selectie en automatische FOUT-reparatie blijven actief.
- Protected Tune of the Week blijft actief: TOTW-jingle direct vóór de echte TOTW-song, zonder advertising/jingle/TOTH ertussen.
- Gedeeltelijke dagherplanning uit 1.4.92 blijft aanwezig.

## Belangrijk
16 minuten voor een week werd vooral veroorzaakt doordat 15 varianten × 24 uur × alle dagen telkens dezelfde statische bron- en rule-selecties opnieuw opbouwden en Coming Up-hookwerk per variant/uur uitvoerden. 1.4.93 verwijdert die dubbele werkzaamheden. De werkelijke winst hangt af van databasegrootte, aantal regels, aantal varianten, hooks en CPU; er wordt daarom geen vaste snelheidsfactor beloofd.

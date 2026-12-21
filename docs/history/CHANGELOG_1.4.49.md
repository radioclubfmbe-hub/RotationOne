# Rotation One 1.4.49 – Maximum Period Planning

## Waarom
Bij periodeplanning kon dag 1 nog snel zijn en dag 2 plots 60–75 seconden per uur kosten. De oorzaak was geen extra regel, maar herhaald werk dat meegroeide met alle reeds geplande uren. Vooral universele artiest-samenwerkingen uit 1.4.47, metadata-separation en scans van vorige dagen werden voor duizenden kandidaten opnieuw berekend.

## Wijzigingen
- Per playlistpositie wordt één `PlanningFastSnapshot` gemaakt met indexen per song, artiestdeelnemer, artiestgroep, titelgroep en huidige uur-exposure.
- Samenwerkingsartiesten (`feat.`, `&`, `x`, enz.) worden procesbreed gecachet; regex-parsing gebeurt niet meer miljoenen keren.
- Metadata-tokenisatie (taal, genre, mood, tags, Discogs, enz.) wordt gecachet en gebruikt geen nieuwe HashSets per vergelijking.
- Metadata-regels gebruiken de reeds voorbereide current-hour/previous-music snapshot en scannen alleen zover terug als de separation werkelijk vereist.
- De volledige rule tree wordt één keer per playlistpositie afgevlakt; per kandidaat wordt de actieve rule-set één keer bepaald en gedeeld tussen hard-rule controle en scoring.
- Vorige volledige dagen worden tijdens periodeplanning één keer per dag geïndexeerd in plaats van bij iedere kandidaatpositie opnieuw uit `_periodPlans` te worden opgebouwd.
- `Plan periode` forceert parallelle kandidaatberekening op alle logische CPU-kernen, ook wanneer de gewone UI-instelling `Parallel plannen` per ongeluk uit stond.
- Tijdens periodeplanning gebruikt Rotation One tijdelijk procesprioriteit `High` en verhoogt het ThreadPool-minimum zodat alle CPU-kernen onmiddellijk werk krijgen. Na de planning wordt de oorspronkelijke procesprioriteit hersteld.
- Er is geen enkele planningsregel, separation, rotatie-, metadata-, same-hour-, artiest- of titelcontrole uitgeschakeld.

## Verwacht resultaat
Dag 2 en volgende dagen mogen niet meer door de lengte van de reeds geplande periode explosief trager worden. De exacte tijd blijft afhankelijk van bibliotheekgrootte, aantal kandidaten, varianten en actieve regels, maar de 70+ seconden per uur die door herhaalde history scans ontstonden worden specifiek aangepakt.

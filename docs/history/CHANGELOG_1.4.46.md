# Rotation One 1.4.46 – Artist Participant Separation

Datum: 10 augustus 2026

## Opgelost
- Minimumafstand artiest vergelijkt niet langer alleen de volledige artiesttekst. Samenwerkingen worden opgesplitst in artiestdeelnemers. Daardoor wordt bijvoorbeeld `Purple Disco Machine & The Magician` correct gezien als dezelfde artiestfamilie als `Purple Disco Machine`.
- Dezelfde participant-herkenning geldt nu ook voor `Maximum plays artiest per uur` en voor zachte artiestregels in de kandidatenscore.
- Artiestscheiding kijkt behalve naar reeds geplande songs ook naar historische draaibeurten van andere songs met dezelfde artiest/deelnemer. Hiervoor wordt een snelle artiestindex opgebouwd; er wordt niet per kandidaat door de volledige database gescand.
- Jingles/sweepers/imaging tellen niet mee als voorafgaande muziek voor song-artiestseparation.
- De kandidaatanalyse gebruikt dezelfde logica, zodat een blokkering door een samenwerking zichtbaar en verklaarbaar is.

## Regressietest
1. Zorg dat `Minimumafstand artiest` voor Muziek actief en onbreekbaar is, bijvoorbeeld 120 minuten.
2. Plan `All My Life` van `Purple Disco Machine & The Magician`.
3. Probeer binnen 120 minuten `Dopamine` van `Purple Disco Machine` te plannen.
4. De tweede song moet worden afgewezen.
5. Plan daarna een jingle/sweeper met dezelfde station-artiestnaam; die mag de muziek-artiestregel niet beïnvloeden.

# Rotation One 1.4.24 – Station Traffic TPI & Exact Block Refresh

- Elke zender bewaart een eigen advertentie-TPI-map.
- Advertentie-TPI kan voor een volledige periode worden ingelezen.
- B-bloknummers worden strikt gekoppeld: B1 -> Advertising blok 1, B2 -> blok 2, B3 -> blok 3, enzovoort. Er is geen chronologische fallback meer.
- Bij opnieuw inlezen worden alleen de Advertising-items in bestaande playlists vervangen; muziek, jingles en handmatige volgorde worden niet opnieuw gepland.
- Als een B-nummer ontbreekt, blijft het bestaande/lege Advertising-blok staan en verschijnt een waarschuwing.
- De echte MP3/WAV-duur van iedere spot wordt via NAudio gelezen (met path mappings); latere playlistitems schuiven mee met het duurverschil.
- Gesynchroniseerde trafficdata én de ingevoegde advertenties worden in het .vmp-project opgeslagen en na herstart teruggeladen.
- Traffic-overzicht toont voortaan ook het TPI-bloknummer.
- mAirList-export gebruikt voor ingelezen advertising de echte spot-audio en echte duur; alleen een nog leeg placeholderblok gebruikt de fallback-placeholder.

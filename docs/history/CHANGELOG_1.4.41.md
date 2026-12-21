# Rotation One 1.4.41 – Live Template Save & Playlist Sync

## Uurtemplates betrouwbaarder opslaan
- Nieuwe knop **Uurtemplate opslaan** in `TEMPLATES > Uurtemplates`.
- Actieve DataGrid-cel/rij wordt vóór opslaan geforceerd gecommit.
- Naam, doellengte, vulopties, elementvolgorde, minuut, timing, lock, optioneel en elementreferenties worden uit de actuele editorstand bewaard.
- Ook de algemene paarse **Opslaan**-knop en autosave bij afsluiten committen nu uurtemplates en muziekblokken vóór het projectbestand wordt geschreven.

## Muziekblokken dezelfde save-beveiliging
- Nieuwe knop **Muziekblok opslaan**.
- Map, energie min/max, maximale duur, optioneel en notitie gebruiken directe TwoWay/PropertyChanged-updates plus een geforceerde commit bij save/planning.
- Test genereren leest eerst de laatst zichtbare celwaarde in.

## Meteen actief in PLAYLISTS
- `Plan uur`, `Plan dag`, `Bouw dag`, `Bouw periode`, `Plan periode` en `Genereer muziekblok` committen eerst alle template-editors.
- Een wijziging hoeft dus niet eerst naar schijf geschreven te zijn om door de eerstvolgende planning gebruikt te worden.
- Het toewijzingsrooster wordt vlak vóór de planning opnieuw op de zichtbare uurblokken toegepast.
- `Bouw dag` gebruikt altijd de actuele uur-/muziektemplatekoppeling uit het rooster, maar behoudt reeds geplande playlistitems totdat de gebruiker bewust opnieuw plant.

## Hernoemen zonder kapotte koppelingen
- Hernoemen van een uurtemplate werkt de toewijzingsroosters, actieve/cached uurblokken, TOTH-/jingle-programmareferenties en relevante regel-/songprogrammafilters mee bij.
- Hernoemen van een muziekblok werkt roosterreferenties, expliciete muziekblokreferenties in uurtemplates, actieve/cached uurblokken en relevante programma-/regelreferenties mee bij.

## Compatibiliteit
- Gebaseerd op 1.4.40; Fast Week Planning, itemtype-regelprofielen, Random uit map, automatische chart number jingles en alle bestaande planningsregels blijven behouden.

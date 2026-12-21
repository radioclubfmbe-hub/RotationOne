# Rotation One 1.4.37 – Automatic Chart Number Jingles

## Nummerjingles automatisch uit een bibliotheekmap
- Een lijst kan nu een vaste **nummerjingle-map** gebruiken voor alle manieren waarop die lijst wordt gepland.
- Voor positie `39` zoekt Rotation One in de gekozen map naar een item waarvan de **titel** exact overeenkomt met bijvoorbeeld `Nummer 39`.
- De **artiest wordt volledig genegeerd** bij deze match. Een item `TOPradio – Nummer 39` en `Versuz – Nummer 39` zijn dus allebei geldige titelmatches.
- Ondersteunde titelvormen zijn `Nummer 39`, `Number 39`, `Nr 39`, `Position 39`, `Positie 39` en als laatste fallback alleen `39`.
- De match is exact na normalisatie; `Nummer 39` matcht dus niet per ongeluk `Nummer 390`.
- Er wordt primair alleen in de werkelijk geselecteerde Rotation One/mAirList-map gezocht.

## Werkt in alle lijstworkflows
- **Wekelijkse hitlijst via uurtemplates:** een element `Lijstpositie #39` krijgt automatisch eerst de gevonden nummerjingle en daarna de song van positie 39.
- De weekeditie wordt nog steeds op ISO-week opgelost. De nummerjingle-map van die editie wordt automatisch gebruikt.
- **Geselecteerde hitlijst plannen:** de nummerjingle wordt automatisch voor elke geplande chart-song geplaatst.
- **Grote Excel-lijst over een periode plannen:** nummerjingles worden nu ook toegevoegd wanneer de lijst over meerdere uren/dagen wordt verdeeld.
- **Geselecteerde lijstregels → gekozen uur:** ook daar wordt de juiste nummerjingle eerst geplaatst.
- De nummerjingle-map wordt bij **Volgende week kopiëren** behouden.

## UI
- In `LIJSTEN > Wekelijkse hitlijst` staan bij **Map nummerjingles** nieuwe knoppen:
  - `Neem geselecteerde map`
  - `Opslaan voor lijst`
  - `Controleer`
- `Neem geselecteerde map` gebruikt rechtstreeks de map die in de bestaande Rotation One-bibliotheekbrowser is geselecteerd.
- `Controleer` laat zien hoeveel lijstposities een bijpassende titeljingle hebben en welke nummers ontbreken.
- Een nummerjingle-map kan ook voor een gewone geïmporteerde Excel-lijst worden opgeslagen; de lijst hoeft daarvoor niet eerst naar een weeklijst te worden omgezet.

## Technisch
- Nummerjingles krijgen bij planning ook het via Rotation One opgeloste audiopad mee.
- De bestaande mAirList-ID/Local-ID-logica wordt niet gebruikt om het nummer te herkennen; de chartpositie + titelmatch in de gekozen map bepaalt de jingle.
- Bestaande projecten blijven compatibel; er zijn geen nieuwe verplichte opslagvelden.

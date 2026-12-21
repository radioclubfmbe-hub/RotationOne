# Rotation One 1.4.35 – Random Folder Item

- Nieuwe knop **Random uit map** in **Templates > Uurtemplates**, direct naast *Specifiek item*.
- Een uurtemplate kan nu exact één song laten kiezen uit een geselecteerde Rotation One-/mAirList-bibliotheekmap.
- De planner gebruikt dezelfde kandidaat- en regelsengine als muziekblokken: universele itemplanning, stationsregels, separation, history, metadata, rotatie, flow en overige harde/zachte regels blijven actief.
- Harde regels worden nooit doorbroken. Binnen de geldige kandidaten gebeurt de keuze bewust willekeurig; de bestaande planner-score geeft beter scorende songs een grotere kans zonder de keuze deterministisch te maken.
- De gekozen map wordt als volledig bibliotheekpad opgeslagen, niet als vereiste mAirList-song-ID. Daardoor kunnen ook Rotation One-extra songs uit die map meedoen.
- De song moet vóór het volgende templateanker/boundary passen. Is geen geldige song beschikbaar, dan verschijnt een duidelijk plannerfout-item (tenzij de templatepositie *Optioneel* is).
- **Opnieuw plannen** ondersteunt ook foutposities van *Random uit map*.
- De elementeditor toont de bestaande bibliotheekmappen als keuzes en kan erop zoeken.

Bestaande 1.4.34-projecten blijven compatibel; er zijn geen verplichte nieuwe opslagvelden.


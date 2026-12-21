# Versuz Music Planner 0.6.23

- Herstelt de crash `Refresh is not allowed during an AddNew or EditItem transaction` bij het wijzigen van het type van een uurtemplate-element, waaronder Commando.
- De referentielijst wordt nu pas na de actieve DataGrid-edittransactie vernieuwd.
- Verwijdert de geforceerde `Items.Refresh()` tijdens celbewerking.
- Muziekplanning selecteert songs nu primair via het unieke mAirList map-ID (`FolderId`).
- Gelijknamige mappen worden daardoor niet door elkaar gehaald.
- Een positie met bijvoorbeeld map-ID 471 kan nu songs vinden via `Song.FolderIdsCsv`, ook wanneer het zichtbare volledige mappenpad ontbreekt.
- Songs met een ontbrekende of nulduur worden niet als kandidaat gepland.

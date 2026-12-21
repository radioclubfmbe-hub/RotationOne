# Rotation One 1.4.51 – Complete Project Save

Deze versie maakt de project-save centraal en volledig.

## Opgelost
- De paarse knop heet nu **Alles opslaan** en commit eerst alle open WPF-editors.
- Een reeds geopend `.vmp`-project wordt rechtstreeks bijgewerkt; Save As wordt alleen bij de eerste save gevraagd.
- Actieve DataGrid-cellen worden voor de save gecommit voor database, regels, paden, playlists, traffic, rankings, stationsprofielen, cue/mix en template-editors.
- Uurtemplates, muziekblokken en het volledige toewijzingsrooster worden altijd eerst naar hun modellen geschreven.
- Niet apart opgeslagen formulierwijzigingen van TOTH, Jingle Planning, Tune of the Week, actieve hitlijstinstellingen en geselecteerde stationsinstellingen worden door **Alles opslaan** meegenomen.
- DJ/presentator-draaiboektekst, intro, outro en DJ-notities worden meegenomen, ook wanneer `Tekst opslaan` nog niet apart werd aangeklikt.
- Geldige zichtbare item-planningregels van de geselecteerde databasesong worden meegenomen.
- `TemplateDefinition.ImportedPositions` en `ImportedItems` hebben nu setters zodat geïmporteerde mAirList-script/template-inhoud betrouwbaar terug uit JSON kan worden geladen.
- Voor iedere overschrijving wordt eerst een rolling backup van de vorige geldige `.vmp` gemaakt.
- De nieuwe `.vmp.tmp` wordt na schrijven opnieuw gedeserialiseerd en op aantallen gecontroleerd vóór hij het echte projectbestand vervangt.
- De statusregel toont na opslaan aantallen uurtemplates, muziekblokken, roosterregels, regelgroepen en lijsten.

## Niet gewijzigd
- Plannerregels en performance-optimalisaties uit 1.4.49/1.4.50 blijven actief.
- mAirList/MMD, cue editor, artiestcollaboraties en exportlogica zijn niet teruggedraaid.

# Rotation One 1.4.69 – Virtual Library + Chart Folders

## Virtuele databasefolders zoals mAirList Attributes

De linker databaseboom bevat nu naast de echte mAirList/Rotation One-mappen twee nieuwe dynamische hoofdmappen:

- **ATTRIBUTEN**
- **LIJSTEN**

De virtuele mappen kopiëren geen audio en wijzigen geen mAirList-mapkoppelingen. Eén song kan tegelijk in meerdere virtuele folders zichtbaar zijn.

### ATTRIBUTEN

Dynamische folders worden opgebouwd uit alle metadata die al in Rotation One aanwezig is:

- Genre
- Jaar
- Decennium / era
- Taal
- Energie
- BPM
- Key / Camelot
- Mood
- Stemtype
- Populariteit
- Itemtype
- Categorie
- Bron (mAirList / Rotation One lokaal)
- Actief / inactief
- Hookstatus
- Ontbrekende metadata
- Artiest
- Album
- Label
- Land
- Soundcode
- Last.fm-tags
- Discogs style

Grote groepen zoals Artiest en Album worden lazy opgebouwd wanneer je ze openklapt. Daardoor hoeft Rotation One niet bij iedere database-refresh duizenden TreeView-nodes te maken.

### LIJSTEN

Alle Ranking/Lijst-edities verschijnen automatisch als virtuele databasefolders.

Voor wekelijkse charts wordt eerst op lijstfamilie gegroepeerd en daarna per ISO-week, bijvoorbeeld:

- LIJSTEN
  - Top 50
    - week 33/2026
    - week 32/2026
  - Versuz 500
  - Andere lijsten

Een weekfolder toont alle gekoppelde songs in positievolgorde. In de databasegrid staat een nieuwe kolom **Lijst #**, zodat bij een geselecteerde lijstweek meteen #1, #2, #3 enzovoort zichtbaar is.

Nieuwe, gekloonde, geïmporteerde of verwijderde lijst-edities verversen de virtuele databaseboom meteen.

## Zoeken over metadata

De bestaande databasezoekbalk zoekt nu niet alleen in artiest/titel/map, maar ook in onder andere:

- genre;
- taal;
- mood;
- era;
- jaar;
- BPM;
- Camelot/musical key;
- album;
- label;
- land;
- Last.fm-tags;
- soundcode.

## Planner-integratie

Virtuele folders zijn geen alleen-lezen gimmick: ze kunnen ook als dynamische bron worden gekozen bij een uurtemplate-element **Random uit map**.

Voorbeelden:

- Virtueel • Genre = House
- Virtueel • Jaar = 2026
- Virtueel • Energie = 5 • Zeer hoog
- Virtueel • BPM = 125–129 BPM
- Virtueel • Taal = Engels
- Virtuele lijst • Top 50 week 33/2026

De planner resolveert de inhoud op het moment van plannen. Als metadata later wijzigt, verandert de inhoud van de virtuele bron automatisch zonder songs te kopiëren.

Alle normale Rotation One-regels, separation, itemtype-profielen, rotatie en duurcontrole blijven daarna op de kandidaten actief.

## Veiligheid

- Drag/drop van songs naar ATTRIBUTEN of LIJSTEN is geblokkeerd; alleen echte bibliotheekmappen accepteren drops.
- Virtuele folders veranderen geen `AllFolders`, `FolderIdsCsv` of mAirList-databasefolder.
- Chartfolders tonen alleen lijstregels die nog naar een echte Rotation One-song kunnen worden gekoppeld; de titel toont `gekoppeld/totaal`.
- Lokale songs en mAirList-songs doen allebei mee in virtuele folders.

## Technisch

- Nieuwe partial: `MainWindow.VirtualLibrary169.cs`.
- Applicatie-, file- en assemblyversion: **1.4.69**.
- Project-saveformat en exportmanifest: **1.4.69**.
- Alle fixes uit 1.4.68 (ASCII-safe export, hooks, MMD Start Next, specifieke/lokale items, hookcache en fade) blijven behouden.

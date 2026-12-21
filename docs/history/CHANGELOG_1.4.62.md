# Rotation One 1.4.62 – Chart Hooks Build Fix

## Buildfix
- Herstelt de compileerfout `CS0103` in `MainWindow.Hooks161.cs`.
- De hook-effectknop verwees naar de niet-bestaande WPF-control `RankingLibrarySongsList`.
- De knop gebruikt nu de werkelijk bestaande bibliotheeklijst `RankingFolderSongsList` uit `MainWindow.xaml`.

## Gedrag
- `Gebruik geselecteerd bibliotheekitem als effect` blijft dezelfde bedoelde workflow gebruiken: selecteer bovenaan bij **Direct uit bibliotheekmap** een jingle/effect en koppel dat als effect tussen de hooks.
- Alle functies uit 1.4.61 voor nummerjingles, automatische hooks, hook-MP3-export en hitlijstplanning blijven behouden.
- Geen functionaliteit is uitgeschakeld of uitgecommentarieerd om de build te laten slagen.

## Versie
- Applicatie-, assembly-, file-, save- en exportmanifestversie verhoogd naar `1.4.62`.

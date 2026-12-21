# Rotation One 1.3.4 — Smooth compositor cursor

- De zichtbare playhead draait nu als een afzonderlijke WPF compositor-animatie en wordt niet meer vanuit de UI-thread per frame verplaatst.
- Waveforms, titels, tijdliniaal, cuepunten, ducking en sweeperberekeningen blijven volledig statisch tijdens playback.
- Tijdslabel en logische cursorpositie worden slechts periodiek gesynchroniseerd.
- Autoscroll zet de cursor voortaan ver terug in het zichtbare venster, zodat dure ScrollViewer-layouts nog maar zelden nodig zijn.
- Bij zoomen, maximaliseren of opnieuw tekenen tijdens playback wordt de compositor-animatie correct hervat vanaf de echte audiopositie.
- Stoppen en einde playback zetten de cursor exact vast op de werkelijke positie.
- De mAirList-achtige sweeperwerking uit 1.3.3 blijft behouden.

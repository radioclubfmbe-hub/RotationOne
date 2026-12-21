# Rotation One 1.4.48 – Direct Cue & Draggable Markers

Datum: 10 augustus 2026

## Nieuw
- In DATABASE → Afgemix/cuepunten betekent een gewone klik op `Cue In`, `Fade In`, `Ramp 1/2/3`, `Hook In/Out`, `Start Next`, `Fade Out`, `Fade End`, `Cue Out` of `Outro` voortaan direct: **zet/verplaats dit punt naar de huidige waveformcursor**. Shift is niet meer nodig.
- `Ctrl+klik` op een markerknop springt alleen naar het bestaande markerpunt zonder het te verplaatsen.
- Alle cue-/mixmarkers op de database-waveform zijn nu rechtstreeks met de muis versleepbaar. Iedere marker krijgt een brede onzichtbare hitzone, een zichtbare grip en een label.
- De markerlabels worden bij dicht bij elkaar liggende punten over verschillende regels verdeeld, zodat bijvoorbeeld Cue In en Fade In afzonderlijk vast te nemen blijven.
- Tijdens marker-slepen wordt de waveform niet opnieuw opgebouwd, de MediaPlayer niet voortdurend geseekt en geen MMD-I/O uitgevoerd. Alleen lijn, grip en label bewegen.
- Bij mouse-up wordt één keer de markerwaarde gecommit, de markerlijst ververst en de bestaande MMD-autosync gestart.
- Dubbelklik op een marker speelt direct vanaf dat markerpunt.
- Slepen op lege waveform blijft de realtime cursor verplaatsen; dubbelklik op lege waveform speelt vanaf die positie.

## Waarom
Cuepunten moeten als een echte audio-editor aanvoelen. De database-editor gebruikt daarom nu hetzelfde lichte overlay-principe als de Mix Editor: statische waveform + interactieve markerlaag + losse cursorlaag.

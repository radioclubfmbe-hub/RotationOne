# Rotation One 1.4.43 – Realtime Cue Editor + zichtbare MMD-save

## Cue-editor performance
- Database-waveform opgesplitst in drie onafhankelijke lagen: statische waveform, cue-marker overlay en playhead overlay.
- Playbackcursor wordt op `CompositionTarget.Rendering` bijgewerkt: alleen de X-positie van één lijn verandert per renderframe.
- Milliseconden-label naast de bewegende cursor verwijderd om layout/measure-werk per frame te vermijden.
- De zware waveform en tijdgrid worden niet meer opnieuw opgebouwd wanneer een cuepunt wordt gezet of verplaatst.
- Tijdgrid gebruikt één geometry en een begrensd aantal lijnen/labels, ook bij extreem inzoomen.
- Waveformgeometrie wordt gecachet zolang song, zoom en viewport niet veranderen.
- Eén klik/slepen over de waveform verplaatst de cursor direct; tijdens het slepen gebeurt geen MediaPlayer-seek. Pas bij loslaten wordt één seek uitgevoerd. Dubbelklik blijft vanaf dat punt afspelen.
- Playback gebruikt een Stopwatch-gebaseerde compositorcursor met periodieke trage correctie tegen de echte MediaPlayer-klok.

## MMD / mAirList
- De knop `MMD / mAirList opslaan` staat nu zichtbaar in de tweede cue-toolbar en kan niet meer buiten beeld vallen door de zoomtoolbar.
- Duidelijke tekst vermeldt dat de companion `.mmd` automatisch naast het audiobestand wordt geschreven.
- Debounced automatische MMD-writes gebeuren voortaan in een achtergrondtaak; XML/disk-I/O blokkeert de cue-editor niet meer.
- Handmatige MMD-save blijft synchroon en toont pad/fouten expliciet.

## Ontwerpprincipe
De cue-editor volgt nu hetzelfde algemene performanceprincipe als professionele waveform-editors: precomputed/cached peaks als statische laag en zeer lichte overlays voor interactie.

## Versie
- Product/File/Assembly version: 1.4.43

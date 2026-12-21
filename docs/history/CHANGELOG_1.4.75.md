# Rotation One 1.4.75

## Algemene hooks
- Algemene hookinstellingen uit 1.4.74 zijn nu de centrale standaard voor alle hooktypes: fysieke fade, Start Next lead, MMD Start Next, Fade Out fallback, gain/loudness en MMD-refresh vóór export.
- Hookcache gebruikt voor MP3 een audio-payload fingerprint die ID3v2/ID3v1 negeert. Een metadata-/ID3-wijziging rendert daardoor niet onnodig alle hooks opnieuw.

## MMD + ID3 automatische writeback
- Nieuwe Settings-sectie **Automatische MMD + ID3 synchronisatie**.
- Metadata- en cuewijzigingen in Rotation One kunnen automatisch companion MMD-bestanden herschrijven.
- Ook bereikbare originele audiobestanden van songs die uit mAirListDB komen worden meegenomen, mits de optie **Ook originele mAirList-bronbestanden bijwerken** actief is.
- MP3-bestanden krijgen automatisch standaard ID3 title, artist, genre, year en BPM via TagLibSharp.
- Locked MP3-tags kunnen automatisch opnieuw geprobeerd worden zodra het bestand vrijkomt.
- MMD behoudt onbekende/custom mAirList metadata en vervangt alleen de door Rotation One beheerde velden.
- MMD writeback omvat cuepunten/mixmarkers, amplification/loudness en beschikbare Rotation One-attributen (genre, jaar, BPM, ISRC, taal, energie, mood, era, soundcode, grouping, populariteit en externe metadata).
- Handmatige knop in de Database heet nu **MMD + ID3 opslaan**.
- Nieuwe knop **Alle songs: MMD + ID3 nu synchroniseren**.
- Nieuwe lokale imports worden onmiddellijk in de automatische metadata-syncqueue gezet.
- De .mldb zelf blijft bewust alleen-lezen; mAirListDB kan daarna Synchronize/Re-read metadata gebruiken om zijn eigen database-records te verversen.

## Universele detachable workspaces
- Nieuwe Settings-sectie **Werkruimtes / panelen op tweede scherm**.
- Alle zichtbare hoofdkaarten krijgen automatisch een kleine **⛶**-knop om de volledige kaart in een apart venster te openen.
- Belangrijke DataGrids, ListBoxes, TreeViews, ScrollViewers en Canvassen met een naam krijgen via rechtermuisknop **Open in apart venster** en **Maximaliseer in apart venster**.
- Dit werkt ook voor Database, Playlist-delen, Mix Editor-tijdlijn, Mixpunten/cuepunt-tabellen, Rules, Templates, lijsten en andere werkpanelen zodra hun tab zichtbaar wordt.
- Een losgemaakt paneel kan naar een tweede monitor worden gesleept; het bronvenster toont een placeholder.
- Sluiten van het losse venster plaatst het paneel automatisch terug op exact zijn oorspronkelijke positie en layout.
- Losgemaakte panelen kunnen standaard gemaximaliseerd openen.
- De bestaande speciale Mix Production-maximalisatie blijft bestaan; de universele laag voegt daarnaast losse subpanelen toe.

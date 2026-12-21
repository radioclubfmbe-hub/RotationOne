# Rotation One 1.4.78 – Hooks as Music for mAirList

## Wijziging

- Alle door Rotation One gegenereerde hookclips worden bij mAirList-export nu expliciet als **Music** aangeboden in plaats van Jingle.
- De companion `.mp3.mmd` van een hook bevat nu `<Type>Music</Type>`.
- De TPI `F`-regel van een hook gebruikt eveneens `Music` als itemtype.
- Intern in Rotation One blijft het playlistitem `Type=Hook`; daardoor blijven hookcache, hitlijstoverzicht, Coming Up, MMD-vernieuwing en herkenning intact.
- Bij export wordt een bestaande oude hook-MMD opnieuw geschreven, waardoor een oude `<Type>Jingle</Type>` automatisch naar `<Type>Music</Type>` wordt omgezet.
- De hook blijft via de externe `F`-route gaan en krijgt geen mAirList database-ID van de volledige bronsong.
- De bestaande hookcuepunten blijven behouden: Cue In, Hook In, Start Next, Hook Fade, Hook Out en Cue Out.
- De speciale hookimport blijft `MDD,Duration` gebruiken zonder AutoCue, Normalize of DatabaseLookup.

## Testdoel

Na opnieuw exporteren en opnieuw importeren in mAirList moet de hook in de itemeigenschappen als **Music** staan. Dit is een gerichte test om uit te sluiten dat de mAirList Jingle-route de cuepunten/segue anders behandelt.

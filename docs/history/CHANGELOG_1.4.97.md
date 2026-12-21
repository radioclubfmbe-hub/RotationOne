# Rotation One 1.4.97 – BASS Audio Engine

## Nieuw
- **BASS x64** is toegevoegd als snelle native audio-engine voor database audition.
- De benodigde runtimebestanden `bass.dll`, `bassmix.dll` en `bass_fx.dll` worden bij build/publish automatisch naast `RotationOne.exe` geplaatst.
- Losse database-mapvensters proberen voortaan eveneens eerst BASS voor afspelen, pauzeren en seeken.
- De **Mix Editor** gebruikt bij voorkeur een realtime **BASSmix**-timeline voor songs, jingles/sweepers, fades, gain en ducking.
- De bestaande NAudio-multitrackpreview blijft volledig aanwezig als automatische veilige fallback.
- **Auto Hook** behoudt de bestaande energie/refrein-analyse en gebruikt aanvullend **BASS_FX** om Hook In/Out waar mogelijk naar nabije beatgrenzen te verfijnen.
- Mix Editor toont tijdens preview welke backend werkelijk actief is: `BASSmix realtime` of `NAudio veilige fallback`.

## Compatibiliteit en veiligheid
- Bestaande 1.4.96- en oudere projectbestanden blijven laadbaar.
- De planner-engine, regels, stationisolatie, templates, playlistdekking en exports zijn niet vervangen door BASS.
- Rotation One 1.4.97 bouwt bewust als **x64**, passend bij de meegeleverde native BASS DLL's.
- `Bass.Net.dll` is niet nodig: Rotation One gebruikt een kleine eigen native interoplaag en levert alleen de runtime-DLL's mee die werkelijk nodig zijn.

# Rotation One 1.4.68 – ASCII-safe audio-export + Hook Start Next

## Opgelost: mAirList kan sommige F-bestanden niet openen
- Rotation One maakt voor **alle eigen exportaudio** voortaan een 7-bit ASCII-bestandsnaam.
- Dit geldt voor:
  - `export\\hooks`;
  - alle rechtstreeks in Rotation One geïmporteerde songs/jingles in `export\\songs`.
- Accenten/diakritische tekens verdwijnen alleen uit de **fysieke bestandsnaam**. Artiest, titel en overige metadata behouden hun correcte Unicode-spelling.
- Voorbeelden:
  - `Luísa Sonza` → bestand `Luisa Sonza...mp3`;
  - `Beyoncé` → bestand `Beyonce...mp3`.
- De TPI-export gebruikt voor `F`-regels altijd het werkelijk bestaande ASCII-pad voor Rotation One-owned audio.
- De exacte `.mlp`- en `.m3u8`-exports gebruiken hetzelfde herstelde pad.

## Migratie van bestaande projecten
- Bij het openen van een bestaand `.vmp`-project controleert Rotation One lokale imports en hookbestanden automatisch.
- Bestaande bestanden met accenten in `export\\songs` of `export\\hooks` worden veilig hernoemd naar de ASCII-variant.
- Bijhorende companion `.mmd`-bestanden worden mee hernoemd.
- Het `<Filename>`/`<FileName>`-veld in een bestaande MMD wordt aangepast naar het nieuwe fysieke pad.
- Ook een **reeds geplande playlist** met een oud Unicode-pad wordt tijdens TPI/MLP-export hersteld: als het oude pad ontbreekt maar de ASCII-sibling bestaat, gebruikt Rotation One de bestaande ASCII-file.

## Nieuwe imports
- Nieuwe songs die rechtstreeks in Rotation One worden toegevoegd, worden al bij het kopiëren naar `export\\songs` ASCII-safe genoemd.
- Dit geldt zowel voor bulk-import als voor audio die vanuit de hitlijsteditor wordt toegevoegd.
- Naamconflicten worden nog steeds veilig met een volgnummer opgelost.

## Hooks
- Nieuwe hook-MP3's gebruiken altijd een ASCII-safe bestandsnaam.
- Een bestaande hookcache met Unicode-bestandsnaam wordt naar de ASCII-naam gemigreerd zonder de hook onnodig opnieuw te analyseren.
- De fysieke korte fade-out blijft behouden.
- De hook companion MMD koppelt **Start Next exact aan het begin van de hook-fade**:
  - Hook Fade = fade-start;
  - Fade Out = fade-start;
  - **Start Next = fade-start**;
  - Fade End / Hook Out / Cue Out = einde hook.
- Daardoor mag mAirList het volgende item starten zodra de korte hookfade begint.

## Versie
- Applicatie-, file- en assemblyversion: **1.4.68**.
- Project-saveformat en exportmanifest: **1.4.68**.

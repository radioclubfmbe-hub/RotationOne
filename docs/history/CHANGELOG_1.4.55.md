# Rotation One 1.4.55 – R128 Loudness Analysis

## Nieuw: LUFS-analyse per song en in bulk

- Nieuwe knop **LUFS analyseren** in de DATABASE-toolbar.
- Dezelfde analyseknop staat ook in **Metadata** en **Afgemix / cuepunten**.
- Eén of meerdere geselecteerde database-items kunnen tegelijk worden geanalyseerd.
- De zware audiodecode en EBU R128-berekening draait op achtergrondthreads zodat de WPF-interface beschikbaar blijft.
- Bulk-analyse respecteert de ingestelde CPU-limiet en gebruikt maximaal 8 parallelle audiodecoders om SSD/netwerkopslag niet onnodig te laten thrashen.
- De database bevat een nieuwe read-only kolom **LUFS**.
- In Metadata staat **Loudness (LUFS)** met de laatst gemeten waarde en bron/tijdstip.

## Analyse

- Rotation One meet **integrated loudness** volgens het EBU R128 / ITU-R BS.1770-principe:
  - audio wordt naar 48 kHz gebracht;
  - K-weighting;
  - 400 ms analysevensters met 75% overlap;
  - absolute gate op -70 LUFS;
  - relatieve gate op -10 LU;
  - geïntegreerde LUFS-waarde over het volledige item.
- MP3, WAV en andere door de bestaande NAudio/Windows-decoders ondersteunde formaten gebruiken dezelfde robuuste decodeketen als de cue-editor.
- Rotation One bewaart daarnaast de gemeten sample peak. Een niet-gemeten **True Peak** wordt bewust niet verzonnen.
- De analyse verandert het audiobestand zelf niet.

## mAirList MMD

- De bestaande MMD-sync schrijft nu gemeten audioniveaus in het mAirList `<Levels>`-blok:
  - `<Peak>` voor de gemeten sample peak in mAirList's dBFS-notatie;
  - `<Loudness>` voor de geïntegreerde LUFS-waarde.
- Bestaande onbekende velden in `<Levels>`, zoals een door mAirList gemeten `<TruePeak>`, blijven behouden.
- Een bestaande mAirList `<Amplification>` wordt bij een pure LUFS/cuepoint-sync niet meer gewist wanneer Rotation One zelf geen expliciete gain heeft; bestaande normalisatie blijft dus beschermd.
- Na een handmatige of bulk-LUFS-analyse wordt de companion `.mmd` automatisch via de bestaande achtergrond-MMD-sync bijgewerkt.
- Voor Rotation One-only bestanden die naar `export\songs` worden gekopieerd komt de MMD naast dat gedeelde audiobestand te staan.
- Ook de MLP-export neemt beschikbare `<Levels>` mee.

## Nieuwe imports

- Nieuwe setting **LUFS analyseren bij nieuwe songs** onder `SETTINGS > Performance-engine > Waveformcache & AutoCue` (standaard AAN).
- Bij `Meerdere songs toevoegen` kan Rotation One tijdens dezelfde achtergrond-import automatisch waveform, AutoCue en LUFS berekenen.
- De gemeten LUFS-waarde wordt daarna direct in het Rotation One-project en de MMD bewaard.

## Opslaan en database-refresh

- LUFS, sample peak, analysedatum en analysebron zitten in de `.vmp` projectsave.
- Een bewuste herlaad van de mAirList-database wist Rotation One's eigen loudnessmetingen niet; ze worden op stabiel bronpad en als fallback unieke artiest/titel teruggekoppeld.

## Belangrijk

De LUFS-waarde is een **meting**, geen destructieve normalisatie van het audiobestand. mAirList kan deze analyse gebruiken voor zijn R128-normalisatie/playout-gain wanneer die functie in mAirList is ingesteld. Rotation One schrijft niet automatisch een willekeurige target-gain, omdat het gewenste doelniveau station-/playoutafhankelijk is.

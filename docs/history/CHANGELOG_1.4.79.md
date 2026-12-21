# Rotation One 1.4.79 – MMD Master Export

## Hoofdwijziging

- De standaard mAirList-workflow is nu **TPI + companion MMD**. Een `.mlp` is niet verplicht om nieuwe Rotation One-bestanden of hooks correct te laden.
- Voor **alle Rotation One-beheerde nieuwe/lokale audio** (negatieve/local IDs) en voor hooks wordt de actuele `.mmd` vóór export geforceerd bijgewerkt.
- MP3-bestanden krijgen waar mogelijk tegelijk de actuele standaard-ID3-tags.
- TPI exporteert deze bestanden als `F` en zet tijdelijk `ImportTasks=MDD,Duration`, zodat mAirList de companion metadata gebruikt zonder AutoCue/Normalize/DatabaseLookup die de Rotation One-cuepunten opnieuw zouden kunnen wijzigen.
- Na elk dergelijk bestand wordt `ImportTasks=*` hersteld.

## MLP is voortaan optioneel en veilig

- Rotation One blijft een `.mlp` genereren als optionele exacte playlist-snapshot.
- Voor hooks en alle nieuwe/lokale Rotation One-bestanden leest de MLP-export **de zojuist geschreven MMD op schijf terug**.
- Type, duur, amplification, Peak/Loudness en cuepunten in de MLP komen daardoor uit dezelfde MMD-master.
- Een reeds aanwezige `Start Next` of `Fade Out` uit de MMD wordt niet meer vervangen door een oude plannerwaarde.
- Hiermee wordt de fout voorkomen waarbij een hook-MMD bijvoorbeeld `Start Next=8.9` bevatte terwijl de MLP opnieuw `Start Next=10` schreef.

## Belangrijk

- Een bestaande mAirListDB-song die via een TPI `I`-regel wordt geladen blijft een database-item. Voor zulke bestaande database-items is de mAirListDB-metadata leidend; deze versie verandert bewust de database zelf niet rechtstreeks.
- Gebruik voor de normale Mini Scheduler-route de `.tpi`. De `.mlp` hoef je niet daarnaast te laden. Gebruik de MLP alleen wanneer je bewust een exacte playlist-snapshot met playlistniveau-mixen wilt openen.

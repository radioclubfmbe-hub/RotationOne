# Rotation One 1.4.81 — MMD Force Import

## Waarom deze versie
In 1.4.80 was MLP al volledig verwijderd, maar mAirList kon bij bestaande database-items nog steeds de oude database-metadata gebruiken. Daarnaast zette Rotation One na sommige File-items de TPI ImportTasks terug naar `*`, waardoor mAirList opnieuw AutoCue/Normalize/DatabaseLookup kon uitvoeren.

## Wijzigingen
- TPI zet nu één keer bovenaan `ImportTasks=MDD,Duration` voor alle `F`-regels.
- Rotation One zet ImportTasks nergens meer terug naar `*`.
- Nieuwe setting onder **Settings → Automatische MMD + ID3 synchronisatie**:
  - `mAirListDB-songs via F + MMD exporteren (geen handmatige Re-read)`.
- Als deze optie aan staat en het originele mAirList-audiopad bereikbaar is:
  1. Rotation One schrijft vlak voor export de actuele MMD naast het originele audiobestand.
  2. ID3 wordt waar mogelijk eveneens bijgewerkt.
  3. De song wordt als `F` in de TPI gezet zodat mAirList de actuele MMD opnieuw importeert.
- Als het originele mAirList-pad niet bereikbaar is, valt Rotation One veilig terug op de bestaande `I`-regel.
- MMD's die Rotation One schrijft krijgen de attributen `RotationOneManaged=1` en `RotationOneVersion=1.4.81`.
- Hooks en lokale Rotation One-bestanden blijven via `F` lopen en gebruiken dezelfde globale MMD-importmodus.
- MLP blijft volledig uitgeschakeld.

## Belangrijke trade-off
Een mAirListDB-song die via `F` wordt geladen heeft in de playlist niet dezelfde interne mAirListDB-ID als een `I`-item. Zet de nieuwe optie uit wanneer behoud van database-ID's belangrijker is dan directe MMD-writeback.

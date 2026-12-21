# Rotation One 1.4.83 — Seizoensplanning Build Fix

- Fix voor buildfout CS1503 in `MainWindow.SeasonPlanning182.cs` regel 295.
- De seizoensintensiteit wordt nu correct als tekst met 0 decimalen geformatteerd voordat ze aan de `StringBuilder` wordt toegevoegd.
- Geen functionele wijziging aan de seizoensplanner: 1.4.83 is een gerichte buildfix bovenop 1.4.82.
- Bestaande TPI/MMD-, playlist-, rules-, hook- en metadatafunctionaliteit is ongewijzigd.

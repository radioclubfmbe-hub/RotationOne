# Rotation One 1.4.91

## Compilefix
- Opgelost: `CS0103` in `MainWindow.AutoRepair190.cs` op de twee foutafhandelingsregels.
- `WpfMessageBox` was een file-local alias in een ander partial-classbestand en was daardoor hier niet zichtbaar.
- Beide aanroepen gebruiken nu expliciet `System.Windows.MessageBox.Show(...)`.

## Behouden uit 1.4.90
- Automatisch opnieuw plannen van herstelbare muziekblokfouten.
- Geldige kandidaten worden geplaatst ongeacht positieve of negatieve score; score is alleen rangorde.
- Knop om fouten over een volledige periode opnieuw te plannen.
- Positiegerichte analyse van niet-ingevulde muziekposities.
- Beschermd TOTW-paar: TOTW-jingle direct vóór de TOTW-song, zonder advertising/jingle/TOTH ertussen.

Er zijn geen functionele plannerregels gewijzigd in deze compilefix.

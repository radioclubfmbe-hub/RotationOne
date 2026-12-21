# Rotation One 1.4.44 – Realtime Cue Compile Fix

## Opgelost
- Compilefout `CS0104: Path is an ambiguous reference` in `MainWindow.RealtimeCue143.cs` opgelost.
- Oorzaak: Rotation One heeft een globale `System.IO` using, terwijl de realtime waveformlaag ook `System.Windows.Shapes.Path` gebruikt.
- De waveform-renderer gebruikt nu expliciet de alias `ShapePath = System.Windows.Shapes.Path`.
- Alle vier de nieuwe WPF waveform-paths zijn daardoor ondubbelzinnig en botsen niet meer met `System.IO.Path`.

## Behouden
- Realtime cue-editor van 1.4.43 blijft ongewijzigd qua gedrag.
- Gescheiden waveform-, marker- en cursorlagen blijven actief.
- MMD/mAirList-sync uit 1.4.42/1.4.43 blijft behouden.
- Geen planningsregels, templatefuncties of databasefuncties zijn gewijzigd.

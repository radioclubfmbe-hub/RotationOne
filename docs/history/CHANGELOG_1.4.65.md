# Rotation One 1.4.65 – Hook Cache Build Fix

## Buildfix

- Herstelt drie `CS0176` compileerfouten in `MainWindow.Hooks161.cs`.
- `Dispatcher.Yield(...)` wordt nu expliciet aangeroepen via het WPF-type `System.Windows.Threading.Dispatcher`.
- De fout zat op de UI-yieldpunten van Auto Hook, bulk hook-export en hookcache-voorbereiding.
- Functioneel gedrag van de hookcache, fade-out en specifieke items uit 1.4.64 blijft behouden.

## Versie

- Applicatie-, file- en assemblyversion verhoogd naar 1.4.65.
- Project save-format en exportmanifest bijgewerkt naar 1.4.65.

# Rotation One 1.5.18 — namespace/compile hardening

## Opgelost
- 15× `CS0103` in `MainWindow.ExternalItems1504.cs` opgelost.
- `using VersuzMusicPlanner.Services;` toegevoegd zodat `RemoteClientService1505` en `ServerClientMode1516` zichtbaar zijn in deze partial class.
- Automatische statische controle toegevoegd voor alle top-level service-types: on-gekwalificeerde referenties buiten `Services` moeten een `using VersuzMusicPlanner.Services;` hebben.
- De eerdere `CS0509` sealed-inheritancefix blijft behouden.
- Buildhelpers blijven eerst de volledige solution compileren vóór publish.

## Functioneel ongewijzigd
Alle functies uit 1.5.16/1.5.17 blijven behouden: server-side planningqueue, volledige Server Client, web playlist editor, server-lokale mAirList-bronnen, vaste nieuws-MP3 en snellere remote client.

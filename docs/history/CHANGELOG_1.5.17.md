# Rotation One 1.5.17 — compile/build hardening

## Opgelost
- CS0509: `ServerPlanningJob1516` kon niet erven van de ten onrechte `sealed` gedeclareerde `ServerPlanningJobRequest1516`.
- Dezelfde fout zat ook in de interne serverplanning-DTO en is daar eveneens hersteld.
- `MAAK_ALLE_EXE.cmd` compileert nu eerst de volledige solution vóór de publish van Client, Server Client, Server en Server Console.
- `MAAK_SERVER_EXE.cmd` bouwt nu óók de verplichte `RotationOne.ServerClient.exe`; server-side planning kan daardoor niet meer per ongeluk zonder plannerworker worden uitgerold.
- Oude helper `MAAK_BEIDE_EXE.cmd` en `BUILD_AND_PUBLISH_ALL.cmd` verwijzen nu naar de complete gecontroleerde build, zodat ze geen onvolledige servermap meer maken.
- Nieuwe snelle helper `CONTROLEER_BUILD_EERST.cmd` voor restore + compilecheck zonder volledige self-contained publish.

## Ongewijzigd uit 1.5.16
- Server-side planning queue.
- Volledige Server Client.
- Web Playlist Editor en beperkte Web Mix Editor.
- Vast nieuws-MP3/serverbronworkflow.
- Snellere remote client en gewijzigde afsluit-save.

## Validatie in deze omgeving
De Windows/.NET 8 WPF SDK is hier niet geïnstalleerd, dus een echte `dotnet build` kan hier niet worden uitgevoerd. Daarom is een uitgebreidere statische controle uitgevoerd op projectstructuur, XML/XAML, event-handlers, sealed-inheritance, nested-project exclusions, buildhelpers en bron-delimiters. De Windows-build op jouw ontwikkel-pc blijft de definitieve compilercheck.

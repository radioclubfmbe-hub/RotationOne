# Rotation One 1.5.19 — Server-local + Warm Planner + Full Web Mix

## Waarom deze versie
1.5.19 richt zich op de grootste praktische vertraging die na 1.5.16–1.5.18 nog overbleef: een planningjob mocht niet telkens het volledige grote `.vmp` opnieuw laden, en de client mocht na één gepland uur evenmin opnieuw het volledige project downloaden/deserialiseren.

## Warme serverplanner
- `RotationOne.Server.exe` start op de achtergrond één verborgen `RotationOne.ServerClient.exe --planning-host`.
- Het centrale VMP wordt door die plannerhost één keer geladen en blijft in RAM.
- Volgende uur/dag/range/periode-jobs worden via een pipe/stdin naar dezelfde planner gestuurd.
- Als het VMP buiten de planner is gewijzigd, detecteert de host dat vóór de volgende job en vernieuwt hij zijn geheugen.
- Annuleren van een lopende job stopt de plannerhost veilig; de volgende job start automatisch een verse host.

## Geen minutenlange full-project refresh meer na planning
- Na een voltooide serverjob haalt de Windows client alleen de door die job gewijzigde uren op.
- De centrale station/dag/hour-cache wordt in de actieve WPF-client bijgewerkt.
- Geen automatische download + deserialisatie van het volledige VMP meer na één uur planning.
- Dit geldt zowel voor de gewone remote client als de volledige Server Client.

## Volledige Server Client blijft lokaal werken
- `RotationOne.ServerClient.exe` blijft verbonden met `127.0.0.1:5500` voor accounts, locks en serverjobs.
- Het centrale `.vmp` wordt op de server echter rechtstreeks vanaf `ProjectPath` geopend.
- mAirList `.mldb`, audio, nieuws, shows en Playout One-mappen kunnen rechtstreeks vanaf de serverdisk gebruikt worden.
- Geen projectdownload/cache/upload voor bestanden die al op dezelfde server staan.

## Web Planning
- Station is nu een echte dropdown, gevuld uit de centrale stationlijst.
- Planningstype is duidelijk vertaald: `1 uur`, `Volledige dag`, `Urenrange`, `Periode`.
- De bestaande online serverqueue blijft behouden.

## Volledige Web Mix / Segue Editor
De oude compacte numerieke webeditor is vervangen door een waveform-gebaseerde A/B/S editor:
- echte serveraudio naar de browser via authenticated range-enabled audio endpoint;
- waveform A (uitgaand), B (inkomend) en optioneel S (sweeper);
- Start Next-lijn rechtstreeks slepen op de waveform;
- sweeper-start rechtstreeks slepen;
- zoom in/uit, fit en muiswielzoom;
- overgang previewen in de browser via Web Audio;
- fade in, fade out, overlap, gain en transition curve;
- sweeper offset en ducking;
- mute/solo per playlistitem;
- centrale cue-markerweergave: Cue In, Fade In, Mix In, Intro 1/2/3, Outro, Early Seg, Start Next, Fade Out, Fade End, Cue Out, Hook In/Fade/Out en Loop In/Out;
- mixwijzigingen blijven revision-safe en centraal opgeslagen.

## Webperformance
- Het grote VMP wordt door de Web Playlist Store in RAM gecachet.
- Alleen wanneer de centrale projectfile extern wijzigt wordt opnieuw geparsed.
- Web optimistic-lock revisies gebruiken file length + last-write ticks; geen SHA256 scan van honderden MB bij iedere playlistrequest meer.

## Build
Gebruik eerst `CONTROLEER_BUILD_EERST.cmd`, daarna `MAAK_ALLE_EXE.cmd`.

> Beperking van de meegeleverde validatie: deze artifactomgeving heeft geen Windows/.NET WPF SDK. De definitieve Roslyn/WPF compilecontrole gebeurt daarom op de Windows build-pc.

# Rotation One 1.4.72 – Coming Up Hooks Build Fix

## Buildfout 1.4.71 hersteld

Versie 1.4.71 bevatte in `MainWindow.ComingUpHooks171.cs` twee verwijzingen naar `HookAudioService`, maar dit nieuwe partial-bestand importeerde de namespace `VersuzMusicPlanner.Services` niet.

Daardoor gaf de Windows compiler:

- `CS0103` rond regel 188: `HookAudioService` bestaat niet in de huidige context.
- `CS0103` rond regel 191: `HookAudioService` bestaat niet in de huidige context.

1.4.72 voegt de ontbrekende service-namespace toe. De Coming Up hook gebruikt daardoor opnieuw dezelfde bestaande `HookAudioService` als de gewone hookcache, Hook Library en MMD-service.

## Functionaliteit behouden

Er is voor deze buildfix geen Coming Up- of hookfunctionaliteit verwijderd. De functies uit 1.4.71 blijven behouden:

- Coming up hook in uurtemplates;
- eerste song na volgende reclame;
- volgende / 2e / 3e muzieksong vooruit;
- asynchrone hookcache;
- externe TPI `F`-export voor korte hook-MP3's;
- Start Next op het begin van de fysieke hookfade;
- hookvolume volgens de loudness/gain-correctie van de bronsong;
- bestaande stationregels, virtuele databasefolders, hook library en ASCII-safe exportpaden.

## Extra regressiecontrole

De statische controle voor 1.4.72 controleert nu expliciet dat elk MainWindow-partial dat `HookAudioService` gebruikt de juiste service-namespace importeert of een volledig gekwalificeerde typenaam gebruikt. Dit specifieke type compilefout wordt zo voortaan eerder gesignaleerd.

## Versie

- Applicatie-, file- en assemblyversion: **1.4.72**.
- Project-saveformat en exportmanifest: **1.4.72**.

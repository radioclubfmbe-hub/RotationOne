# Rotation One 1.5.02 – Isolated Hook Worker

## Doel
Rotation One mocht bij langdurige hookgeneratie niet meer als volledig proces verdwijnen. In 1.5.01 bleven analyse, BASS_FX en Media Foundation MP3-rendering in het hoofdproces actief. Een fatale native fout kan de normale .NET crashguards passeren.

## 1.5.02
- Auto Hook + MP3 wordt per song in een apart Rotation One workerproces uitgevoerd.
- De worker opent geen login, hoofdvenster of automatische splash.
- Na iedere hook stopt de worker; Windows ruimt daardoor alle native decoder-, BASS_FX- en Media Foundation-resources volledig op.
- Als een worker native crasht, blijft de hoofdapp actief. Het item krijgt een fout, het checkpoint wordt geschreven en de bulkjob gaat door met de volgende song.
- Worker-timeout: 3 minuten per hook. Een vastgelopen worker wordt beëindigd zonder Rotation One te sluiten.
- Worker gebruikt BASS device 0 / no-sound, zodat hookanalyse niet concurreert met het echte preview-audioapparaat.
- Oude bestaande hook-MP3 wordt pas verwijderd nadat de nieuwe worker succesvol heeft gerenderd.
- Analyse + export zijn samengevoegd tot één geïsoleerde operatie; het hoofdproces opent het audiobestand daardoor niet eerst nogmaals voor dezelfde bulk-hook.
- Hook checkpoint/resume uit 1.5.01 blijft behouden.
- Automatische back-up blijft tijdens een actieve hookjob uitgesteld.
- SaveFormatVersion en zichtbare versie zijn 1.5.02.

## Verwacht gedrag bij een defecte song/native fout
In plaats van dat Rotation One verdwijnt:
1. worker stopt/crasht;
2. Rotation One blijft open;
3. song wordt als mislukte hook geregistreerd;
4. checkpoint gaat naar het volgende item;
5. bulkjob loopt verder.

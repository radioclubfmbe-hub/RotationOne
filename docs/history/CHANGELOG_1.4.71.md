# Rotation One 1.4.71 – Coming Up Hooks + mAirList Start Next + Loudness

## Coming up hook in uurtemplates

Nieuw uurtemplate-element **Coming up hook**.

Rotation One kan nu op een vaste templatepositie automatisch een korte teaserhook plaatsen van een song die pas later in de definitieve playlist komt. Beschikbare doelen:

- Eerste song na volgende reclame
- Volgende muzieksong
- 2e muzieksong vooruit
- 3e muzieksong vooruit

De maximale hookduur is per template-element instelbaar van 1 t/m 10 seconden.

### Definitieve playlist is leidend

De Coming up hook bewaart geen vaste song-ID in het template. Rotation One plant eerst het uur en zoekt daarna de werkelijke toekomstige muzieksong in de definitieve playlist. Daardoor blijft de teaser correct wanneer de planner een andere song kiest.

Voor **Eerste song na volgende reclame** zoekt Rotation One eerst het volgende Advertising-item vanaf de teaserpositie en daarna de eerste echte muzieksong erachter.

Ontbrekende hooks worden via de bestaande asynchrone hookcache voorbereid. De zware hookanalyse/rendering gebeurt dus niet als lange synchrone audiobewerking midden in de gewone plannerlus.

### Exportveilig

De uiteindelijke Coming up hook blijft een echt extern hookbestand. `SongId` wordt bewust niet op de playlistclip gezet, zodat TPI-export de korte `_HOOK.mp3` via een `F`-regel exporteert en niet per ongeluk via een positieve mAirList database-ID de volledige bronsong afspeelt.

## mAirList Start Next hersteld voor hooks

De gerenderde hook-MP3 bevat zijn korte fade-out fysiek in het audiobestand.

De companion MMD bevat daarom voor hooks nu:

- Cue In = begin hookclip
- Hook In = begin hookclip
- Hook Fade = begin fysieke fade
- **Start Next = begin fysieke fade**
- Hook Out = einde hookclip
- Cue Out = einde hookclip

Voor de korte hookclip worden niet langer extra `Fade Out` en `Fade End` markers op hetzelfde punt geschreven. Dit voorkomt dat een softwarematige Fade Out de Start Next-marker visueel/operationeel overlapt en voorkomt een dubbele fade bovenop de reeds gerenderde audiofade.

Ook hookitems in het bestaande hitlijst-hookoverzicht krijgen nu `StartNextOffsetSeconds` op het begin van hun fysieke fade. Daardoor wordt Start Next eveneens meegenomen in een exacte MLP-export.

Bestaande gecachte hook-MP3's hoeven niet opnieuw gerenderd te worden om deze fix te krijgen: wanneer Rotation One een voorbereide hook gebruikt, wordt zijn companion MMD opnieuw gesynchroniseerd.

## Hookvolume gelijk aan normale songplayout

Een gerenderde hook erft voortaan de playout-gain van zijn bronsong:

- eerst de bestaande R128/LUFS-normalisatiecorrectie (`LoudnessNormalizationGainDb`);
- anders de handmatige `GainDb` van de song.

Deze correctie wordt zowel in de hook-MMD als op het Rotation One playlistitem gezet. Een hook van een luid gemasterde track hoort daardoor niet meer plots harder te staan dan dezelfde track wanneer die als normale song door mAirList wordt afgespeeld.

De MP3 wordt niet onnodig een tweede keer fysiek genormaliseerd: Rotation One gebruikt dezelfde playoutcorrectie als de bronsong, zodat de bestaande loudnessworkflow leidend blijft.

## Planningintegratie

Coming up hooks worden afgewerkt bij:

- één uur plannen;
- volledige dag/varianten plannen;
- week-/periodeplanning via de bestaande dagplanner;
- wekelijkse hitlijstplanning;
- directe ranked-list periodeplanning.

Bij een handmatig kortere Hook Out dan de gereserveerde template-duur wordt alleen de sequentiële playlist vóór het volgende harde klokanker gecorrigeerd. TOTH/nieuws/fixed anchors blijven op hun harde tijd staan.

## Bestaande functies behouden

- Stationregels, echte Station.Id-koppeling, uurblokken en regelaudit uit 1.4.70 blijven behouden.
- Virtuele databasefolders en hitlijstweekfolders blijven behouden.
- Hook library, ASCII-safe exportpaden, lokale songs, hookcache en fysieke hookfade blijven behouden.
- TPI/MLP/MMD-export blijft compatibel met de bestaande Rotation One workflow.

## Versie

- Applicatie-, file- en assemblyversion: **1.4.71**.
- Project-saveformat en exportmanifest: **1.4.71**.

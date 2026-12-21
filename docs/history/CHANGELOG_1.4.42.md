# Rotation One 1.4.42 – mAirList MMD Sync

## Nieuw

- Rotation One kan nu een native mAirList companion `.mmd` schrijven/actualiseren naast ieder bereikbaar audiobestand.
- Werkt zowel voor:
  - nieuwe Rotation One-only items (negatieve/local ID), als
  - items die oorspronkelijk uit mAirListDB zijn ingelezen (positieve database-ID).
- Nieuwe knop **DATABASE → Afgemix / cuepunten → MMD opslaan** voor handmatige synchronisatie van één of meerdere geselecteerde items.
- MMD wordt automatisch met 700 ms debounce bijgewerkt na wijzigingen aan:
  - artiest;
  - titel;
  - itemtype;
  - genre;
  - taal;
  - jaar;
  - BPM;
  - gain/amplification;
  - Cue In / Fade In;
  - Ramp 1/2/3;
  - Hook In/Out;
  - Loop In/Out;
  - Outro;
  - Start Next;
  - Fade Out / Fade End;
  - Cue Out;
  - Anchor;
  - AutoCue-resultaten;
  - markerwijzigingen vanuit de Mix Editor.
- Bulk editor en Undo van bulk editor triggeren eveneens een MMD-sync.
- Project opslaan forceert eerst alle nog wachtende MMD-wijzigingen.
- mAirList-export forceert eveneens eerst de MMD-wachtrij, zodat een export niet vlak voor de debounce-timer met oude metadata vertrekt.
- Rotation One-only audio in `export\\songs` krijgt automatisch de actuele `.mmd` naast de gedeelde audiokopie.
- Voor bestaande mAirListDB-items probeert Rotation One eerst het originele mAirList-audiopad; als dat niet bereikbaar is, worden handmatige/path-mapped lokale audiopaden gebruikt.

## Behoud van bestaande MMD-data

- Een bestaande MMD wordt ingelezen en bijgewerkt in plaats van blind vervangen.
- Onbekende XML-velden, acties en attributen blijven zo veel mogelijk behouden.
- Rotation One vervangt alleen de metadata die het zelf beheert en de marker-CueData.
- Schrijven gebeurt via een tijdelijk bestand en daarna atomair vervangen.

## Belangrijke mAirListDB-opmerking

Een bijgewerkte MMD wijzigt niet automatisch de bestaande record in mAirListDB. Wanneer een bestand al in een aangesloten mAirListDB staat, gebruikt mAirList normaal de database-record met voorrang. Gebruik in mAirListDB **Mass Edit → Re-read MMD** wanneer de database-record zelf de nieuwe MMD-cuepunten/metadata moet overnemen. Rotation One schrijft de MMD wél correct bij als sidecar/back-up en voor file-based imports.

## Versie

- Product/File/Assembly version: 1.4.42

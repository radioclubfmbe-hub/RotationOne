# Rotation One 1.4.61 – Chart Hooks & Number Jingle Pairing

## Nummerjingles
- Nummerjingle en bijbehorende lijsttrack worden als één logische groep behandeld.
- `Nummer X` wordt altijd direct vóór lijstpositie `#X` geplaatst.
- Bij opnieuw plannen/verversen worden oude losse nummerjingles eerst verwijderd.
- Voor mAirList-export draait nog een laatste integriteitscontrole zodat ook een oudere reeds geplande playlist wordt hersteld vóór TPI/MLP wordt geschreven.

## Automatische hitlijst-hooks
- Per lijst kan een hookoverzicht worden geactiveerd.
- Triggerposities zijn vrij instelbaar, bijvoorbeeld `40,30,20,10`.
- Aantal hooks is instelbaar (standaard 10).
- Richting:
  - `Afgelopen songs`: vóór #10 worden bij 10 hooks #20 t/m #11 gebruikt.
  - `Komende songs`: vanaf de trigger vooruit richting #1.
- Maximale hookduur is per lijst instelbaar, maximaal 10 seconden.
- Voor iedere hook kan opnieuw de bestaande nummerjingle worden afgespeeld.
- Optioneel kan één bibliotheekitem als effect/stinger tussen de hooks worden gekozen.
- Hookoverzicht + nummerjingle van de echte positie + echte lijsttrack vormen in de directe lijstplanner één ondeelbare groep; advertising wordt er niet middenin gezet.
- Hookinstellingen worden in het VMP-project opgeslagen en bij `Volgende week kopiëren` meegenomen.

## Hookanalyse en database
- `Auto Hook` bepaalt Hook In/Hook Out met een compacte energie/refrein-scan.
- Hook In en Hook Out blijven in DATABASE handmatig verplaatsbaar zoals andere cuepunten.
- Wanneer Hook In/Out handmatig verandert, wordt een eerder gerenderde hook-MP3 ongeldig gemaakt zodat geen oude clip kan blijven circuleren.
- Database-overzicht toont Hook In, Hook Out en hook-MP3-status.
- `Auto Hook + MP3` werkt op de actuele selectie.
- `Hooks voor map` kan een volledige bibliotheekmap voorbereiden.

## Bulk Editor
- Nieuwe knop `Auto hooks + MP3 exporteren` voor alle geselecteerde songs.
- Max. hookduur kan in de Bulk Editor op 1–10 seconden worden ingesteld.
- De actie bepaalt Hook In/Out, schrijft die naar de mAirList-MMD en rendert de losse MP3-hook.

## mAirList
- Originele songs krijgen `HookIn` en `HookOut` als CueData in de companion MMD.
- Voor hitlijst-overzichten gebruikt Rotation One bewust fysiek gerenderde MP3-hookclips in `<exportroot>\hooks`.
- In TPI worden die clips als `F` (File) met itemtype `Jingle` geëxporteerd.
- In de exacte MLP worden dezelfde clips als File-playlistitems opgenomen.
- Hierdoor is voor het daadwerkelijke hookoverzicht geen mAirList Automatic Hook Container nodig; de 10-secondenfragmenten zijn al vooraf door Rotation One gerenderd.

## Templates
- Het nieuwe uurtemplate-element `Hookoverzicht` is daadwerkelijk planbaar en gebruikt de hookinstellingen van de gekozen lijsteditie.

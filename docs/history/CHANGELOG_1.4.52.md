# Rotation One 1.4.52 – Tune Pair & Safe mAirList Publish

## Tune of the Week
- De Tune of the Week-jingle en de Tune-song worden als één ondeelbaar paar behandeld.
- Een Advertising/Regional/technisch item met exact dezelfde kloktijd wordt vóór de Tune-jingle gesorteerd, nooit tussen jingle en song.
- Als de Tune al als gewone song gekozen was en er fysiek geen ruimte voor de jingle vóór de song is, maakt Rotation One waar mogelijk ruimte door de Tune en aansluitende vrije items met de jingledduur op te schuiven.
- Niet-vergrendelde gewone imaging die toch in het Tune-paarvenster terechtkomt wordt verwijderd.
- De normale station-jingleplanning blijft de Tune overslaan.

## mAirList-publicatie
- Canonieke uurfiles `yyyymmddhh.tpi` en `yyyymmddhh.mlp` worden atomair vervangen: eerst volledig naar `.tmp`, dan één move/replace.
- Ook de TPI-diagnoseregel zit vóór publicatie in de tijdelijke file; de live TPI wordt niet meer achteraf geappend.
- Per uur wordt `yyyymmddhh.rotationone.json` geschreven met de planning-fingerprint van de laatst gepubliceerde playlistversie.
- Per dag wordt `yyyymmdd.rotationone.json` geschreven met dezelfde informatie voor de volledige dag.
- De bestandsnamen blijven stabiel. Een nieuwe Rotation One-versie overschrijft dus dezelfde toekomstige uurfiles in plaats van nieuwe bestandsnamen te maken.

## Behouden
- Complete Project Save/backups uit 1.4.51.
- Maximum Period Planning-optimalisaties uit 1.4.49/1.4.50.
- Direct Cue/marker-, MMD-, collaboration- en overige planningsfuncties.

# Rotation One 1.5.13

- Server Console: JSON save-fout opgelost door expliciete DefaultJsonTypeInfoResolver.
- Server Console: mappenconfiguratie volledig herwerkt en duidelijk opgesplitst.
- Duidelijk onderscheid tussen:
  1. fysieke audiomappen op de server;
  2. toegestane locatie van het .mldb-bestand (geen muziekselectie);
  3. algemene/bronmappen uit mAirList/Rotation One -> fysieke servermappen;
  4. fysieke servermappen -> paden die Playout One moet zien.
- Padmapping kopieert geen bestanden, maar vertaalt alleen paden.

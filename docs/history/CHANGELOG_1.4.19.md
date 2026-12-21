# Rotation One 1.4.19 – Native mAirList Advertising Containers

- Advertising-items uit een Rotation One playlist worden niet meer als gewone Dummy opgenomen in de exacte `.mlp` export. De MLP gebruikt nu `Class="AdContainer"` met `AdSlot`, `AdBlock`, `Type=Advertising` en een lege interne playlist.
- Voor ieder geëxporteerd uur wordt daarnaast automatisch een aparte mAirList Advertising-bron gemaakt in:
  `export\<station>\advertising\yyyymmddhh.tpi`.
- Die advertising-TPI bevat alleen de Rotation One advertising-bloknummers (`B` records). Zo kan mAirList Advertising Setup de blokken als echte Advertising Containers aanmaken en later via Update Advertising vullen.
- De gewone muziek-TPI blijft ongewijzigd werken voor de Mini Scheduler; songs, jingles en muziekblokgrenzen blijven dezelfde workflow gebruiken.
- De 1.4.18 periodegoedkeuring, periode-export, playlist persistence en exacte Mix Editor MLP-export blijven behouden.

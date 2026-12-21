# Rotation One 1.4.16

## Gedeelde exportmap voor extra songs
- Extra audiobestanden die via **Meerdere songs toevoegen** worden geïmporteerd, worden automatisch gekopieerd naar `<exportmap>\songs`.
- Deze map is gedeeld door alle stations. Er worden dus geen aparte Versuz/OLD/Club FM-kopieën van dezelfde lokale song gemaakt.
- Het Rotation One-songrecord verwijst na import naar de gedeelde kopie, zodat de referentie stabiel blijft als het oorspronkelijke bestand later wordt verplaatst.
- Ook audio die vanuit de hitlijsteditor lokaal wordt toegevoegd, wordt in dezelfde gedeelde `songs`-map geplaatst.
- Bij TPI-export controleert Rotation One lokale/negatieve song-ID's opnieuw. Staat de audio nog niet in de gedeelde songs-map, dan wordt ze daar alsnog veilig geplaatst.
- TPI gebruikt voor mAirListDB-items nog altijd het interne mAirList-ID (`I`). Alleen Rotation One-eigen songs zonder mAirList-ID worden als bestand (`F`) geëxporteerd.
- De standaard exportroot voor nieuwe/lege configuraties is `C:\RotationOne\export`.

## Mappenstructuur
```text
C:\RotationOne\export\
  songs\                 # één gedeelde map voor extra Rotation One-audio
  Versuz\                # alleen station-specifieke playlists/exportbestanden
  OLD\
  Club_FM\
```

## Stabiliteit
- Audiokopiëren bij multi-import gebeurt op de achtergrond samen met waveform/AutoCue-analyse, zodat de database-UI responsief blijft.
- Bij een bestandsnaamconflict wordt een volgnummer toegevoegd; een bestaande kopie met dezelfde naam en bestandsgrootte wordt hergebruikt.

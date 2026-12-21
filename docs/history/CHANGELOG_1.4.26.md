# Rotation One 1.4.26 – Deferred Advertising, Jingle Layers & Pub Imaging

- Nieuwe playlists vullen Advertising-elementen nooit meer automatisch vanuit eerder ingelezen TPI-data. Er wordt eerst uitsluitend een lege, genummerde Advertising-placeholder gepland.
- Advertising kan per huidige dag of volledige gekozen periode uit bestaande playlists worden verwijderd. Muziek/jingles blijven staan; de TPI-cache blijft bewaard en de placeholders worden teruggezet.
- Advertenties worden pas achteraf toegevoegd via **Advertenties inlezen + playlists bijwerken**. B1 blijft strikt gekoppeld aan Advertising blok 1, B2 aan blok 2, enz.
- Jingleplanning ondersteunt meerdere overlappende daypartprofielen in hetzelfde uur. Een algemene laag (`Alle`) en een programma-/uurtemplate-specifieke laag kunnen tegelijk actief zijn.
- Gewone stationjingles worden nooit direct na een Advertising-blok geplaatst. De expliciete Tune of the Week-jingle blijft de uitzondering.
- Per station kan een Pub In en Pub Out rechtstreeks uit de Rotation One/mAirList-database worden gekozen. Ze worden als vergrendelde imaging rond ieder ingelezen advertentieblok geplaatst en mee opgeslagen/geëxporteerd.
- Pub In/Out, jingleprogrammafilter, advertentie-TPI-map en de ingevoegde/lege Advertising-status blijven in het `.vmp`-project bewaard.

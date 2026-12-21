# Rotation One 1.5.23 — Large remote project save hotfix

## Opgelost
- `/api/project/upload` gebruikt nu `MaxUploadBytes` uit `serverconfig.json`; de verborgen 256 MB-limiet is verwijderd.
- Grote projectuploads worden begrensd naar disk gestreamd en krijgen HTTP 413 met een duidelijke melding als de ingestelde limiet wordt overschreden.
- Servervalidatie leest JSON rechtstreeks van de tijdelijke FileStream in plaats van eerst het hele bestand met `ReadAllTextAsync` naar een tweede string te kopiëren.
- De WPF-client serialiseert grote `.vmp`-projecten rechtstreeks naar het tijdelijke bestand in plaats van eerst één enorme JSON-string in RAM te bouwen.
- Remote saves doen geen tweede volledige lokale JSON-parse meer; RotationOne.Server valideert vóór commit.
- Lokale projectmodus behoudt een inhoudelijke round-tripcontrole, nu via een FileStream.
- Remote upload controleert vooraf de door de server gemelde `MaxUploadBytes`.
- Een echte `HttpRequestException`/I/O reset tijdens upload krijgt één veilige retry met een volledig nieuwe request en FileStream.
- Bij een tweede netwerkfout blijft de lokale cache behouden en krijgt de gebruiker een duidelijke melding.
- Grote uploads gebruiken `Expect: 100-continue`, zodat de server lock/revision/limietproblemen kan weigeren vóór het volledige bestand is verstuurd.

## Belangrijk voor deployment
Deze hotfix vereist **zowel de 1.5.23 client als RotationOne.Server 1.5.23**. Alleen de client vervangen lost de oude server-side 256 MB-limiet niet op.

Standaard blijft `MaxUploadBytes` 2 GiB (2147483648 bytes).

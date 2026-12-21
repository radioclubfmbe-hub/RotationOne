# Rotation One 1.4.94 – Weekly Chart Date Range

## Wekelijkse hitlijst: Geldig vanaf / tot en met

- De enkele `Uitzenddatum` is uitgebreid naar een inclusieve geldigheidsperiode:
  - **Geldig vanaf / eerste uitzending**
  - **Geldig tot en met**
- Een editie mag over een ISO-weekgrens lopen. Voorbeeld: **zaterdag 15/08/2026 t.e.m. woensdag 19/08/2026**.
- Uurtemplates met lijstposities gebruiken binnen die periode automatisch exact dezelfde Top 50-editie, ook op de woensdag in de volgende ISO-week.
- `ResolveListEdition` kiest eerst een expliciete datumrange. Alleen oude projecten zonder einddatum blijven de vroegere ISO-weeklogica gebruiken.
- Bij `Nieuwe lijst instellen`, week vooruit/achteruit en kopiëren naar de volgende week blijft de lengte van de geldigheidsperiode behouden.
- De generieke `Lijst plannen over periode`-datums worden automatisch gelijkgezet met de ingestelde geldigheidsperiode.
- `Ververs geplande week` heet nu **Ververs actieve periode** en beperkt het verversen tot de gekozen Van/Tot-datums.
- Bestaande projecten blijven compatibel: lijsten zonder `BroadcastEndDate` blijven per ISO-week resolven totdat je ze opnieuw met een expliciete einddatum opslaat.

## Behouden uit 1.4.93

- Turbo Week Planning / high-performance bulkplanning.
- Gedeeltelijke dagherplanning.
- Automatische foutreparatie en periodeherstel.
- Beschermd `TOTW-jingle → TOTW-song`-paar.

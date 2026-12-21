# Rotation One 1.4.70 – Station Rules + Hour Blocks + Audit

## Regels zijn nu echt aan stations gekoppeld

- `SchedulerRule` en regelgroepen bewaren voortaan de echte `Station.Id`.
- De stationsnaam blijft alleen als leesbare fallback bestaan; een naamswijziging verbreekt de regelkoppeling niet meer.
- Oude stationregels op basis van een stationsnaam worden bij het laden automatisch naar een echte Station.Id gemigreerd.
- Station-specifieke regels krijgen binnen hetzelfde regeltype extra specificiteit en kunnen zo globale basisregels gericht overschrijven.

## Regelsboom per station

- Nieuwe filter **Toon regels voor** met:
  - alle regels;
  - globaal / alle stations;
  - ieder echt station uit `Stations`.
- De boom toont een aparte sectie **Globaal / alle stations** en aparte stationsecties.
- Globale regels blijven zichtbaar wanneer je een station selecteert, omdat ze door dat station worden geërfd.

## Regelgroepen met dagen en uren

- Iedere regelgroep heeft nu een eigen context:
  - station;
  - dagen (`Ma,Di,Wo,Do,Vr,Za,Zo`);
  - Van-uur;
  - Tot-uur.
- Knop **Uurblok** maakt snel een tijdgroep aan (standaard werkdagen 06–10).
- **Context toepassen** zet de echte station-ID en het tijdvenster op alle regels in de geselecteerde groep.
- De groepsnaam is nu rechtstreeks bewerkbaar.
- Oude groepen zoals `Werkdagen 06–10` worden waar mogelijk automatisch als 06–10 / maandag-vrijdag gemigreerd.

## Kopiëren en dupliceren

- Regelgroep dupliceren binnen dezelfde context.
- **Kopieer → station** maakt een onafhankelijke kopie voor een ander station.
- Een gedupliceerd station krijgt automatisch een onafhankelijke kopie van zijn stationregels.
- Bij **Nieuw station** kan Rotation One de regels van het eerder geselecteerde station meteen kopiëren.
- Elk nieuw/ingelezen station krijgt automatisch minstens een eigen lege groep `Altijd actief`.

## Station verwijderen / hernoemen

- Hernoemen houdt de Station.Id gelijk, dus de regels blijven gekoppeld.
- Bij verwijderen toont Rotation One hoeveel stationregels gekoppeld zijn en kun je kiezen:
  - regels mee verwijderen;
  - regels globaal maken;
  - annuleren.


## Extra bediening en veiligheid

- Als **Alle regels** zichtbaar is en je klikt rechtstreeks op een `📻 Station`-sectie, maken **Groep toevoegen** en **Uurblok** nu automatisch een groep voor precies dat echte station.
- Nieuwe lokale stations krijgen automatisch een unieke voorlopige naam (`Nieuw station`, `Nieuw station 2`, ...), zodat twee nog niet hernoemde stations nooit door elkaar gehaald worden.
- Ook wanneer een stationsnaam via **Alles opslaan** wordt gewijzigd, worden de leesbare stationslabels van gekoppelde regels meteen bijgewerkt; de koppeling zelf blijft sowieso op `Station.Id`.

## Effectieve regels en regelaudit

Nieuw diagnoseblok rechts in `RULES & SEPARATION`:

- kies station, datum en tijd;
- **Effectieve regels** toont wat de planner in die context werkelijk activeert;
- bij een geselecteerde databasesong worden ook harde blokkeringen voor die song uitgelegd;
- iedere actieve regel toont station, regelgroep, dagen/uren, scope en prioriteit;
- **Audit geplande dag** controleert de reeds geplande uren opnieuw met de echte rules engine en telt harde overtredingen per uur.

Bij het openen van het venster draait daarnaast een kleine interne regressietest voor station-ID en tijdvensters.

## Bestaande functies behouden

- Virtuele databasefolders en hitlijstweekfolders uit 1.4.69 blijven behouden.
- Hook library, hook-MMD, Start Next, ASCII-safe exportpaden, hookcache en fades blijven behouden.
- Bestaande regeltypes, hard/breekbaar/optimum gedrag en plannerselectie blijven behouden.

## Versie

- Applicatie-, file- en assemblyversion: **1.4.70**.
- Project-saveformat en exportmanifest: **1.4.70**.

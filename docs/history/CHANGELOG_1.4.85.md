# Rotation One 1.4.85 – Rules UX + Betrouwbare Regelaudit

## Regels bewerken zonder interne Value-kolommen
- De zichtbare Rules-grid toont nu `Instelling` in menselijke vorm (bv. `2 uur`, `48 uur`, `max 5/uur`).
- De technische kolommen `Qualifier`, `Value` en `SecondaryValue` zijn niet meer zichtbaar voor de gebruiker.
- Dubbelklik op een regel of gebruik **Regel bewerken** voor een type-afhankelijke editor.
- Tijdregels kunnen in minuten/uren/dagen worden ingevoerd; Rotation One converteert intern automatisch.
- Alleen regeltypes die echt een tweede waarde nodig hebben tonen een tweede invoerveld.
- Metadata/kenmerkvelden verschijnen alleen wanneer dat regeltype ze gebruikt.
- De editor waarschuwt voor onlogische scopes, ontbrekende doelen en niet-geïmplementeerde regeltypes.

## Regelaudit herbouwd
- **Effectieve regels** toont voortaan alle relevante regels voor het gekozen station.
- Map/categorie/song-regels verdwijnen niet meer wanneer geen song is geselecteerd: ze worden als `CONDITIONEEL PER SONG` getoond.
- Statussen: ACTIEF, CONDITIONEEL, BUITEN DAG/UUR, ITEMTYPE, SCOPE MATCHT NIET, OVERSCHREVEN, UIT en NIET GEÏMPLEMENTEERD.
- `Test geselecteerde regel` legt voor één regel uit waarom hij wel/niet actief is en welke specifiekere regel eventueel wint.
- Niet-geïmplementeerde catalogusregels worden niet meer ten onrechte als werkelijk uitgevoerd voorgesteld.

## Dag-audit betrouwbaarder
- De dag-audit gebruikt dezelfde concrete blokkeringstekst als de kandidaatcontrole.
- Per uur wordt getoond hoeveel songs én hoeveel concrete regelconflicten zijn gevonden.
- Voorbeelden met song, tijd en regelreden worden direct in de audit getoond.
- Bug opgelost waarbij title-history zonder `x.When < when` toekomstige records als conflict kon interpreteren.
- `PassesHardRules` gebruikt nu de reeds berekende active-rules snapshot wanneer die beschikbaar is.

## Subgroepen verduidelijkt
- Knop heet nu **Subgroep toevoegen**.
- Tooltip legt uit dat een subgroep optioneel is: bedoeld om een kleinere/specifiekere set onder een hoofdgroep te organiseren.
- Bij aanmaak erft de subgroep station, dagen en uren van de hoofdgroep.

## Glijdend dag-offsetvenster nu echt uitgevoerd
- De zichtbare regel **Glijdend dag-offsetvenster** was voordien wel configureerbaar maar had geen echte planner-case.
- 1.4.85 voert hem nu uit: een song mag op de volgende kalenderdag niet opnieuw binnen het ingestelde aantal uren rond het kloktijdstip van gisteren vallen.
- Werkt als harde blokkering bij Onbreekbaar en als scorestraf bij breekbare/optimum modus.

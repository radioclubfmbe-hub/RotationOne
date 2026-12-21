# Rotation One 1.4.34 – Audio Locator

- Nieuwe knop **Song localiseren…** in Database > Afgemix / cuepunten.
- Een ontbrekend audiobestand kan rechtstreeks aan de geselecteerde song worden gekoppeld via Windows bestandskeuze.
- Handmatige audiolocatie wordt apart bewaard van het originele mAirList-pad en blijft behouden bij **Database herladen**.
- Afspelen, waveform, dubbelklik-preview, cuepunten, AutoCue, Mix-preview en lokale export gebruiken dezelfde centrale audio-resolver.
- `LocalFileName` blijft de automatische/lokale cache; `ManualLocalFileName` is een expliciete gebruikersoverride.
- Padvertalingen overschrijven een geldige handmatige lokalisatie niet meer.
- Foutmelding bij ontbrekende audio verwijst nu rechtstreeks naar **Song localiseren…**.

Bestaande projecten blijven compatibel: het nieuwe veld is optioneel en is leeg bij oudere projecten.

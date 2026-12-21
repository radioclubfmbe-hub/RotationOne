# Rotation One 1.4.92 — Partial Day Replanning

## Nieuw: enkele uren van één dag verwijderen en opnieuw plannen

In **Playlists → Dag en uren** staat nu een uitklapbaar blok **Enkele uren herplannen**.

- Kies **Van uur** en **Tot en met uur**.
- De selectie geldt voor de huidige werkdatum bovenaan.
- Het einduur is inclusief. `13:00 t.e.m. 16:00` betekent uurblokken 13, 14, 15 en 16.
- **Verwijder geselecteerde uren** wist alleen playlistitems uit die uurblokken.
- Uren buiten de selectie blijven exact behouden.
- Uurtemplates, muziektemplatekoppelingen en de dagstructuur blijven bestaan.
- **Plan geselecteerde uren** plant uitsluitend die selectie opnieuw.
- Replanning gebruikt de actuele rules-engine, playlistvarianten, auto-repair, hooks, Advertising/Regional, TOTH, jingles en Protected TOTW.
- Eventuele wijzigingen aan het rooster/templatekoppelingen sinds het verwijderen worden voor de gekozen uren opnieuw ingelezen vóór de herplanning.
- De bestaande geplande uren vóór de selectie blijven normale historie/context voor de rules-engine.
- Na planning wordt de dagcache bijgewerkt zonder de overige uren te vervangen.
- Annuleren tijdens een deelplanning herstelt de laatste volledig afgewerkte variant of, als die er nog niet was, de oorspronkelijke selectie.

### Voorbeeld

1. Werkdatum: `15/08/2026`.
2. Kies `13:00` t.e.m. `16:00`.
3. Klik **Verwijder geselecteerde uren**.
4. Pas regels/templates aan.
5. Kies `13:00` t.e.m. `14:00`.
6. Klik **Plan geselecteerde uren**.
7. Alleen 13:00 en 14:00 worden opnieuw gepland; 15:00 en 16:00 blijven leeg en alle andere uren blijven onaangeroerd.

## Behouden uit 1.4.91

- Automatisch herstellen van muziekblok-FOUT-posities zodra een geldige kandidaat bestaat.
- Negatieve score blokkeert een geldige kandidaat niet.
- Fouten opnieuw plannen voor een volledige periode.
- Niet ingevulde muziekposities / kandidaatenaudit.
- Bewerkbare regeltypes.
- Protected TOTW: de Tune of the Week-jingle blijft direct vóór de echte Tune of the Week-song zonder Advertising, andere jingle, TOTH of command ertussen.

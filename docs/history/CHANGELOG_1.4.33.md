# Rotation One 1.4.33 – Weekly List Library

## LIJSTEN: rechtstreeks koppelen vanuit de bibliotheek
- Het tabblad **LIJSTEN** gebruikt nu dezelfde mapstructuur en dezelfde Rotation One-bibliotheek als **DATABASE**.
- mAirList-items en extra songs die alleen in Rotation One bestaan staan bewust in één browser.
- Selecteer een lijstpositie en dubbelklik op een song uit een map om onmiddellijk te koppelen.
- Drag & drop van een bibliotheeksong op een hitlijstpositie wordt ondersteund.
- De oude brede/fuzzy zoekfunctie blijft beschikbaar als fallback in **Zoek ruimer**.
- Kandidaatzoeken is gedebounced en gebruikt een token-/exacte zoekindex om grote bibliotheken sneller te doorzoeken.
- Excel-koppeling bouwt één zoekindex per import in plaats van voor elke regel de volledige bibliotheek volledig fuzzy te scannen.

## Hitlijstkoppelingen niet langer afhankelijk van technische IDs
- `SongId` blijft alleen bestaan als runtime-/compatibiliteitshint.
- Nieuwe en gemigreerde hitlijstkoppelingen bewaren stabiele kenmerken: artiest, titel, bestandspad, lokaal bestandspad, ISRC, Spotify-ID en mapcontext.
- Resolutie gebeurt eerst op bestand/ISRC/Spotify en daarna op een unieke artiest+titel-match.
- Oude 1.4.32-projecten worden bij openen automatisch gemigreerd zolang de eerder gekoppelde song nog in de projectcache aanwezig is.
- Technische mAirList-ID's en negatieve Local-ID's mogen daardoor wijzigen zonder dat dit op zichzelf de Versuz 50-koppeling verbreekt.

## Database herladen zonder Rotation One-extra songs te verliezen
- **Database herladen** vervangt alleen de mAirList-bronlaag.
- Songs met een negatieve Rotation One-ID en lokale mappen blijven behouden en worden opnieuw met de verse mAirList-bibliotheek samengevoegd.
- Voor het herladen worden oude hitlijstlinks eerst naar stabiele kenmerken gemigreerd; na het herladen worden ze opnieuw herkend.
- De afrondmelding toont hoeveel Rotation One-extra songs behouden zijn en hoeveel lijstlinks herkend of nog te controleren zijn.

## Wekelijkse hitlijst in geplande playlists
- De bestaande `Lijstpositie`-uurtemplate blijft per playlistdatum exact de juiste ISO-weekeditie kiezen.
- Nieuwe actie **Ververs geplande week** in LIJSTEN vervangt alleen de lijstposities van de gekozen hitlijst in reeds geplande playlists van die ISO-week.
- Playlist-contextmenu's hebben nu ook **Alle lijstposities van deze week opnieuw inladen**.
- Reclame, jingles, TOTH, nieuws, DJ-tekst en andere playlistitems worden daarbij niet opnieuw gepland.
- Directe hitlijstplanning weigert nu een weekeditie zolang één of meer posities nog geen oplosbare bibliotheekkoppeling hebben.
- Direct geplande hitlijstsongs bewaren nu ook de **lijstfamilie** (`Versuz 50`) in plaats van de technische editienaam, zodat weekverversing ook daar correct blijft werken.
- Nummerjingles worden expliciet gemarkeerd en worden bij **Ververs geplande week** nooit per ongeluk door een muzieksong vervangen.
- Export van een hitlijstpositie resolveert opnieuw via de actuele weekeditie en stabiele songlink; het technische playlist-ID is alleen nog fallback. Een opgeslagen audiopad blijft als extra exportvangnet aanwezig.

## Compatibiliteit
- Bestaande `.vmp`-projecten blijven laden. De nieuwe stabiele linkvelden worden automatisch mee opgeslagen via de bestaande ranked-list serialisatie.
- mAirList/TPI-export blijft de actuele technische mAirList-ID gebruiken voor echte mAirList-items en een bestandspad voor Rotation One-only audio.

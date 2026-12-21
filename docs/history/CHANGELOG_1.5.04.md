# Rotation One 1.5.04 — Shows & externe items

## Nieuwe centrale Show/External Library
- Nieuw tabblad **Templates > Shows & externe items**.
- Beheer dynamisch **Nieuws**, **Opgenomen shows** en algemene **Externe audio** als eigen profielen.
- Elk profiel heeft een blijvende GUID. Uurtemplates blijven daardoor gekoppeld wanneer een profiel wordt hernoemd.
- Profielen kunnen globaal of per station worden ingesteld.

## Nieuws extern
- Nieuw uurtemplate-element **Nieuws extern** naast het bestaande legacy-item **Nieuws (vast item)**.
- Bronmap en bestandsnaam/patroon instelbaar.
- Optioneel het nieuwste passende audiobestand gebruiken.
- Verwachte, minimale en maximale duur instelbaar.
- Freshnesscontrole voorkomt dat oud nieuws als READY wordt beschouwd.
- Maximaal toegestane leeftijd in minuten instelbaar.
- Toekomstige playlists mogen al worden gemaakt vóór het nieuwsbestand bestaat.
- Bij toekomstige dagen reserveert Rotation One de ingestelde nieuwsduur en laat Playout One de actuele editie vlak voor uitzending resolven.
- Hard timing met minuut **0** betekent nu voor externe items expliciet `xx:00`.
- Fallback: normale muziek, reservebestand, overslaan of wachten op bron.

## Opgenomen shows / DJ-rotatie
- Nieuw uurtemplate-element **Opgenomen show**.
- Per weekdag: aan/uit, startuur, startminuut en doelduur.
- Per weekdag een DJ-rotatielijst, bv. `Jonas, Sophie, Kevin`.
- De DJ schuift automatisch per week door vanaf een instelbare ankerweek.
- Centrale DJ-bibliotheek met naam, RDS-naam en optionele mapnaam.
- Bestandsnamen ondersteunen tokens zoals `{date}`, `{week}`, `{dj}`, `{djfolder}` en `{show}`.
- De showplanning in het profiel is leidend: een showelement verschijnt alleen op de ingeschakelde dag en in het ingestelde uur.
- Afleveringen mogen later geleverd worden; Rotation One reserveert ondertussen de ingestelde slotduur.
- Duurcontrole en reservebestand-fallback zijn ingebouwd.

## Klaar-voor-uitzending overzicht
- Het rechterpaneel controleert de komende 7 dagen.
- Statussen zoals `READY`, `WORDT VERWACHT`, `MISSING`, `STALE`, `DUUR TE KORT`, `DUUR TE LANG` en `READY FALLBACK` zijn zichtbaar.
- Bron kan handmatig worden getest vanuit het profiel.

## Uurtemplates en planner
- Nieuwe templateknoppen: **Nieuws extern**, **Opgenomen show** en **Extern audio**.
- Het oude vaste nieuwsitem blijft beschikbaar als **Nieuws (vast item)** voor backwards compatibility.
- Externe items worden niet als songs behandeld en gaan niet door artiest-/trackrotatieregels.
- Een werkelijk aanwezig extern audiobestand gebruikt zijn gemeten duur; een nog te leveren bron gebruikt de reserveringsduur.
- Wijzigingen in het externe profiel worden ook meegenomen door de algemene project-save en vóór een nieuwe planning.

## Playout One contract
- Elke externe playlistpositie krijgt een compacte `ROEXTERNAL1` metadataregel in de TPI.
- Per uur-TPI wordt daarnaast een sibling `<naam>.roexternal.json` manifest geschreven wanneer externe items aanwezig zijn.
- Het manifest bevat profiel-ID, bronmap, patroon, DJ, RDS, freshness, preload, polling, fallback en verwachte duur.
- Dit maakt het mogelijk dat Playout One vlak voor uitzending opnieuw resolveert zonder dat Rotation One een toekomstige MP3 al moet kennen.
- De Rotation One-kant van het contract is in 1.5.04 aanwezig. De daadwerkelijke Playout One parser/resolver moet in de Playout One-code worden gekoppeld zodra die projectsource in dezelfde buildstap beschikbaar is.

## Bestaande functies behouden
- Project & opslag uit 1.5.03.
- Isolated Hook Worker uit 1.5.02.
- Hook Stability & Resume uit 1.5.01.
- BASS Stable Fast Audio uit 1.5.00.

# Rotation One 1.4.18 – Period Approval, Exact Mix Export & mAirList Advertising Blocks

## Goedkeuring per periode

- In **Versies & Goedkeuring** kan nu een volledige periode in één handeling worden vastgelegd en definitief goedgekeurd.
- De planningsperiode kan rechtstreeks worden overgenomen.
- Voor iedere geplande dag wordt een eigen goedgekeurde snapshot gemaakt; dagen zonder planning worden overgeslagen.
- De goedkeuringsvingerafdruk bevat nu ook de actuele cue-/mixmarkers. Een wijziging aan playlist, timing of Mix Editor-punten na goedkeuring maakt die dag opnieuw niet-goedgekeurd voor export.
- Versies bewaren naast de playlist-overrides ook een snapshot van de cue markers die op het moment van goedkeuren actief waren.

## Exacte Mix Editor-export

- TPI blijft het standaardbestand voor de mAirList Mini Scheduler, maar TPI ondersteunt technisch geen Cue In, Ramp, Start Next, Fade Out of Cue Out.
- Daarom maakt Rotation One nu voor ieder uur ook `yyyymmddHH.mlp` en per muziekblok `yyyymmddHH_Bxx.mlp`.
- De MLP bevat mAirList `CueDataItem`-markers voor de actuele Rotation One cue-/mixpunten.
- Playlist-specifieke Mix Editor-overrides krijgen voorrang op generieke databasewaarden.
- Handmatig gewijzigde Start Next/Fade In/Fade Out-markers in de Mix Editor synchroniseren voortaan ook de playlist-overrides, zodat exact de hoorbare mix wordt geëxporteerd.
- Verplaatste songs en de daaruit voortkomende Start Next-posities worden eveneens meegenomen.
- Gain per playlistitem wordt in de MLP als `Amplification` geëxporteerd.

## Advertising correct voor mAirList

- Een Rotation One Advertising-placeholder wordt niet langer als `D`/Dummy-item in TPI gezet.
- De TPI gebruikt `B`-regels als grenzen tussen de externe muziekblokken.
- Het echte mAirList Advertising-item/AdContainer moet uit het mAirList Hour Template komen en daar aan het juiste advertisingblok gekoppeld zijn.
- Hierdoor verschijnt bij correct ingestelde mAirList-templates een echt Advertising-blok in plaats van de rode dummy `Advertising block 1`.
- Exacte MLP-export laat advertising eveneens door het mAirList Hour Template beheren; per-blok MLP-bestanden bevatten alleen de muziek/imaging tussen de reclameblokken.

## Bestaande exportstructuur behouden

- Elk uur blijft apart beschikbaar als `yyyymmddHH.tpi`.
- Per station blijft een aparte exportmap bestaan.
- `export\\songs` blijft één gedeelde map voor extra audio die rechtstreeks in Rotation One is geïmporteerd.
- Dag- en periode-export blijven beschikbaar.

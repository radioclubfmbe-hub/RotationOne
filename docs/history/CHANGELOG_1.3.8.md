# Rotation One 1.3.8 — mAirList TPI Export

- Officiële tabgescheiden UTF-8 TPI-export toegevoegd.
- Dagbestand volgens `yyyymmdd.tpi` en aparte uurbestanden volgens `yyyymmddhh.tpi`.
- Database-items worden eerst via het interne mAirListDB-item-ID (`I`) geëxporteerd.
- Veilige fallback naar volledig audiobestand (`F`) met titel, artiest en itemtype.
- Ontbrekende items worden als zichtbare dummy geëxporteerd en in het rapport gemeld.
- Timingmapping voor normal, hard, soft, backtimed en excluded from backtiming.
- Reclame-items maken een TPI-blokgrens en herkenbare dummy-placeholder.
- Automatisch validatierapport met ontbrekende bestanden, relatieve paden en niet-gekoppelde items.
- Bestaande MLP- en M3U8-export behouden als fallback.
- Exportinterface herschreven met concrete importstappen voor mAirListDB.

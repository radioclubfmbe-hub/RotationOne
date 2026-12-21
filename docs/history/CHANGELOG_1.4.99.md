# Rotation One 1.4.99 – BASS Fast Path

## Performance
- Database-audition opent audio zonder `BASS_STREAM_PRESCAN`; nieuwe songs starten daardoor veel sneller.
- Mix Editor opent alle realtime BASS-bronnen zonder volledige prescan per audiolaag.
- BASS playbackbuffer verlaagd van 180 ms naar 100 ms.
- BASS updateperiode verlaagd van 20 ms naar 10 ms.
- Database-detailreactie versneld van 180 ms naar 90 ms.
- Losse databasevensters verversen hun afspeelpositie sneller (120 ms).
- Auto Hook gebruikt geen redundante volledige BASS-prescan meer vóór BASS_FX-beatanalyse.

## Controleerbaar
- Database-audition toont open- en starttijd in milliseconden.
- Mix Editor toont de effectieve BASSmix-starttijd in milliseconden.
- BASS-diagnose toont buffer, updateperiode en dat interactieve PRESCAN uit staat.

## Veiligheid
- NAudio/WPF-fallbacks blijven behouden.
- Planner, regels, playlistdata, MMD-export en offline hook-rendering zijn niet gewijzigd.

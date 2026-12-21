# Rotation One 1.5.00 — BASS Stable Fast Audio

- BASS playbackbuffer verhoogd van 100 ms naar 350 ms om incidentele haperingen/underruns te voorkomen.
- Updateperiode van 10 ms naar 20 ms: nog steeds direct, met minder update-overhead.
- Twee BASS update-threads voor stabielere gelijktijdige playback/mixing.
- BASS_ASYNCFILE ingeschakeld voor database-audition en Mix Editor-bronnen, zodat file-I/O parallel met decoding gebeurt.
- De snelle 1.4.99-aanpak zonder volledige interactieve PRESCAN blijft behouden.
- Database-audition telt BASS stalls/bufferherstel en toont dit in status/diagnose.
- Planner, regels, exports en playlistlogica zijn niet gewijzigd.

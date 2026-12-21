# Versuz Music Planner 0.6.21

- Herstelt WPF cross-thread crash tijdens parallel plannen.
- De geselecteerde stationsnaam wordt vóór de parallelle kandidaatberekening vastgelegd.
- Workerthreads lezen niet langer rechtstreeks uit StationBox of andere UI-controls.
- Zowel normale kandidaatselectie als verkorte-songselectie gebruikt dezelfde veilige stationscontext.

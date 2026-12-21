# Rotation One 1.5.05 – Server/Client via IP

Gebaseerd op v1.5.04 SHOWS / NEWS / EXTERNAL ITEMS.

## Nieuw
- Nieuw ASP.NET Core project `RotationOne.Server` op standaard TCP 5090.
- WPF login ondersteunt serveradres + verbindingstest + remote authentication.
- Centraal `.vmp` downloaden/uploaden met SHA-256 revision guard.
- Centrale edit lock + 30s client heartbeat + automatische timeout.
- Server maakt bij iedere projectcommit automatisch een rolling/timestamp backup.
- Remote audio audition/cache voor database afspelen, playhead, waveform en AutoCue.
- Remote `.mldb` download naar lokale read-only clientcache.
- `AllowedAudioRoots` en `AllowedDatabaseRoots` beveiligen server file endpoints.
- Server user store met PBKDF2-SHA256 wachtwoordhashes.
- CMD's voor eerste setup, firewall, start, healthcheck, IP tonen, autostart en user toevoegen.
- Clienttool voor serveradres en cache wissen.
- Build/publish CMD voor client + server.

## Compatibiliteit
- Bestaande v1.5.04 `.vmp` blijft het projectformaat; saves worden als 1.5.05 gemarkeerd.
- Bestaande WPF planner/UI blijft behouden.

## Huidige architectuurgrens
- Plannerberekening zelf draait nog in de WPF-client; resultaten worden centraal gecommit.
- Directe Windows-mapexports vereisen voorlopig een vanaf de client bereikbaar pad of uitvoering op server-pc.

# Rotation One 1.5.11 – profielen, serverconsole, playoutpaden en webpoort

- API/clientpoort standaard 5500; aparte webpoort standaard 5501.
- Eerste bruikbare webomgeving op `http://server:5501` met login en serverstatus.
- API-routes en web-routes zijn op poortniveau gescheiden.
- Nieuw `RotationOne.ServerConsole.exe`: lokale Windows GUI op de server voor config, start/stop/herstart, API-test, webomgeving en firewall.
- Nieuwe lokale gebruikersprofielen per server + gebruiker + pc. Cache, vensterplaatsing en lokale audiovoorkeuren staan niet langer in het centrale project.
- Centrale projectcache gebruikt revision/hash: ongewijzigd project hoeft niet opnieuw via internet gedownload te worden.
- HTTP-compressie voor serverresponses.
- `ExportRoot` (fysieke servermap) is losgekoppeld van `PlayoutPathRoot` (pad dat in TPI/M3U komt).
- `PlayoutPathMappings` vertaalt server-audiopaden naar paden die een andere Playout One-pc kan bereiken (bv. UNC-share).
- Remote clientpaden worden nooit als playoutpad geëxporteerd.
- Server voegt `UploadAudioRoot` en `<ExportRoot>\songs` automatisch toe aan toegestane audioroots.
- Meegeleverde config gebruikt de gevraagde poort 5500 en project/opslagconfiguratie, plus webpoort 5501.

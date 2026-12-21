ROTATION ONE 1.5.42 — SOURCE UPDATE VANAF 1.5.41

Doel: uurcheckpointing, hervatten na crash/retry, behoud van alle cross-hour/cross-day planningregels en lagere geheugenpiek rond publish/finalize.

Deze SOURCE UPDATE bevat alleen gewijzigde/nieuwe bron- en releasebestanden. Bestaande serverconfig.json, projecten, muziek, databases, presets, licenties, wachtwoorden, API-keys en stationdata worden niet meegeleverd en mogen niet worden overschreven.

Aanbevolen:
1. Maak eerst een kopie van de 1.5.41 bronmap.
2. Kopieer de updatebestanden over de bronmap en kies vervangen.
3. Start CONTROLEER_BUILD_EERST.cmd.
4. Start daarna MAAK_RELEASE_SETUP.cmd op Windows met .NET 8 SDK + Inno Setup.
5. Installeer de gegenereerde UPDATE setup.

Playout One 0.11.21 blijft compatibel en is de aanbevolen companion.

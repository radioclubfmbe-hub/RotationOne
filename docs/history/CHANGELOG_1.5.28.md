# Rotation One 1.5.28 — Safe Restore op basis van 1.5.23

Deze release is opnieuw opgebouwd vanaf de door de gebruiker aangeleverde, werkende **Rotation One 1.5.23 Remote Save Hotfix**.

## Belangrijk
- Geen codebasis van 1.5.24–1.5.27 gebruikt voor de projectloader.
- De bewezen 1.5.23 `SaveModel`-mapping en laadvolgorde blijven behouden.
- Grote `.vmp`-bestanden worden rechtstreeks uit een `FileStream` gedeserialiseerd; geen volledige `ReadAllText`-kopie meer.
- Lokale save-validatie maakt geen tweede volledig projectmodel meer in RAM.
- Web station discovery leest alleen de lichte stationvelden; de bestaande playlist/editor-logica blijft 1.5.23-compatibel.
- De bestaande Playout One API/SignalR-contracten uit 1.5.23 zijn behouden.
- Remote projectupload blijft de 1.5.23 streaming hotfix met `MaxUploadBytes` gebruiken.

## Stabiliteitskeuze
De experimentele delta-projectsync uit latere builds is bewust niet opgenomen. Eerst moet desktop, web en Playout opnieuw stabiel zijn op dezelfde projectstructuur.

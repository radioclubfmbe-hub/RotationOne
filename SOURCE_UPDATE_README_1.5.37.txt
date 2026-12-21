ROTATION ONE 1.5.37 – SOURCE UPDATE
===================================

Deze update is bedoeld om over de bron van 1.5.36 te kopiëren.
Belangrijkste wijziging: meerdere Integration API-keys + beheer in RotationOne.ServerConsole.

Na kopiëren:
1. Bouw opnieuw met MAAK_SERVER_EXE.cmd of MAAK_BEIDE_EXE.cmd / MAAK_ALLE_EXE.cmd.
2. Vervang Server en Server Console met de nieuw gebouwde bestanden.
3. Start RotationOne.ServerConsole.
4. Open 'Integration API-sleutels beheren'.
5. Controleer/migreer de standaard key, voeg extra keys toe en sla op.
6. Herstart RotationOne.Server.

Bestaande IntegrationApiKey uit 1.5.36 blijft dezelfde secret en wordt automatisch 'Standaard / legacy'.

ROTATION ONE 1.5.40 – SOURCE UPDATE
===================================

Deze source-update bouwt rechtstreeks verder op 1.5.39.

Gewijzigde kernbestanden:
- RotationOne.Server/Program.cs
- RotationOne.Server/HubCatalogApi1540.cs (nieuw)
- RotationOne.Server/PlayoutIntegration1520.cs
- RotationOne.Server/RotationOne.Server.csproj
- RotationOne.ServerConsole/IntegrationApiKeyManagementWindow.xaml
- RotationOne.ServerConsole/IntegrationApiKeyManagementWindow.xaml.cs
- RotationOne.ServerConsole/RotationOne.ServerConsole.csproj
- RotationOne.csproj + zichtbare releaseversie/installer-versie

Bestaande configuratie, .vmp-projecten, muziek, databases, exportdata, licenties,
wachtwoorden, API-keys en stationdata worden niet door deze source-update verwijderd.

Na bouwen/installeren:
1. Open Rotation One Server Console.
2. Open Integration API-sleutels.
3. Maak bij voorkeur een aparte key: "VLACORA HUB".
4. Geef ReadStatus, ReadStations, ReadSchedules, ReadMusic en ReadCharts.
5. Zet WriteCharts alleen aan als VLACORA hitlijsten terug mag schrijven.
6. Herstart RotationOne.Server.
7. Test eerst /api/v1/health en /api/v1/stations.
8. Test daarna de nieuwe music/charts endpoints.

Voor een echte EXE-release gebruik je de bestaande build/release-scripts op een Windows-pc met .NET 8 SDK.

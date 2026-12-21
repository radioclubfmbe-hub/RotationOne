# Rotation One 1.5.06 – volledige server/client installatie + bestaande muziek migreren

Deze versie gebruikt dezelfde eenvoudige werkwijze als Playout One: één centrale `RotationOne.Server` draait op de server-pc en alle Rotation One-clients verbinden via IP-adres en poort.

## 1. Eerst bouwen

Pak de broncode uit op een Windows-pc met Visual Studio 2022 en de .NET 8 SDK.

Start:

`BUILD_AND_PUBLISH_ALL.cmd`

Na een succesvolle build verschijnen:

- `Publish\Client`
- `Publish\Server`

## 2. Server installeren

Kopieer `Publish\Server` bijvoorbeeld naar:

`C:\Rotation One Server`

Maak een centrale projectmap, bijvoorbeeld:

`C:\Rotation One\Data`

Kopieer je bestaande, werkende `.vmp` naar die map. Gebruik bij de eerste test een kopie van je productieproject.

Voorbeeld:

`C:\Rotation One\Data\VersuzRotationOne.vmp`

## 3. Eerste serverconfiguratie

Open als administrator:

`C:\Rotation One Server\Tools\SETUP_ROTATION_ONE_SERVER.cmd`

Aanbevolen antwoorden:

- Poort: `5090`
- Centrale `.vmp`: `C:\Rotation One\Data\VersuzRotationOne.vmp`
- mAirList-databasemap: de map waarin jouw `.mldb` staat
- Hoofdaudiomap: de map waarin muziek fysiek op de server staat, bijvoorbeeld `D:\Versuz Music`
- Oud/bronaudiopad: alleen invullen als het opgeslagen pad in Rotation One anders is, bijvoorbeeld `G:\Muziek`
- Overeenkomstig serverpad: bijvoorbeeld `D:\Versuz Music`

Het setupscript maakt de Windows Firewall-regel voor de ingestelde TCP-poort automatisch aan.

## 4. Controleer de servermappen

Start:

`Tools\CHECK_ROTATION_ONE_MEDIA_ROOTS.cmd`

Alle gebruikte server-audiomappen moeten als `OK` verschijnen.

Als een map als `FOUT` verschijnt, corrigeer het pad voordat je de Media Check uitvoert.

## 5. Server starten

Start:

`Tools\START_ROTATION_ONE_SERVER.cmd`

Controleer daarna:

`Tools\TEST_ROTATION_ONE_SERVER.cmd`

Zoek het IP-adres met:

`Tools\SHOW_ROTATION_ONE_SERVER_IP.cmd`

Voorbeeld serveradres:

`http://192.168.1.50:5090`

## 6. Client installeren

Kopieer `Publish\Client` naar iedere pc waarop je Rotation One wilt gebruiken.

Start `RotationOne.exe`.

Vink aan:

`Verbinden met Rotation One Server`

Vul bijvoorbeeld in:

`http://192.168.1.50:5090`

Eerste standaardlogin bij een nieuwe users.json:

- gebruiker: `admin`
- wachtwoord: `admin`

Wijzig dit wachtwoord na de eerste test.

## 7. Wat gebeurt er met je bestaande muziek?

Niets wordt gewist.

Rotation One 1.5.06 bewaart vier verschillende paden indien nodig:

- `FileName`: origineel bron-/mAirList-pad
- `LocalFileName`: automatisch vertaald lokaal clientpad
- `ManualLocalFileName`: handmatig lokaal gekozen bestand
- `ServerFileName`: nieuw centraal pad op RotationOne.Server

De Media Check schrijft alleen `ServerFileName` en serverstatus bij. Het originele bronpad blijft staan.

## 8. Volledige Media Check uitvoeren

Ga in Rotation One naar:

`SETTINGS` → `Server muziekopslag / Media Check…`

Bovenaan staan de toegestane server-audiomappen.

Voorbeeld:

`D:\Versuz Music`

Je kunt meerdere mappen gebruiken, één per regel.

### Padvertalingen

Voorbeeld:

- Oud/bronnenpad: `G:\Muziek`
- Serverpad: `D:\Versuz Music`

Een song met:

`G:\Muziek\Dance\Track.mp3`

wordt dan gecontroleerd als:

`D:\Versuz Music\Dance\Track.mp3`

Klik eerst op `Serverinstellingen opslaan`.

Klik daarna op:

`Controleer alle muziek`

Aanbevolen opties:

- `Bij ontbrekende paden ook op unieke bestandsnaam zoeken`: AAN
- `Gevonden serverpaden meteen aan songs koppelen`: AAN
- `Index vóór volledige Media Check vernieuwen`: AAN bij de eerste migratie

## 9. Betekenis van de resultaten

- `Exact`: het opgeslagen pad bestaat rechtstreeks op de server.
- `Mapped`: een ingestelde oud→nieuw-regel vond het bestand.
- `Recovered`: het oorspronkelijke pad werkte niet, maar exact één bestand met dezelfde bestandsnaam werd in de serverbibliotheek gevonden.
- `Ambiguous`: meerdere bestanden met dezelfde bestandsnaam bestaan. Rotation One koppelt niets automatisch.
- `Missing`: niets gevonden.

Na de eerste check zie je bijvoorbeeld:

`4.809/4.821 gevonden • exact 3.900 • vertaald 850 • automatisch teruggevonden 59 • dubbelzinnig 4 • ontbreekt 8`

## 10. Ontbrekende bestanden oplossen

Gebruik `Alleen ontbrekende tonen`.

Met `Ontbrekende lijst exporteren…` krijg je een CSV met artiest, titel, oorspronkelijk pad, status en uitleg.

Bij `Ambiguous` is de beste oplossing meestal een specifieke padmapping toevoegen en de Media Check opnieuw uitvoeren.

## 11. Opslaan

Wanneer je het Media Check-venster sluit, slaat Rotation One de nieuwe serverpaden automatisch op in het centrale project wanneer er wijzigingen zijn en je de schrijflock hebt.

De server maakt vóór projectcommits zijn eigen projectbackup.

## 12. Controleren of audio werkt vanaf een andere pc

Op een tweede client-pc:

1. Meld aan op hetzelfde server-IP.
2. Open Database.
3. Selecteer een song die in Media Check als gevonden stond.
4. Klik `▶ Beluister`.

De client hoeft de oorspronkelijke serverdrive niet lokaal te hebben. Rotation One haalt de audio via HTTP van `RotationOne.Server` naar de lokale luistercache.

## 13. Server automatisch laten starten

Wanneer alles goed werkt:

`Tools\INSTALL_SERVER_AUTOSTART.cmd`

Om dit later uit te zetten:

`Tools\UNINSTALL_SERVER_AUTOSTART.cmd`

## 14. Firewall

De setup opent standaard alleen de ingestelde TCP-poort voor Windows Domain/Private-profielen.

Handmatig opnieuw openen:

`Tools\OPEN_FIREWALL_ROTATION_ONE.cmd`

Sluiten:

`Tools\CLOSE_FIREWALL_ROTATION_ONE.cmd`

## 15. serverconfig.json handmatig bekijken

Gebruik:

`Tools\OPEN_SERVER_CONFIG.cmd`

Voorbeeld mediafragment:

```json
{
  "AllowedAudioRoots": [
    "D:\\Versuz Music"
  ],
  "AudioPathMappings": [
    {
      "Enabled": true,
      "SourceRoot": "G:\\Muziek",
      "ServerRoot": "D:\\Versuz Music",
      "Description": "Eerste servermigratie"
    }
  ],
  "FileNameRecoveryEnabled": true
}
```

## 16. Belangrijk bij de eerste productie-overgang

Gebruik eerst een kopie van je huidige `.vmp` en doorloop deze test:

1. Server start zonder fout.
2. Healthcheck is OK.
3. Client kan inloggen.
4. Media Check vindt het overgrote deel van de bibliotheek.
5. Een gevonden song speelt af op client-pc 1.
6. Dezelfde song speelt af op client-pc 2.
7. Een kleine projectwijziging wordt centraal opgeslagen.
8. Na opnieuw aanmelden is die wijziging nog aanwezig.
9. Pas daarna gebruik je het echte productieproject als centrale master.

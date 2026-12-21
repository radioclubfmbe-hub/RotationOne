# Rotation One 1.5.05 – Server/Client via IP

Deze versie bouwt verder op **Rotation One v1.5.04 SHOWS / NEWS / EXTERNAL ITEMS** en voegt een eerste echte centrale server/clientlaag toe zonder de bestaande WPF-planner te vervangen.

## Wat v1.5.05 centraal maakt

- Centrale `RotationOne.Server` via een IP-adres en vaste TCP-poort (standaard **5090**).
- Centrale serverlogin met standaard eerste account `admin / admin`.
- Het canonieke `.vmp`-project staat op de server.
- Clients downloaden alleen een tijdelijke lokale projectcache.
- Opslaan in de client commit het project terug naar de server.
- De server maakt vóór iedere overschrijving automatisch een backup.
- Projectrevision/SHA-256 voorkomt stil overschrijven met een verouderde clientcache.
- Een server-side **edit lock** voorkomt dat twee clients tegelijk het volledige `.vmp` overschrijven.
- Tweede client kan aanmelden en het project bekijken, maar is alleen-lezen zolang iemand anders de schrijflock heeft.
- Heartbeat houdt de edit lock actief; na een crash verloopt de lock automatisch.
- Audio-preview wordt op aanvraag via de server naar een lokale luistercache gehaald.
- Waveforms en AutoCue kunnen dezelfde serveraudio-cache gebruiken.
- mAirList `.mldb` kan op aanvraag via de server naar een lokale read-only cache worden gekopieerd.
- Firewall-, setup-, IP-, test- en autostart-CMD's zijn inbegrepen.

## Belangrijke architectuurgrens van deze versie

De zeer grote planner-engine van v1.5.04 zit nog grotendeels in de bestaande WPF `MainWindow`. Daarom wordt een planning in **v1.5.05 door de ingelogde client berekend** en daarna centraal opgeslagen. Het projectbestand, login, lock, backups, database-download en audio zijn al server/client. Een volgende interne refactor kan de planner-engine naar een server-worker verplaatsen zonder opnieuw een nieuwe UI te bouwen.

Ook sommige bestaande functies die rechtstreeks naar een Windows-map exporteren verwachten nog dat die exportmap vanaf de client bereikbaar is. Voor productie-export kan je voorlopig een UNC/netwerkpad gebruiken of de planning uitvoeren op de server-pc zelf. De centrale `.vmp` mag nooit rechtstreeks via een Windows-share door meerdere clients worden geopend: daarvoor dient de server-API.

---

# A. Eenmalig bouwen in Visual Studio

## 1. Open de solution

Open:

`RotationOne.sln`

Je ziet nu twee projecten:

- `RotationOne` – de Windows-client
- `RotationOne.Server` – de centrale server

## 2. Vereisten

Gebruik Visual Studio 2022 met:

- .NET desktop development
- ASP.NET and web development
- .NET 8 SDK/targeting pack

## 3. Makkelijkste build

Sluit eventueel Visual Studio en dubbelklik in de bronmap op:

`BUILD_AND_PUBLISH_ALL.cmd`

Na een geslaagde build krijg je:

`Publish\Client`

`Publish\Server`

Kopieer **Publish\Server** naar je Windows Server, bijvoorbeeld:

`C:\Rotation One Server`

Kopieer **Publish\Client** naar elke pc waarop je de Windows-client wilt gebruiken, bijvoorbeeld:

`C:\Rotation One Client`

---

# B. Server instellen

## 1. Zet eerst je bestaande project op de server

Je bestaande `.vmp` blijft de bron van alle stations, regels, playlists, templates, externe items enz.

Maak bijvoorbeeld:

`C:\Rotation One\Data`

Kopieer je huidige `.vmp` daarheen, bijvoorbeeld:

`C:\Rotation One\Data\VersuzRotationOne.vmp`

**Werk vanaf dat moment niet meer rechtstreeks met twee clients op hetzelfde .vmp-bestand.** De server is voortaan eigenaar.

## 2. Start de automatische setup als administrator

Ga op de server naar:

`C:\Rotation One Server\Tools`

Dubbelklik:

`SETUP_ROTATION_ONE_SERVER.cmd`

Het script vraagt:

1. **Poort** – druk Enter voor `5090`.
2. **Volledig pad naar centrale .vmp** – bv. `C:\Rotation One\Data\VersuzRotationOne.vmp`.
3. **Map met de mAirList .mldb** – bv. `C:\VersuzMusicPlanner\Data`.
4. **Hoofdmap met audio** – bv. `D:\Versuz Music`.
5. **ServerData-map** – standaard kan blijven.

Het script:

- schrijft `serverconfig.json`;
- maakt de benodigde mappen;
- verwijdert een eventuele oude Rotation One-firewallregel;
- opent de ingestelde TCP-poort voor **Domain/Private** Windows Firewall-profielen.

## 3. Controleer serverconfig.json

Het bestand staat naast `RotationOne.Server.exe`.

Voorbeeld:

```json
{
  "Port": 5090,
  "BindAddress": "0.0.0.0",
  "ProjectPath": "C:\\Rotation One\\Data\\VersuzRotationOne.vmp",
  "DataFolder": "C:\\Rotation One\\ServerData",
  "BackupFolder": "C:\\Rotation One\\ServerData\\Backups",
  "AllowedAudioRoots": [
    "D:\\Versuz Music"
  ],
  "AllowedDatabaseRoots": [
    "C:\\VersuzMusicPlanner\\Data"
  ],
  "LockTimeoutSeconds": 600,
  "TokenLifetimeHours": 12
}
```

`AllowedAudioRoots` moet alle audio bevatten die je via een externe client wilt kunnen beluisteren.

`AllowedDatabaseRoots` moet de map bevatten waarin de `.mldb` staat.

## 4. Start de server

Dubbelklik:

`Tools\START_ROTATION_ONE_SERVER.cmd`

Je moet ongeveer dit zien:

```text
ROTATION ONE SERVER 1.5.05
Luistert op: http://0.0.0.0:5090
Project: C:\Rotation One\Data\VersuzRotationOne.vmp
Eerste login indien users.json nieuw is: admin / admin
```

Laat dit venster open tijdens de eerste test.

## 5. Test lokaal op de server

Dubbelklik:

`Tools\TEST_ROTATION_ONE_SERVER.cmd`

De healthcheck moet `ok: true` tonen.

Je kunt ook in een browser op de server openen:

`http://127.0.0.1:5090/api/health`

## 6. Zoek het IP-adres

Dubbelklik:

`Tools\SHOW_ROTATION_ONE_SERVER_IP.cmd`

Je krijgt bijvoorbeeld:

`http://192.168.1.50:5090`

Dat adres heb je nodig op de andere pc's.

---

# C. Client op een tweede pc instellen

## 1. Kopieer Publish\Client

Bijvoorbeeld naar:

`C:\Rotation One Client`

## 2. Start RotationOne.exe

In het loginscherm staat nu:

- `Verbinden met Rotation One Server`
- `Serveradres`
- knop `Test`
- gebruikersnaam
- wachtwoord

Vul bij serveradres bijvoorbeeld in:

`http://192.168.1.50:5090`

Niet `0.0.0.0` invullen op de client. Dat is alleen het luisteradres van de server.

## 3. Klik eerst op Test

Als de verbinding goed is, krijg je de healthinformatie van de server.

Als dit niet werkt:

1. controleer of `RotationOne.Server.exe` draait;
2. controleer IP-adres en poort;
3. voer `OPEN_FIREWALL_ROTATION_ONE.cmd` op de server opnieuw als administrator uit;
4. controleer of Windows-netwerkprofiel Domain of Private is;
5. ping de server of test `http://SERVER-IP:5090/api/health` in de browser.

## 4. Eerste login

Bij een nieuwe server:

Gebruiker: `admin`

Wachtwoord: `admin`

Wijzig/voeg daarna gebruikers toe.

## 5. Wat er na login gebeurt

De client:

1. meldt aan op `/api/auth/login`;
2. vraagt een projectschrijflock;
3. downloadt het centrale `.vmp`;
4. bewaart alleen een cache onder `%LOCALAPPDATA%\VersuzMusicPlanner\RemoteCache`;
5. opent de gewone volledige Rotation One-interface.

De titelbalk toont het serveradres.

Als jij de eerste editor bent, staat de schrijflock actief.

Als iemand anders al aan het bewerken is, opent Rotation One in **ALLEEN LEZEN**.

---

# D. Centraal opslaan

Gebruik in Rotation One gewoon de bestaande **Opslaan**-knop.

In servermodus gebeurt nu:

1. alle open editors worden gecommit;
2. de tijdelijke `.vmp` wordt lokaal volledig gevalideerd;
3. de client stuurt de nieuwe versie naar `RotationOne.Server`;
4. de server controleert de projectrevision;
5. de server maakt eerst een backup;
6. de server vervangt atomair het centrale project;
7. de client krijgt de nieuwe revision terug.

De serverbackups staan in de ingestelde `BackupFolder`.

---

# E. Songs beluisteren vanaf een andere pc

Als een audiopad op de server bestaat maar niet op de client:

1. klik op de song;
2. klik `Afspelen`;
3. Rotation One vraagt het bestand op via `/api/audio`;
4. het bestand wordt in de lokale luistercache gezet;
5. BASS speelt de lokale cache af.

De volgende keer hoeft hetzelfde bestand alleen opnieuw te worden opgehaald wanneer bestandsgrootte of wijzigingstijd op de server veranderd is.

De cache staat in:

`%LOCALAPPDATA%\VersuzMusicPlanner\RemoteCache\Audio`

Je kunt de cache veilig verwijderen met:

`Tools\CLEAR_ROTATION_ONE_CLIENT_CACHE.cmd`

Het centrale project en de serveraudio worden hierdoor niet verwijderd.

## Als audio 403 / Forbidden geeft

Voeg de juiste hoofdmap toe aan `AllowedAudioRoots` in `serverconfig.json` en herstart RotationOne.Server.

Voorbeeld:

```json
"AllowedAudioRoots": [
  "D:\\Versuz Music",
  "E:\\Jingles",
  "E:\\Nieuws"
]
```

---

# F. Waveform en AutoCue vanaf de client

Wanneer de client geen lokaal bestand vindt, gebruikt de database-editor dezelfde serveraudio-cache.

Daardoor kan je op een andere pc:

- song voorbeluisteren;
- playhead verplaatsen;
- waveform laten tekenen;
- AutoCue op een geselecteerde song uitvoeren.

Let op: een eerste download van een groot WAV/FLAC-bestand duurt uiteraard langer dan een reeds gecachet bestand.

---

# G. mAirList database vernieuwen vanaf een andere pc

De centrale `.vmp` bevat al de Rotation One-songcache. Je hoeft de `.mldb` dus niet bij elke start te downloaden.

Als je bewust `Database vernieuwen` uitvoert en het ingestelde serverpad bestaat niet lokaal:

1. client vraagt `/api/database/info`;
2. client downloadt de `.mldb` via `/api/database`;
3. bestand gaat naar `%LOCALAPPDATA%\VersuzMusicPlanner\RemoteCache\Database`;
4. Rotation One leest die lokale read-only kopie;
5. het oorspronkelijke serverpad blijft in de projectinstellingen staan.

Als dit 403 geeft, controleer `AllowedDatabaseRoots`.

---

# H. Centrale gebruikers beheren

Wanneer je als administrator via de server bent aangemeld, gebruikt het bestaande tabblad **GEBRUIKERS** nu automatisch de centrale servergebruikers.

Daar kun je dus gewoon:

- gebruiker toevoegen;
- naam/rechten aanpassen;
- wachtwoord wijzigen;
- gebruiker verwijderen.

Als noodtool blijft op de server ook beschikbaar:

`Tools\ADD_ROTATION_ONE_USER.cmd`

Gebruikers staan centraal in:

`ServerData\users.json`

Wachtwoorden worden niet als gewone tekst opgeslagen maar met salt + PBKDF2-SHA256 hash.

**Wijzig na de eerste test onmiddellijk het standaard wachtwoord van `admin`.**

---

# I. Server automatisch laten starten met Windows

Als alles getest is:

`Tools\INSTALL_SERVER_AUTOSTART.cmd`

Als administrator uitvoeren.

Dit maakt een Windows Scheduled Task `Rotation One Server` met trigger `ONSTART`.

Verwijderen kan met:

`Tools\UNINSTALL_SERVER_AUTOSTART.cmd`

---

# J. Poort opnieuw openen of sluiten

Opnieuw openen:

`Tools\OPEN_FIREWALL_ROTATION_ONE.cmd`

Volledig verwijderen:

`Tools\CLOSE_FIREWALL_ROTATION_ONE.cmd`

Als je de poort in `serverconfig.json` verandert, voer daarna `OPEN_FIREWALL_ROTATION_ONE.cmd` opnieuw uit en herstart de server.

---

# K. Alleen lokaal werken

Op het loginvenster kun je `Verbinden met Rotation One Server` uitvinken.

Dan werkt Rotation One zoals voorheen met de lokale gebruikers en lokale `.vmp`.

De keuze en het serveradres worden opgeslagen in:

`%LOCALAPPDATA%\VersuzMusicPlanner\remote-client.json`

Je kunt het adres ook vooraf instellen met:

`ClientTools\SET_ROTATION_ONE_SERVER_ADDRESS.cmd`

---

# L. Buiten je eigen netwerk

De standaard setup opent alleen Windows Firewall voor **Domain/Private** en gebruikt gewone HTTP. Zet poort 5090 daarom **niet zomaar rechtstreeks open op het publieke internet**.

Als je Rotation One vanaf thuis/elders via hetzelfde IP-principe wilt gebruiken, is een VPN tussen de pc en de server de veilige simpele aanpak. Daarna vul je gewoon het VPN-IP van de server in, bv. `http://10.x.x.x:5090`.

---

# M. Herstel als een client crasht

De edit lock heeft standaard een timeout van 600 seconden (10 minuten). Een client stuurt iedere 30 seconden een heartbeat.

Als een client hard crasht:

- de server blijft draaien;
- het centrale project blijft intact;
- na de timeout kan een andere client opnieuw de edit lock verkrijgen;
- de serverbackups blijven beschikbaar.

---

# N. Aanbevolen eerste test

Voer exact deze test uit voordat je met echte planning verdergaat:

1. Maak een kopie van je huidige v1.5.04 `.vmp`.
2. Stel die kopie in als `ProjectPath`.
3. Start server.
4. Test healthcheck.
5. Meld op pc 1 aan via server-IP.
6. Controleer stations, regels, templates, nieuws/shows/externe items.
7. Speel één song af.
8. Open waveform van die song.
9. Wijzig één onschuldige projectinstelling.
10. Klik Opslaan.
11. Sluit pc 1 client volledig af.
12. Meld op pc 2 aan.
13. Controleer dat de wijziging daar zichtbaar is.
14. Controleer `ServerData\Backups`.
15. Pas daarna het echte productieproject toe.


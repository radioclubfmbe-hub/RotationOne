# Rotation One 1.5.09 - Server publish build-fix

Deze versie bevat aanvullend op 1.5.08 de fix voor **NETSDK1022 Duplicate Content: serverconfig.json**. Het serverproject gebruikt nu `Content Update` in plaats van `Content Include`, omdat `Microsoft.NET.Sdk.Web` JSON-bestanden al automatisch als Content opneemt.

# Rotation One 1.5.09 — Build Fix + Remote Operations

> Deze versie bevat alle functies van v1.5.07 en herstelt de client/server build-scheiding.
> Gebruik voortaan **MAAK_BEIDE_EXE.cmd** om de client en server te publiceren.


Deze versie bouwt verder op 1.5.06. Eén Windows-pc draait `RotationOne.Server`; andere Windows-clients verbinden bijvoorbeeld met `http://192.168.1.50:5090`.

## 1. Veilig upgraden

1. Bewaar je huidige 1.5.06-map en maak een extra kopie van je centrale `.vmp`.
2. Pak 1.5.09 uit in een **nieuwe** map.
3. Start `BUILD_AND_PUBLISH_ALL.cmd` op een pc met Visual Studio/.NET 8 SDK.
4. Na een geslaagde build verschijnen `Publish\Client` en `Publish\Server`.
5. Stop eerst de oude RotationOne.Server voordat je de nieuwe serverbestanden vervangt.
6. Bewaar je bestaande `serverconfig.json`, `ServerData\users.json`, centrale `.vmp` en muziekmappen. Overschrijf die productiegegevens niet met lege voorbeeldbestanden.

## 2. Server instellen

Kopieer `Publish\Server` bijvoorbeeld naar:

`C:\Rotation One Server`

Start daarna als administrator:

`Tools\SETUP_ROTATION_ONE_SERVER.cmd`

Voorbeeldwaarden:

- Poort: `5090`
- Centrale VMP: `C:\Rotation One\Data\VersuzRotationOne.vmp`
- mAirList-data: `C:\VersuzMusicPlanner\Data`
- Bestaande audio: `D:\Versuz Music`
- Nieuwe remote uploads: `D:\Versuz Music\RotationOne Uploads`
- Traffic: `C:\Rotation One\Traffic`
- Export: `C:\Rotation One\Export`

Het setupscript:
- schrijft `serverconfig.json`;
- maakt ontbrekende opslagmappen;
- voegt `UploadAudioRoot` toe aan de toegestane audioroots;
- opent de gekozen TCP-poort in Windows Firewall voor Domain/Private;
- kan een bestaande 1.5.06-config aanvullen met de nieuwe 1.5.09-velden.

Start daarna:

`Tools\START_ROTATION_ONE_SERVER.cmd`

Controleer met:

- `Tools\TEST_ROTATION_ONE_SERVER.cmd`
- `Tools\SHOW_ROTATION_ONE_SERVER_IP.cmd`
- `Tools\CHECK_ROTATION_ONE_MEDIA_ROOTS.cmd`

## 3. Client verbinden

Kopieer `Publish\Client` naar de andere pc en start `RotationOne.exe`.

Vink **Verbinden met Rotation One Server** aan en vul bijvoorbeeld in:

`http://192.168.1.50:5090`

Eerste serverlogin bij een nieuwe `users.json`:

- gebruiker: `admin`
- wachtwoord: `admin`

Wijzig dit standaardwachtwoord na de eerste test via **GEBRUIKERS**.

## 4. Bestaande gebruikers

In servermodus is `RotationOne.Server\ServerData\users.json` de centrale master.

Bij de eerste migratie gebeurt het volgende wanneer:
- je als serveradministrator bent aangemeld; en
- de server nog alleen de standaardgebruiker `admin` bevat.

Rotation One leest dan de bestaande lokale gebruikerslijst van die client en importeert accounts die nog niet op de server bestaan. Password-hash en salt worden rechtstreeks overgenomen, dus die gebruikers kunnen hun bestaande wachtwoord blijven gebruiken. Ook rechten, enabled-status en admin-status gaan mee.

Accounts die al op de server bestaan worden **niet** overschreven. De lokale `admin` wordt daarom niet over de actieve standaard server-`admin` heen geschreven. Pas het server-adminwachtwoord handmatig aan.

Vanaf daarna maak/bewerk/verwijder je gebruikers in servermodus rechtstreeks centraal. Andere clients zien de nieuwe rechten bij hun volgende login, of na **Servergebruikers vernieuwen** in het gebruikersscherm.

## 5. Remote songs/audio toevoegen

Op een remote client:

1. Open **DATABASE**.
2. Selecteer de gewenste Rotation One-map/categorie.
3. Klik **Meerdere songs toevoegen**.
4. Selecteer audio op die pc.

Rotation One doet vervolgens:

`lokale bron -> HTTP upload -> RotationOne.Server -> UploadAudioRoot\<categorie>\bestand`

Tegelijk analyseert de client de lokale bron voor duur, waveform, AutoCue en eventueel LUFS. In het centrale project wordt het echte serverpad als `ServerFileName` bewaard. Daarna wordt het centrale project automatisch opgeslagen.

De andere pc's hoeven het oorspronkelijke lokale pad niet te kennen. Voor beluisteren halen ze audio via de server.

Recht op de server nodig: `DATABASE` of administrator.

## 6. Advertising / Regional TPI remote inladen

Open **ADVERTISING** en kies eerst één concreet station.

Nieuwe knoppen:
- **Upload Advert-TPI naar server**
- **Upload Regional-TPI naar server**

De bestanden komen centraal terecht onder ongeveer:

`TrafficRoot\Advert\<Station>\...`

of

`TrafficRoot\Regional\<Station>\...`

Daarna stel je **Vanaf/Tot en met** in en klik je:

**Advertenties inlezen + playlists bijwerken**

De client downloadt de relevante server-TPI's alleen naar een tijdelijke cache. De echte spotaudio hoeft niet lokaal gemount te zijn: voor duur en controle vraagt Rotation One de audio aan de server. Bestaande Media Check-padvertalingen worden daarbij toegepast.

Als een TPI bijvoorbeeld nog `G:\Commercials\spot.wav` bevat en de servermapping daarvan `D:\TrafficAudio\spot.wav` maakt, kan Rotation One die serveraudio gebruiken en bij export naar het echte serverpad verwijzen.

Zorg er wel voor dat de reclamemappen met de echte MP3/WAV's als toegestane audio-root of padmapping op de server zijn ingesteld.

Recht nodig: `ADVERTISING` of administrator.

## 7. Playlists remote maken

De gewone plannerinterface blijft hetzelfde. Je kunt vanaf een client:
- één uur plannen;
- een volledige dag plannen;
- een periode plannen;
- geselecteerde uren herplannen;
- multi-stationplanning uitvoeren.

Na succesvolle planning roept 1.5.09 automatisch de centrale project-save aan. Daardoor staat de gemaakte playlist meteen in de centrale `.vmp`.

**Belangrijk:** de planner-engine zelf rekent in 1.5.09 nog op de client-pc. De server is wel master voor project, media, traffic, gebruikers en export. De projectlock voorkomt gelijktijdig overschrijven door twee editors.

## 8. mAirList/TPI remote exporteren

Gebruik de bestaande mAirList-export in Rotation One.

In servermodus gebeurt dit in twee stappen:

1. Rotation One bouwt TPI/MMD/rapporten in een tijdelijke client-stagingmap.
2. Na afloop publiceert de client de volledige exportboom automatisch naar `ExportRoot` op RotationOne.Server.

Voor songs gebruikt de export bij voorkeur `ServerFileName`. Als een lokaal Rotation One-item nog geen servermaster heeft maar wel lokaal beschikbaar is, kan 1.5.09 het tijdens de export alsnog uploaden. Companion MMD-sidecars kunnen naast de serveraudio worden gezet.

Voor reclamespots vraagt de export de server om het TPI-audiopad te resolven. Daardoor wordt een oud pad via de servermapping vertaald naar het werkelijke serverpad.

Recht nodig: `PLAYLISTS` of administrator.

## 9. Servermappen in `serverconfig.json`

Nieuwe relevante velden:

```json
{
  "UploadAudioRoot": "D:\\Versuz Music\\RotationOne Uploads",
  "TrafficRoot": "C:\\Rotation One\\Traffic",
  "ExportRoot": "C:\\Rotation One\\Export",
  "MaxUploadBytes": 2147483648
}
```

`MaxUploadBytes` is standaard 2 GiB per raw upload. Wijzig dit alleen als je dat echt nodig hebt.

## 10. Aanbevolen eerste productietest

1. Start met een kopie van de centrale `.vmp`.
2. Server starten en healthcheck uitvoeren.
3. Client 1 via IP aanmelden.
4. Eén bestaande song beluisteren.
5. Eén nieuwe song remote toevoegen en opslaan.
6. Client sluiten; client 2 aanmelden en controleren of die song zichtbaar/beluisterbaar is.
7. Eén Advert-TPI uploaden en voor één dag inlezen.
8. Eén testuur plannen en controleren dat een tweede client het na heropenen ziet.
9. Eén uur naar mAirList exporteren en op de server in `ExportRoot` controleren of TPI/MMD/rapport daadwerkelijk staan.
10. Pas daarna de productie-`.vmp` als definitieve servermaster gebruiken.

## 11. Wat nog bewust niet server-side rekent

1.5.09 is een veilige tussenstap: de bestaande grote planner-engine blijft in de WPF-client en wordt niet in één keer herschreven. Het resultaat wordt wel centraal opgeslagen. Een latere versie kan de planner-engine zelf naar RotationOne.Server verplaatsen zodat een planningstaak volledig op de server-CPU draait.

Er is in 1.5.09 ook nog geen browserinterface; de remote bediening gebeurt met de Rotation One Windows-client via IP.

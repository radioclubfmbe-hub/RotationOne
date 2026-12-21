# Rotation One centraal updatesysteem – beheerhandleiding

## Release bouwen

Installeer op de build-pc:
- .NET 8 SDK;
- Inno Setup 6 of 7.

Voer uit:

```bat
MAAK_RELEASE_SETUP.cmd 1.5.36
```

De release komt in `RELEASES\1.5.36`.

Vanaf een volgende versie, bijvoorbeeld 1.5.37, voer je alleen uit:

```bat
MAAK_RELEASE_SETUP.cmd 1.5.37
```

De builder zoekt automatisch de nieuwste oudere `publish-manifest.json` in `RELEASES` en maakt daarmee de gewijzigde client/server payload.

## Verwachte releaseoutput

```text
RELEASES\1.5.37\
  RotationOne_Setup_1.5.37.exe
  RotationOne_Update_1.5.37.exe
  RotationOne_Server_Update_1.5.37.exe
  RotationOne_1.5.37_FULL.zip
  RotationOne_1.5.37_UPDATE.zip
  publish-manifest.json
  client-update-files.json
  server-update-files.json
  current-release.example.json
  checksums.txt
```

## Clientrelease publiceren

1. Open de Rotation One webomgeving op de aparte WebPort.
2. Meld aan als administrator.
3. Open **Updates**.
4. Kies `RotationOne_Update_<versie>.exe`.
5. Vul de nieuwe versie in.
6. Kies de **compatibiliteitsgrens**. Dit is niet de nieuwste versie, maar de oudste versie die nog met de huidige server mag samenwerken.
7. Kies alleen `verplicht` als iedereen onmiddellijk moet bijwerken.
8. Voeg release notes toe.
9. Klik **Publiceren + alle clients melden**.

De server berekent zelf SHA256; clients controleren die checksum opnieuw na download. Een foutieve actieve release kun je met **Release intrekken** onmiddellijk blokkeren voor verdere downloads.

## Voorbeeld compatibiliteit

Actieve release: 1.5.42

- compatibiliteitsgrens 1.5.36
- mandatory = false

Dan geldt:
- 1.5.38 → update beschikbaar, mag later;
- 1.5.36 → update beschikbaar, mag later;
- 1.5.35 → update verplicht, want onder de compatibiliteitsgrens;
- 1.5.39 → installer/settingsimport-basis.
- 1.5.40 → VLACORA/RadioHub Integration API.
- 1.5.41 → planning-priority + auto retry.
- 1.5.42 → actueel; uurcheckpoints + resume + OOM-veilige publish/finalize.

## Serverupdate

Een serverupdate wordt bewust niet hard gekilled door de installer.

Aanbevolen volgorde:
1. Web > Updates > stuur maintenancewaarschuwing.
2. Laat gebruikers opslaan en verbindingen afronden.
3. Stop `RotationOne.Server` gecontroleerd.
4. Start `RotationOne_Server_Update_<versie>.exe` als administrator.
5. Start de server opnieuw.
6. Controleer `/api/health` en het online dashboard.

## Rollback

Na minimaal één update staan herstelkopieën onder:

```text
C:\ProgramData\RotationOne\Updates\ClientBackups\<oude-versie>\
C:\ProgramData\RotationOne\Updates\ServerBackups\<oude-versie>\
```

Gebruik vanuit de installatiemap `Tools`:
- `ROLLBACK_LAST_CLIENT_UPDATE.cmd`
- `ROLLBACK_LAST_SERVER_UPDATE.cmd`

Sluit de betreffende Rotation One-processen eerst af. De scripts raken projectdata en serverconfig niet aan.

## Optionele code signing

Aanbevolen voor productie om SmartScreen-waarschuwingen te beperken. Het gemakkelijkst is een certificaat in de Windows certificate store:

```bat
set ROTATIONONE_SIGN_THUMBPRINT=<certificaat-thumbprint>
set ROTATIONONE_TIMESTAMP_URL=<RFC3161 timestamp URL>
MAAK_RELEASE_SETUP.cmd 1.5.37
```

PFX wordt ook ondersteund via `ROTATIONONE_SIGN_PFX` en optioneel `ROTATIONONE_SIGN_PASSWORD`. Bewaar wachtwoorden nooit in de broncode of batchbestanden.

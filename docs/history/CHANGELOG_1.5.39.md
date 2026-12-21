# Rotation One 1.5.39 – Installer path + veilige settingsimport

Deze release wijzigt de Rotation One runtimefuncties niet inhoudelijk. De wijzigingen zitten in Setup, Update en release tooling.

## FULL Setup

- De installatiemap wordt altijd zichtbaar getoond en kan handmatig gewijzigd worden.
- Bestaande installaties worden eerst gezocht via `HKLM\Software\RotationOne\InstallPath` en daarna via bekende legacy-mappen.
- Optionele wizard **Bestaande Rotation One-instellingen**.
- Een oude Rotation One-hoofdmap kan handmatig worden gekozen.
- Selectieve import van:
  - `serverconfig.json` (inclusief API-/integratie-instellingen);
  - `ServerData` (o.a. gebruikers en centrale serverdata);
  - optioneel `Data`, `Projects`, `Templates`, `Presets` en `Traffic`.
- De importbron is read-only: bestanden worden vanuit de oude map gekopieerd, maar nooit daar gewijzigd.
- Reeds bestaande bestanden in de nieuwe doelmap worden niet stilzwijgend overschreven.
- Een importlog wordt opgeslagen onder `<installatiemap>\MigrationLogs`.
- Lokale clientprofielen onder `%LOCALAPPDATA%\VersuzMusicPlanner` blijven op dezelfde Windows-pc automatisch behouden.

## Client Update

- De doelmap wordt nu altijd getoond.
- Ook wanneer de registry-installatieverwijzing ontbreekt kan de gebruiker zelf de bestaande hoofdmap kiezen.
- Vóór de update wordt gecontroleerd of in die map werkelijk `Client` en/of `Server\ServerClient` aanwezig is.
- De gekozen doelmap wordt opnieuw als `InstallPath` geregistreerd.
- Bestaande backup/rollback blijft behouden.

## Server Update

- De doelmap wordt nu altijd getoond en kan aangepast worden.
- De update wordt alleen toegestaan als `Server\RotationOne.Server.exe` in de gekozen hoofdmap bestaat.
- `serverconfig.json`, ServerData, projecten, databases, muziek, licenties en overige bestaande datamappen blijven buiten de updatepayload.
- De gekozen hoofdmap wordt opnieuw als `InstallPath` geregistreerd.

## Releasebuilder

- Controleert nu vóór Inno Setup of bootstrap-, migratie- en rollbackbestanden daadwerkelijk aanwezig zijn.
- Ontbrekende installerhulpmiddelen geven een duidelijke buildfout vóór de Inno-compile.

## Bewust niet gewijzigd

- planner-engine;
- Mix Editor;
- Voice Track Recorder 1.5.38;
- Rotation One API en API-keybeheer;
- projectformaat;
- playlist-/exportlogica;
- remote sync/audio-upload.

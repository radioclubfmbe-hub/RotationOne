# Rotation One 1.5.37

## Integration API – meerdere sleutels

- `RotationOne.Server` ondersteunt nu meerdere afzonderlijke Integration API-keys via `IntegrationApiKeys` in `serverconfig.json`.
- De bestaande `IntegrationApiKey` uit 1.5.36 wordt bij de eerste start automatisch gemigreerd naar **Standaard / legacy**. De sleutel zelf verandert niet, zodat bestaande Playout One-koppelingen blijven werken.
- Nieuwe sleutels krijgen een eigen naam, aan/uit-status, aanmaakdatum en afzonderlijke rechten.
- Ondersteunde rechten:
  - status lezen;
  - stations lezen;
  - schedules/playlists lezen;
  - media/assets lezen;
  - playout-heartbeats en playbackstatus schrijven;
  - schedule-wijzigingen schrijven/melden;
  - realtime SignalR-hub gebruiken.
- API-secretvergelijking gebeurt constant-time.
- Een uitgeschakelde of verwijderde key wordt niet meer geaccepteerd na serverherstart.

## Server Console

Nieuwe knop **Integration API-sleutels beheren** in `RotationOne.ServerConsole`.

Daarmee kan de beheerder:

- extra API-keys genereren;
- een duidelijke naam per toepassing geven, bv. `Playout One`, `RadioHub` of `Test`;
- de volledige key kopiëren;
- een key roteren zonder de andere integraties te wijzigen;
- een key afzonderlijk intrekken/activeren;
- keys verwijderen;
- per key lees- en schrijfrechten instellen;
- snel kiezen tussen **Alle rechten** en **Alleen lezen**;
- de Integration API globaal aan/uit zetten;
- localhost zonder key toestaan of blokkeren;
- het aantal cached scheduledagen aanpassen.

## Configuratiecompatibiliteit

Oude configuratie:

```json
"IntegrationApiKey": "bestaande-key"
```

wordt automatisch gemigreerd naar:

```json
"IntegrationApiKey": "",
"IntegrationApiKeys": [
  {
    "Id": "...",
    "Name": "Standaard / legacy",
    "Key": "bestaande-key",
    "Enabled": true,
    "ReadStatus": true,
    "ReadStations": true,
    "ReadSchedules": true,
    "ReadMedia": true,
    "WritePlayoutStatus": true,
    "WriteSchedules": true,
    "Realtime": true,
    "CreatedUtc": "..."
  }
]
```

De sleutel wordt dus niet stilzwijgend vervangen tijdens de migratie.

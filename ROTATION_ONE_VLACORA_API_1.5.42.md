# Rotation One ↔ VLACORA / Playout API — 1.5.42

Deze release behoudt de 1.5.40 VLACORA API en voegt producer-priority toe voor veilige planning.

## Planning priority

`GET /api/v1/planning/priority` retourneert:

```json
{
  "active": true,
  "running": true,
  "currentJobId": "...",
  "queued": 0,
  "retryWait": 0,
  "policy": "producer-first; heavy schedule reads deferred; publish retries; automatic planner retry"
}
```

De bestaande goedkope call `GET /api/v1/stations/{stationId}/schedule/revision` bevat vanaf 1.5.42 ook:

```json
{
  "planningPriority": true,
  "planningJobId": "...",
  "planningQueued": 0,
  "planningRetryWait": 0
}
```

Gebruik dit veld vóór een zware schedule-read. Tijdens actieve planning kan `/schedule` HTTP 503 met `Retry-After: 10` teruggeven. Bewaar dan de bestaande lokale playlist/cache en probeer later opnieuw.

## Belangrijk

Heartbeats, item-started/item-finished, revision checks en lichte statuscalls blijven tijdens planning beschikbaar. Alleen het zware materialiseren van meerdere dagen planning wordt uitgesteld.


## Planning checkpointstatus (1.5.42)
Planning-jobresponses kunnen aanvullend deze velden bevatten:
- `checkpointHoursSaved`
- `checkpointHoursTotal`
- `checkpointDaysCompleted`
- `checkpointDaysTotal`
- `resumedCheckpointHours`
- `lastCheckpoint`

Deze velden zijn diagnostisch. Ze veranderen de bestaande planning-API niet. Een retry hergebruikt alleen checkpoints wanneer de immutable `snapshotRevision` exact gelijk blijft.

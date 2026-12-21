# Rotation One 1.5.41 — Planning Priority / Auto Retry

Datum: 2026-09-01

## Waarom deze release

Bij serverplanning kon een dagjob rond 97% mislukken terwijl meerdere Playout One engines tegelijk zware 7-daagse `/schedule` requests uitvoerden. In de productielog liepen zulke requests tientallen seconden, kwamen HTTP 499 annuleringen voor en meldde Kestrel thread-pool starvation. Daarnaast werd op Windows een `A new guard page for the stack cannot be created` systeemfout gezien in Playout One.

## Planning krijgt nu voorrang

- Rotation One houdt tijdens `Queued`/`Running` planning de gedeelde `%TEMP%\RotationOne-Planning-Priority.lock` lease actueel.
- `/schedule/revision` blijft licht en beschikbaar.
- Dezelfde revision-response bevat nu `planningPriority`, `planningJobId`, `planningQueued` en `planningRetryWait`; dit werkt ook als Playout One op een andere pc of onder een ander Windows-account draait.
- Zware `/schedule` calls krijgen tijdens planning HTTP 503 + `Retry-After: 10` in plaats van de planner te belasten.
- Zware schedule-renders worden buiten planning async geserialiseerd zodat wachtende requests geen Kestrel worker threads/stacks vasthouden.
- Control Center en coverage schakelen tijdens planning over naar een lichte statusweergave en bouwen niet opnieuw de volledige planning.

## Automatische planning-retry

- Resource-/host-/I/O-/timeout-/stack-/memoryfouten worden automatisch opnieuw geprobeerd.
- Back-off standaard: 30s → 60s → 120s → 240s → maximaal 300s.
- `PlanningMaxAutomaticRetries = 0` betekent onbeperkt voor retrybare fouten; duidelijke permanente configuratiefouten falen direct.
- Een retry staat als `RetryWait` in de planningqueue en kan gewoon geannuleerd worden.
- De exacte fout, fase, poging, retrytelling en volgende retrytijd blijven zichtbaar in de webqueue.

## Extra bescherming van de laatste 3%

Wanneer de planner de berekening klaar heeft en de job op 97% staat, probeert Rotation One publish/finalize eerst lokaal opnieuw (0/2/5/10 seconden) op dezelfde voltooide jobsnapshot. Een tijdelijke file-lock hoeft daardoor niet opnieuw een hele dag/week te berekenen.

## Veiliger performanceprofiel

De planner gebruikt `AboveNormal` in plaats van `High` process priority. De ThreadPool-minima zijn begrensd (workers max 64, I/O max 32) zodat planning voorrang krijgt zonder honderden thread-stacks te reserveren of web/OS threads uit te hongeren.

## Logging

Nieuwe dagelijkse plannerlog: `ServerData\Logs\planner-YYYYMMDD.log` met ENQUEUE, START, RETRY_WAIT, FAILED en COMPLETED.

## Nieuwe/uitgebreide API

- `GET /api/v1/planning/priority`
- `GET /api/v1/stations/{station}/schedule/revision` bevat planning-priority metadata.
- `/api/v1/integration/capabilities` meldt planning-priority en auto-retry ondersteuning.

## Compatibiliteit

Ontworpen voor Playout One 0.11.21. Playout One 0.11.20 blijft dezelfde lokale lock herkennen; 0.11.21 gebruikt daarnaast het remote `planningPriority` veld uit `/schedule/revision`.

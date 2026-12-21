# Rotation One 1.5.22 ↔ Playout One 0.11.1

Rotation One hosts one central REST + SignalR integration endpoint for all stations. Playout One's New Station wizard loads `/api/v1/stations`, validates the selection through `/api/v1/stations/{stationId}/playout-config`, then stores that exact mapping in its own per-station configuration.

Default local API: `http://127.0.0.1:5500`
Realtime hub: `/hubs/playout`
Default fail-safe schedule cache: 7 days
Default audio prefetch: 12 hours (with a minimal 15-minute operational runway when long prefetch is disabled).

No Playout station may infer another station's mapping. The selected Rotation One station is explicit and checked before save.

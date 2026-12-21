# Rotation One 1.5.21 – Playout One station wizard contract

## Native station provisioning contract
- `/api/v1/stations` is the authoritative dropdown source for Playout One's **New station** wizard.
- `/api/v1/integration/capabilities` exposes supported integration features and defaults.
- `/api/v1/stations/{stationId}/playout-config` validates a selected mapping and returns recommended SignalR/cache/prefetch settings.
- Every Rotation One station in the active project is automatically API-ready; there is no separate per-station API server to create.
- One central Rotation One Server API (default port 5500) serves all stations.
- SignalR remains on `/hubs/playout`.
- TPI/MMD export remains available as legacy/fallback integration.

## New station workflow
1. Create/import the station in Rotation One and save the project.
2. Playout One reads the live station list from the central Rotation One API.
3. In Playout One choose the station from the dropdown and create the station.
4. Playout One provisions its private runtime, Stereo Tool, launcher, 7-day cache and API mapping.
5. Rotation One Control Center starts showing heartbeat/on-air status as soon as that station runtime connects.

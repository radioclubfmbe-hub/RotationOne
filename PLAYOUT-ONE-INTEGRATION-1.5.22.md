# Rotation One 1.5.22 ↔ Playout One 0.11.3

Rotation One blijft source of truth. Playout One haalt standaard elke 10 seconden de nieuwste planning op en ontvangt daarnaast realtime SignalR-events.

## Geforceerde sync
De webclient kan per station of voor alle stations `ForceFullSync` sturen. Playout One haalt dan de volledige ingestelde planningperiode opnieuw op en herschrijft de lokale cache, ook wanneer de vorige revision gelijk was.

## Veilige Playout-start
Playout One 0.11.3 mag planning en media synchroniseren tijdens startup, maar start nooit audio totdat de operator expliciet `START UITZENDING` gebruikt.

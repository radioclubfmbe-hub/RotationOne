# Versuz Music Planner 0.6.47

- Herstelt het afsluiten direct na een succesvolle login.
- Tijdens de login gebruikt de app nu `OnExplicitShutdown`; na het openen van het hoofdvenster schakelt hij over naar `OnMainWindowClose`.
- Een onverwachte fout tijdens het openen van het hoofdvenster wordt voortaan zichtbaar gemeld in plaats van de app stil te sluiten.

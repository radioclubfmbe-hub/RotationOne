# Rotation One 1.5.34 – Snapshot Planning & Concurrent Editing

## Waarom deze release
De serverplanner kon in oudere builds met projectdata uit warm geheugen werken en schreef na een planningjob opnieuw een volledig project weg. Daardoor konden recente wijzigingen aan onder meer uurtemplates, muziekblokken of het toewijzingsrooster gemist worden, en was gelijktijdig werken via Web/Server Client onnodig riskant.

## Nieuwe planningsarchitectuur
- Iedere serverplanning maakt **bij de start één volledige, actuele snapshot van het centrale `.vmp`**.
- De plannerhost mag warm blijven als proces, maar **projectdata wordt voor iedere job volledig uit die jobsnapshot geladen**.
- Een lopende job wordt niet opnieuw gestart wanneer iemand ondertussen iets wijzigt.
- Web Client, externe client en Server Client mogen tijdens de planning gewoon verder opslaan.
- De planner schrijft zijn resultaat uitsluitend naar de tijdelijke jobsnapshot en **nooit rechtstreeks als volledig oud project terug naar het centrale `.vmp`**.

## Veilige publish/merge
- Na de berekening worden alleen de playlisturen uit het gevraagde bereik in het actuele centrale project gemerged.
- Templates, regels, toewijzingsroosters, muziekblokken, songdata en andere projectonderdelen die tijdens de planning gewijzigd werden blijven intact.
- Per doeluur wordt een uurrevision vastgelegd bij de snapshot.
- Als exact hetzelfde playlistuur tijdens de planning door een gebruiker werd gewijzigd, wordt dat uur **niet overschreven**. De job meldt het als conflict en publiceert de overige veilige uren wel.
- Grote tijdelijke `.snapshot.vmp`-bestanden worden na de job opgeruimd.

## Concurrent full-project saves
- Raw en gzip Server Client uploads delen dezelfde korte centrale mutation gate als webedits en planner snapshot/publish.
- De base revision wordt vlak vóór de definitieve projectreplace opnieuw gecontroleerd.
- Een upload die intussen verouderd is krijgt een conflict en kan nieuwere web/serverwijzigingen niet overschrijven.

## Webomgeving
- Project revision en aantal actieve gebruikers/sessies zijn zichtbaar.
- Tijdens een planning zie je de **snapshot revision** én de actuele projectrevision.
- Als het project tijdens de job wijzigt wordt expliciet getoond dat de lopende planning veilig op de vaste snapshot blijft werken.
- De planningqueue toont snapshot, publish-revision, wijzigingsstatus en eventuele conflicturen.
- Het Control Center toont de actuele projectstatus en bij zenders de snapshot van de meest recente serverplanning wanneer beschikbaar.
- Na het opslaan van een template wordt de actuele serverrevision getoond.

## Server Client
- Planningstatus toont de snapshot revision.
- Tijdens een job wordt ook de actuele centrale projectrevision gecontroleerd; als iemand via web of een andere client wijzigt, meldt de status dat zonder de job te stoppen.
- Na voltooiing wordt gemeld hoeveel uren gepubliceerd zijn en hoeveel gelijktijdig gewijzigde uren bewust niet overschreven werden.

## Compatibiliteit
- Het `.vmp`-formaat blijft compatibel.
- Bestaande serverconfiguratie, projecten, muziek, databases, presets, licenties, gebruikers en backups worden niet gewijzigd door de UPDATE SOURCE.
- Playout One 0.11.11 hoeft voor deze release niet aangepast te worden.

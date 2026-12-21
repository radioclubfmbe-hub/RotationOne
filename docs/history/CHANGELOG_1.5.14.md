# Rotation One 1.5.14

## Server Console – automatische projectmappen
- Nieuwe knop **Projectmappen automatisch herkennen**.
- De Console leest het ingestelde centrale `.vmp` rechtstreeks.
- `Songs[].FileName` wordt gebruikt als algemeen/bronpad.
- Wanneer `Songs[].ServerFileName` bestaat, leidt de wizard automatisch een bronroot → serverroot af.
- Eén rootmapping geldt recursief voor alle submappen; honderden categorie-/artiest-/jaarmappen hoeven niet apart gekoppeld te worden.
- Niet gekoppelde bronroots worden gegroepeerd op een bruikbare hoofdmap in plaats van per individuele submap.
- Bestaande `AudioPathMappings` blijven behouden.
- Opgeslagen serverroots worden automatisch toegevoegd aan `AllowedAudioRoots`.
- De wizard toont ook `LocalFolders` uit het project als **logische mAirList/Rotation One-folders**. Die bibliotheekfolders hebben géén aparte Windows-padmapping nodig.
- Optionele auto-match zoekt een eenduidige servermap met dezelfde mapnaam binnen de toegestane audiomappen.

## Server Console – centraal gebruikersbeheer
- Nieuwe knop **Centrale gebruikers beheren**.
- Gebruikers worden rechtstreeks in de centrale `DataFolder\users.json` beheerd.
- Nieuwe gebruiker aanmaken.
- Weergavenaam aanpassen.
- Wachtwoord instellen of wijzigen.
- Account actief/inactief.
- Administrator aan/uit.
- Alle bestaande Rotation One-rechten selecteerbaar.
- Gebruiker verwijderen.
- Beveiliging: er moet altijd minstens één actieve administrator overblijven.
- Zelfde PBKDF2-SHA256 hashing als `RotationOne.Server` (120.000 iteraties), dus accounts zijn volledig compatibel.

## Updaten zonder alles opnieuw te bouwen
- `MAAK_ALLEEN_CONSOLE_EXE.cmd` toegevoegd.
- Voor alleen deze Console-functies hoeft de Client en bestaande Server EXE niet opnieuw geïnstalleerd te worden.
- Bouw alleen de Console en vervang op de server de map `Console`.
- Bestaande `serverconfig.json`, `.vmp`, `ServerData`, users, muziek, exports, traffic en backups blijven behouden.
- Na het wijzigen van padmappings: Server herstarten.
- Gebruikerswijzigingen worden door de huidige server bij volgende requests/logins opnieuw uit `users.json` gelezen; bij gewijzigde rechten is opnieuw aanmelden op de client aanbevolen.

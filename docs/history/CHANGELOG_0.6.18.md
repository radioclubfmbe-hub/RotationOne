# 0.6.18

- Template-import afgestemd op de echte diagnose-export van radiocnodata.mldb.
- TDBMusicTemplate wordt exact gelezen via BlockConfig en BlockConfigItem.
- Alle posities en dubbele mapverwijzingen blijven behouden voor blok 1 t/m 16.
- Uurtemplates worden exact gelezen via DBTemplate/DBTemplateItem, inclusief MusicBlock Block=1..4, specifieke Item-ID, advertisingblokken, timing en vaste tijden.
- Klikken in de waveform stelt de afspeelpositie pas in na MediaOpened, zodat MP3/VBR/Google Drive-bestanden geen runtimefout meer veroorzaken.
- MediaFailed geeft nu een duidelijke foutmelding zonder de applicatie te laten stoppen.

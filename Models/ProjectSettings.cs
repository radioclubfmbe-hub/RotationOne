namespace VersuzMusicPlanner.Models;

public sealed class ProjectSettings
{
    public string DatabasePath { get; set; } = "";
    public DateTime DatabaseLastWriteUtc { get; set; }
    public bool AutoRefreshDatabaseOnOpen { get; set; } = false;
    public DateTime DatabaseCacheBuiltUtc { get; set; }
    public long DatabaseCacheSourceLength { get; set; }
    public int DatabaseCacheSongCount { get; set; }
    public int DatabaseCacheFolderCount { get; set; }
    public int DatabaseCacheStationCount { get; set; }
    public string DatabaseCacheFormatVersion { get; set; } = "1";
    public string AdvertTpiFolder { get; set; } = "";
    public string RegionalPlayoutFolder { get; set; } = "";
    public string ExportFolder { get; set; } = @"C:\RotationOne\export";
    public DateTime? MairListExportPeriodStart { get; set; }
    public DateTime? MairListExportPeriodEnd { get; set; }
    public bool MairListExportApprovedOnly { get; set; } = true;
    public string AutomaticBackupFolder { get; set; } = "";

    // 1.5.03 – project & opslag. Deze paden zijn vanuit SETTINGS wijzigbaar.
    // ProjectId blijft gelijk wanneer het .vmp-bestand wordt verplaatst en maakt
    // hook-resume daardoor onafhankelijk van het absolute Windows-pad.
    public string ProjectId { get; set; } = Guid.NewGuid().ToString("N");
    public string PreferredProjectFolder { get; set; } = "";
    public bool RollingBackupFollowsProject { get; set; } = true;
    public string RollingProjectBackupFolder { get; set; } = "";
    public string HookRecoveryFolder { get; set; } = "";

    // 1.5.04 – Shows & externe items. Dit blijft gewone projectdata in het .vmp;
    // er is geen aparte SQL-database nodig.
    public List<ExternalItemProfile1504> ExternalItemProfiles { get; set; } = new();
    public List<ExternalDjProfile1504> ExternalDjs { get; set; } = new();
    public int DefaultBoundaryMinute { get; set; } = 58;
    public string BoundaryCommand { get; set; } = "NEXT HOUR";
    public bool ProductionMode { get; set; }
    public string PerformanceMode { get; set; } = "Maximum";
    public int MaxCpuCores { get; set; } = Math.Max(1, Environment.ProcessorCount);
    public int CandidatePoolSize { get; set; } = 2500;
    public int PlanningVariants { get; set; } = 15;
    public int MaxMemoryMb { get; set; } = 16384;
    public bool ParallelScheduling { get; set; } = true;
    // 1.4.93 – agressieve bulkplanner: hergebruik kandidaat/rule caches, stel Coming Up-hookrendering uit tot de gekozen variant en geef de planner tijdelijk meer process-prioriteit.
    public bool TurboPlanning { get; set; } = true;
    public bool PreGenerateWaveforms { get; set; } = false;
    public bool FullAudioAnalysis { get; set; } = true;
    public bool CrossStationAnalysis { get; set; } = true;
    public bool KeepCandidateAudit { get; set; } = true;

    // 1.4.38 – aparte planningsstandaarden per itemtype.
    // Muziek behoudt de volledige music-scheduling logica. Imaging-items (jingles,
    // sweepers, promo, liners, beds, ...) hoeven standaard niet te voldoen aan
    // artiest-/songrotatieregels die voor muziek bedoeld zijn.
    public bool MusicApplyArtistRules { get; set; } = true;
    public bool MusicApplyTrackRules { get; set; } = true;
    public bool MusicApplyMetadataFlowRules { get; set; } = true;
    public bool MusicApplyRotationExposureRules { get; set; } = true;

    public bool ImagingApplyArtistRules { get; set; } = false;
    public bool ImagingApplyTrackRules { get; set; } = false;
    public bool ImagingApplyMetadataFlowRules { get; set; } = false;
    public bool ImagingApplyRotationExposureRules { get; set; } = false;
    public bool ImagingRespectItemAvailability { get; set; } = true;
    public bool ImagingRespectItemMinimumRest { get; set; } = true;
    public bool ImagingRespectItemMaxPerHour { get; set; } = true;
    public bool PersistWaveformCache { get; set; } = true;
    public string WaveformCacheFolder { get; set; } = "";
    public int WaveformCacheBins { get; set; } = 12000;
    public bool AutoCueOnImport { get; set; } = true;
    public bool AutoLoudnessOnImport { get; set; } = true;
    // 1.4.56 – R128 playoutnormalisatie. De gemeten integrated loudness blijft
    // brondata; Rotation One berekent daarnaast een aparte mAirList-amplification.
    public double LoudnessTargetLufs { get; set; } = -16.0;
    public double LoudnessPeakCeilingDbfs { get; set; } = -1.0;
    public double LoudnessMaximumBoostDb { get; set; } = 12.0;
    public bool AutoCueOverwriteExisting { get; set; } = false;
    public double AutoCueThresholdDb { get; set; } = -42;
    public int AutoCueStartPaddingMs { get; set; } = 20;
    public int AutoCueEndPaddingMs { get; set; } = 100;
    public double AutoCueFadeOutSeconds { get; set; } = 5;
    public double AutoCueStartNextBeforeCueOutSeconds { get; set; } = 2;
    public double AutoCueOutroAnalysisSeconds { get; set; } = 45;
    public double AutoCueMinimumDropDb { get; set; } = 6;
    public double AutoCueDropMustPersistSeconds { get; set; } = 1.5;
    public double AutoCueMaximumStartNextBeforeCueOutSeconds { get; set; } = 20;
    public bool AutoCueHardEndDetection { get; set; } = true;
    public int AutoCueHardEndMaximumOverlapMs { get; set; } = 250;
    public bool AutoCueProtectFinalImpact { get; set; } = true;
    public bool AutoCueAllowReverbTailOverlap { get; set; } = true;

    // 1.4.74 – algemene playoutinstellingen voor ALLE gegenereerde hooks.
    // De hook zelf kan uit een hitlijst, Coming Up-template of handmatige hook komen;
    // de segue blijft hierdoor overal identiek en centraal instelbaar.
    public double HookGlobalFadeOutSeconds { get; set; } = 0.35;
    public double HookGlobalStartNextLeadSeconds { get; set; } = 0.75;
    public bool HookGlobalWriteStartNextToMmd { get; set; } = true;
    public bool HookGlobalWriteFadeOutFallbackToMmd { get; set; } = false;
    public bool HookGlobalInheritSourceGain { get; set; } = true;
    public bool HookGlobalRefreshMmdBeforeExport { get; set; } = true;

    // 1.4.75 – metadata-writeback. Rotation One houdt de companion MMD van zowel
    // lokale als bereikbare mAirList-bronbestanden bij. Voor MP3 kan daarnaast het
    // standaard ID3-metadata automatisch worden bijgewerkt.
    public bool AutoSyncMmdOnMetadataChange { get; set; } = true;
    public bool AutoSyncId3OnMetadataChange { get; set; } = true;
    public bool SyncOriginalMairListSourceFiles { get; set; } = true;
    // 1.4.81 – wanneer actief worden ook bestaande mAirListDB-songs met een bereikbare
    // companion MMD als TPI File-item (F) aangeboden. Zo leest mAirList de actuele MMD
    // opnieuw in zonder handmatige Re-read. Zet dit uit als behoud van de DB-ID in de
    // mAirList-playlist belangrijker is dan directe MMD-writeback.
    public bool ForceMmdMasterExportForMairListDbSongs { get; set; } = true;
    public bool RetryLockedFileTags { get; set; } = true;

    // 1.4.75 – universele werkruimtes. Kaarten en belangrijke lijsten/tijdlijnen
    // kunnen uit de hoofdinterface worden losgemaakt en op een tweede scherm worden gezet.
    public bool UniversalPanelPopoutEnabled { get; set; } = true;
    public bool DetachedPanelsOpenMaximized { get; set; } = true;
    // Legacy Spotify fields are kept only for backward compatibility with older .vmp files.
    public string SpotifyClientId { get; set; } = "";
    public string SpotifyClientSecret { get; set; } = "";
    public string DiscogsToken { get; set; } = "";
    public string LastFmApiKey { get; set; } = "";
    public string LastFmSharedSecret { get; set; } = "";
    public string MusicBrainzContact { get; set; } = "";
    public bool AutoOpenLastProject { get; set; } = true;
    public bool AutoSaveProjectOnClose { get; set; } = true;
    public bool BackupProjectOnClose { get; set; } = true;
    public List<PathMapping> PathMappings { get; set; } = new();
}

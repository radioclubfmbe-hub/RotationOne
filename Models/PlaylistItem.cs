namespace VersuzMusicPlanner.Models;
public sealed class PlaylistItem
{
    public long? SongId { get; set; }
    public DateTime Start { get; set; }
    public string Type { get; set; } = "Muziek";
    public string Artist { get; set; } = "";
    public string Title { get; set; } = "";
    public string Category { get; set; } = "";
    public string Station { get; set; } = "";
    public string Source { get; set; } = "Planner";
    // Voor items die rechtstreeks uit een externe TPI komen (reclame/regio).
    // Het originele audiopad blijft bewaard zodat export naar mAirList opnieuw
    // naar het echte bestand kan verwijzen in plaats van naar een placeholder.
    public string FileName { get; set; } = "";
    public int TrafficBlockNumber { get; set; }
    // Bloknummer van het Advertising-element in het Rotation One-uurtemplate.
    // TrafficBlockNumber blijft het B-nummer uit de externe advertentie-TPI.
    public int TemplateAdvertisingBlockNumber { get; set; }
    public DateTime? TrafficBlockStart { get; set; }
    public string TrafficSourceFile { get; set; } = "";
    public TimeSpan Duration { get; set; }
    public bool Locked { get; set; }
    public string Notes { get; set; } = "";
    public string PresenterText { get; set; } = "";
    public string DjNotes { get; set; } = "";
    public string IntroText { get; set; } = "";
    public string OutroText { get; set; } = "";
    public string ListName { get; set; } = "";
    public int? ListKey { get; set; }
    public int? ListOrder { get; set; }
    public bool IsListItem { get; set; }
    public string ListKeyText => ListKey.HasValue ? $"#{ListKey.Value}" : "";
    public double FadeInSeconds { get; set; }
    public double FadeOutSeconds { get; set; }
    public double OverlapSeconds { get; set; }
    public double StartNextOffsetSeconds { get; set; }
    public double GainDb { get; set; }
    public bool Muted { get; set; }
    public bool Solo { get; set; }
    public bool IsSweeper { get; set; }
    public double SweeperDuckDb { get; set; } = -8;
    // Positie van de sweeper relatief aan de songintro waarover hij speelt.
    // Zo kan de afspeelvolgorde song -> sweeper behouden blijven, ook wanneer
    // Start Next de echte starttijd van de nieuwe song opnieuw berekent.
    public double SweeperBedOffsetSeconds { get; set; }
    public string TransitionCurve { get; set; } = "Lineair";
    public string StartText => Start.ToString("HH:mm:ss");
    public string DurationText => Duration.ToString(@"mm\:ss");
    public string LockText => Locked ? "Vast" : "Planbaar";
    public bool IsPlanningError { get; set; }
    public string ErrorReason { get; set; } = "";
    public string ErrorLocation { get; set; } = "";
    public string PlanningBlockName { get; set; } = "";
    public int PlanningBlockNumber { get; set; }
    public int PlanningPositionOrder { get; set; }
    public string PlanningIncludeFolders { get; set; } = "";
    // Context van de muziekpositie (bv. FirstMusic / AfterAdvertising / Normal).
    // Wordt gebruikt om dezelfde song niet telkens op dezelfde klok-/pubpositie te plannen.
    public string PlanningContext { get; set; } = "";

    // 1.5.04 – logisch extern item voor nieuws/opgenomen shows. Rotation One bewaart
    // de planningsinformatie; Playout One kan vlak voor uitzending de bron opnieuw resolven.
    public string ExternalProfileId { get; set; } = "";
    public string ExternalKind { get; set; } = "";
    public string ExternalStatus { get; set; } = "";
    public string ExternalSourceFolder { get; set; } = "";
    public string ExternalFilePattern { get; set; } = "";
    public bool ExternalUseNewestFile { get; set; }
    public bool ExternalResolveAtPlayout { get; set; }
    public int ExternalMaxAgeMinutes { get; set; }
    public int ExternalPreloadMinutes { get; set; }
    public int ExternalPollSeconds { get; set; }
    public string ExternalFallbackMode { get; set; } = "";
    public string ExternalFallbackFileName { get; set; } = "";
    public string ExternalDjName { get; set; } = "";
    public string ExternalRdsText { get; set; } = "";
    public DateTime? ExternalTargetDate { get; set; }
    public int ExternalExpectedDurationSeconds { get; set; }
}

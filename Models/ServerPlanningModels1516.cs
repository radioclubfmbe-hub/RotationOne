using System;
using System.Collections.Generic;

namespace VersuzMusicPlanner.Models;

public class ServerPlanningJobRequest1516
{
    public string Kind { get; set; } = "Hour"; // Hour / Day / Range / Period / MultiStation
    public string Station { get; set; } = "";
    public List<string> Stations { get; set; } = new();
    public DateTime StartDate { get; set; } = DateTime.Today;
    public DateTime EndDate { get; set; } = DateTime.Today;
    public int StartHour { get; set; }
    public int EndHour { get; set; } = 23;
    // 1.5.35: 0 = projectstandaard; web kan per job expliciet 1..50 playlistvarianten kiezen.
    public int PlaylistVersions { get; set; }
    public bool ReplaceExisting { get; set; } = true;
    public string RequestedBy { get; set; } = "";
    public string ProjectPath { get; set; } = "";
}

public sealed class ServerPlanningJob1516 : ServerPlanningJobRequest1516
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Status { get; set; } = "Queued"; // Queued / Running / Completed / Failed / Cancelled
    public int ProgressPercent { get; set; }
    public string Detail { get; set; } = "Wacht op serverplanner";
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public DateTime? StartedUtc { get; set; }
    public DateTime? FinishedUtc { get; set; }
    public string Error { get; set; } = "";
    public string ResultFile { get; set; } = "";
    // 1.5.34: elke job plant tegen één vaste projectsnapshot. Andere gebruikers mogen
    // intussen verder opslaan; alleen de berekende playlisturen worden nadien gemerged.
    public string SnapshotRevision { get; set; } = "";
    public DateTime? SnapshotUtc { get; set; }
    public string ProjectRevisionBeforePublish { get; set; } = "";
    public string PublishedRevision { get; set; } = "";
    public bool ProjectChangedDuringPlanning { get; set; }
    public int PublishedHours { get; set; }
    public int SkippedConflictHours { get; set; }
    public List<string> ConflictHours { get; set; } = new();
    public Dictionary<string, string> TargetHourRevisions { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    // 1.5.41 diagnostics/retry state from RotationOne.Server.
    public int AttemptCount { get; set; }
    public int RetryCount { get; set; }
    public DateTime? NextRetryUtc { get; set; }
    public DateTime? LastFailureUtc { get; set; }
    public string LastFailureStage { get; set; } = "";
    public int LastAttemptProgressPercent { get; set; }
    // 1.5.42: veilige uurcheckpointstatus. Dit is voortgangs-/diagnostische metadata;
    // de plannerregels zelf blijven via de rolling planning history actief.
    public int CheckpointHoursSaved { get; set; }
    public int CheckpointHoursTotal { get; set; }
    public int CheckpointDaysCompleted { get; set; }
    public int CheckpointDaysTotal { get; set; }
    public int ResumedCheckpointHours { get; set; }
    public string LastCheckpoint { get; set; } = "";
    // 1.5.47: alleen door RotationOne.Server gebruikt voor geïsoleerde parallelle station-workers.
    // 0 = projectinstelling; anders begrenst iedere shard zijn eigen candidate/rule parallelisme.
    public int PlannerCpuCoresOverride1547 { get; set; }
}

public sealed class ServerProjectState1534
{
    public string Revision { get; set; } = "";
    public bool PlanningBusy { get; set; }
    public ServerPlanningJob1516? CurrentPlanningJob { get; set; }
    public int ActiveSessions { get; set; }
    public int ActiveUsers { get; set; }
    public DateTime Utc { get; set; }
}

public sealed class ServerPlanningWorkerResult1516
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
    public int PlannedHours { get; set; }
    public int PlannedDays { get; set; }
    public int CheckpointHours { get; set; }
}

// 1.5.22: compacte playlistrefresh na een serverjob. Hierdoor hoeft geen enkele client
// na één gepland uur opnieuw het volledige 250+ MB .vmp-project te downloaden/deserialiseren.
public sealed class ServerPlanningRefresh1519
{
    public string Revision { get; set; } = "";
    public List<ServerPlanningHour1519> Hours { get; set; } = new();
}

public sealed class ServerPlanningHour1519
{
    public DateTime HourStart { get; set; }
    public string Station { get; set; } = "";
    public string TemplateName { get; set; } = "";
    public string MusicTemplateName { get; set; } = "";
    public string TransitionTemplateName { get; set; } = "";
    public int BoundaryMinute { get; set; } = 58;
    public bool ForceNextHour { get; set; } = true;
    public string Command { get; set; } = "NEXT HOUR";
    public List<ServerPlanningItem1519> Items { get; set; } = new();
}

public sealed class ServerPlanningItem1519
{
    public long? SongId { get; set; }
    public DateTime Start { get; set; }
    public string Type { get; set; } = "Muziek";
    public string Artist { get; set; } = "";
    public string Title { get; set; } = "";
    public string Category { get; set; } = "";
    public string Station { get; set; } = "";
    public string Source { get; set; } = "Planner";
    public string FileName { get; set; } = "";
    public int TrafficBlockNumber { get; set; }
    public int TemplateAdvertisingBlockNumber { get; set; }
    public DateTime? TrafficBlockStart { get; set; }
    public string TrafficSourceFile { get; set; } = "";
    public double DurationSeconds { get; set; }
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
    public double FadeInSeconds { get; set; }
    public double FadeOutSeconds { get; set; }
    public double OverlapSeconds { get; set; }
    public double StartNextOffsetSeconds { get; set; }
    public double GainDb { get; set; }
    public bool Muted { get; set; }
    public bool Solo { get; set; }
    public bool IsSweeper { get; set; }
    public double SweeperDuckDb { get; set; } = -8;
    public double SweeperBedOffsetSeconds { get; set; }
    public string TransitionCurve { get; set; } = "Lineair";
    public bool IsPlanningError { get; set; }
    public string ErrorReason { get; set; } = "";
    public string ErrorLocation { get; set; } = "";
    public string PlanningBlockName { get; set; } = "";
    public int PlanningBlockNumber { get; set; }
    public int PlanningPositionOrder { get; set; }
    public string PlanningIncludeFolders { get; set; } = "";
    public string PlanningContext { get; set; } = "";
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

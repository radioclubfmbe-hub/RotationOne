namespace VersuzMusicPlanner.Models;

public sealed class RotationAnalysisRow
{
    public string Category { get; set; } = "";
    public int Songs { get; set; }
    public int PlannedSlots { get; set; }
    public double AverageHours { get; set; }
    public double MinimumHours { get; set; }
    public double MaximumHours { get; set; }
    public string Risk { get; set; } = "";
}

public sealed class ScheduleAlternativeRow
{
    public long SongId { get; set; }
    public string Artist { get; set; } = "";
    public string Title { get; set; } = "";
    public string Category { get; set; } = "";
    public double Score { get; set; }
    public string Decision { get; set; } = "";
    public string Reasons { get; set; } = "";
}

public sealed class ConflictRow
{
    public DateTime When { get; set; }
    public string Severity { get; set; } = "Waarschuwing";
    public string Rule { get; set; } = "";
    public string Item { get; set; } = "";
    public string Problem { get; set; } = "";
    public string Suggestion { get; set; } = "";
    public bool Fixed { get; set; }
    public string WhenText => When.ToString("dd/MM/yyyy HH:mm:ss");
}

public sealed class PlaylistVersionInfo
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public string CreatedBy { get; set; } = "";
    public string Station { get; set; } = "";
    public DateTime Date { get; set; }
    public string Name { get; set; } = "";
    public string Status { get; set; } = "Concept";
    public string ApprovedBy { get; set; } = "";
    public DateTime? ApprovedAt { get; set; }
    public int ItemCount { get; set; }
    public double Score { get; set; }
    // SHA-256 van de exacte playlist + mixdata op het moment van vastleggen.
    // Als de planning na goedkeuring nog verandert, is de dag niet langer export-goedgekeurd.
    public string PlanningFingerprint { get; set; } = "";
    public List<PlaylistVersionItem> Items { get; set; } = new();
    public string CreatedText => CreatedAt.ToString("dd/MM/yyyy HH:mm");
}

public sealed class PlaylistVersionItem
{
    public DateTime Start { get; set; }
    public long? SongId { get; set; }
    public string Type { get; set; } = "";
    public string Artist { get; set; } = "";
    public string Title { get; set; } = "";
    public string Category { get; set; } = "";
    public double DurationSeconds { get; set; }
    public bool Locked { get; set; }
    public string PresenterText { get; set; } = "";
    public double FadeInSeconds { get; set; }
    public double FadeOutSeconds { get; set; }
    public double OverlapSeconds { get; set; }
    public double StartNextOffsetSeconds { get; set; }
    public double GainDb { get; set; }
    public bool IsSweeper { get; set; }
    public double SweeperDuckDb { get; set; } = -8;
    public double SweeperBedOffsetSeconds { get; set; }
    public string TransitionCurve { get; set; } = "Lineair";
    public List<PlaylistVersionCueMarker> CueMarkers { get; set; } = new();
}

public sealed class PlaylistVersionCueMarker
{
    public string Name { get; set; } = "";
    public double Seconds { get; set; }
    public string Source { get; set; } = "";
}

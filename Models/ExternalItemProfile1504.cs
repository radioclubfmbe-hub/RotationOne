using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace VersuzMusicPlanner.Models;

/// <summary>
/// 1.5.04 – een logisch extern radio-item. Rotation One plant het item; Playout One
/// mag de daadwerkelijke audio vlak voor uitzending opnieuw resolven.
/// </summary>
public sealed class ExternalItemProfile1504
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "Nieuwe externe bron";
    public string Kind { get; set; } = "Nieuws"; // Nieuws / Opgenomen show / Extern audio
    public string StationName { get; set; } = "Alle zenders";
    public bool Enabled { get; set; } = true;

    public string SourceFolder { get; set; } = "";
    public string FilePattern { get; set; } = "";
    public bool UseNewestMatchingFile { get; set; }

    // Plannerreserve. Als de echte audio al bestaat, mag de werkelijke duur worden gebruikt.
    public int ExpectedDurationSeconds { get; set; } = 180;
    public int MinimumDurationSeconds { get; set; } = 20;
    public int MaximumDurationSeconds { get; set; } = 900;

    // Vooral voor nieuws/weer: oud materiaal mag niet per ongeluk opnieuw uitgezonden worden.
    public bool ValidateFreshness { get; set; } = true;
    public int MaxAgeMinutes { get; set; } = 30;

    // Playout One contract.
    public bool ResolveAtPlayout { get; set; } = true;
    public bool AllowPlanBeforeFileExists { get; set; } = true;
    public int PreloadMinutes { get; set; } = 5;
    public int PollSeconds { get; set; } = 60;
    public string FallbackMode { get; set; } = "Normale muziek";
    public string FallbackFileName { get; set; } = "";
    public string RdsText { get; set; } = "";
    public string Notes { get; set; } = "";

    // Voor opgenomen shows. Elke week kan per weekdag automatisch een andere DJ uit
    // de komma-lijst gekozen worden. Daardoor kun je bv. maandag A,B,C laten roteren.
    public DateTime RotationAnchorDate { get; set; } = new DateTime(2026, 1, 5);
    public List<ShowDayRotation1504> ShowDays { get; set; } = new();

    [JsonIgnore]
    public bool IsNews => Kind.Equals("Nieuws", StringComparison.OrdinalIgnoreCase);
    [JsonIgnore]
    public bool IsRecordedShow => Kind.Equals("Opgenomen show", StringComparison.OrdinalIgnoreCase);
    [JsonIgnore]
    public string TypeDisplay => Kind;
    [JsonIgnore]
    public string SourceDisplay => string.IsNullOrWhiteSpace(SourceFolder)
        ? "Nog geen bronmap"
        : $"{SourceFolder} • {(UseNewestMatchingFile ? "nieuwste " : "patroon ")}{FilePattern}";
    [JsonIgnore]
    public string Summary => IsRecordedShow
        ? $"{StationName} • {ShowDays.Count(x => x.Enabled)} dag(en) • {Math.Max(1, ExpectedDurationSeconds / 60)} min"
        : $"{StationName} • max {Math.Max(1, MaxAgeMinutes)} min oud • {Math.Max(1, ExpectedDurationSeconds / 60)} min reserve";
}

public sealed class ShowDayRotation1504
{
    public DayOfWeek Day { get; set; }
    public bool Enabled { get; set; } = true;
    public int StartHour { get; set; } = 20;
    public int StartMinute { get; set; }
    public int TargetDurationMinutes { get; set; } = 60;
    // 1.5.22: vaste DJ-keuze via dropdown. Leeg = behoud de bestaande weekrotatie.
    public Guid? SelectedDjId { get; set; }
    public string DjRotationCsv { get; set; } = "";

    [JsonIgnore]
    public string DayText => Day switch
    {
        DayOfWeek.Monday => "Maandag",
        DayOfWeek.Tuesday => "Dinsdag",
        DayOfWeek.Wednesday => "Woensdag",
        DayOfWeek.Thursday => "Donderdag",
        DayOfWeek.Friday => "Vrijdag",
        DayOfWeek.Saturday => "Zaterdag",
        _ => "Zondag"
    };
    [JsonIgnore]
    public string TimeText => $"{Math.Clamp(StartHour, 0, 23):00}:{Math.Clamp(StartMinute, 0, 59):00}";
}

public sealed class ExternalDjProfile1504
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "Nieuwe DJ";
    public string RdsName { get; set; } = "";
    // Legacy submap onder de show-bronmap. Blijft bestaan voor oude projecten.
    public string FolderName { get; set; } = "";
    // 1.5.22: een DJ mag een volledig eigen aanlevermap hebben.
    public string SourceFolder { get; set; } = "";
    public string FilePattern { get; set; } = "*.mp3";
    public bool UseNewestMatchingFile { get; set; } = true;
    public bool Active { get; set; } = true;
    public string Notes { get; set; } = "";
}

public sealed class ExternalReadinessRow1504
{
    public DateTime Date { get; set; }
    public string Time { get; set; } = "";
    public string Profile { get; set; } = "";
    public string Kind { get; set; } = "";
    public string Dj { get; set; } = "";
    public string Status { get; set; } = "";
    public string File { get; set; } = "";
    public string Duration { get; set; } = "";
    public string DateText => Date.ToString("ddd dd/MM");
}

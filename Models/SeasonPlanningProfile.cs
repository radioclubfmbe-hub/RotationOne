using System.Text.Json.Serialization;

namespace VersuzMusicPlanner.Models;

public sealed class SeasonPlanningProfile
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "Nieuw seizoen";
    public string Station { get; set; } = "Alle zenders";
    public bool Enabled { get; set; } = true;
    public bool RepeatsYearly { get; set; } = true;
    public DateTime StartDate { get; set; } = new(DateTime.Today.Year, 5, 15);
    public DateTime EndDate { get; set; } = new(DateTime.Today.Year, 9, 15);
    public int FadeInDays { get; set; }
    public int FadeOutDays { get; set; }

    // Ondersteunde bronnen: Alle muziek, Map, Categorie, Genre, Mood, Era, Taal.
    public string SourceType { get; set; } = "Map";
    public string SourceValue { get; set; } = "";

    // Boost in seizoen, Minder in seizoen, Alleen in seizoen, Blokkeren in seizoen.
    public string EffectMode { get; set; } = "Boost in seizoen";
    public int StrengthPercent { get; set; } = 50;
    public int MaximumPerHour { get; set; }
    public int MinimumSeparationMinutes { get; set; }

    [JsonIgnore]
    public string PeriodText => RepeatsYearly
        ? $"jaarlijks {StartDate:dd/MM} → {EndDate:dd/MM}"
        : $"{StartDate:dd/MM/yyyy} → {EndDate:dd/MM/yyyy}";

    [JsonIgnore]
    public string SourceText => SourceType.Equals("Alle muziek", StringComparison.OrdinalIgnoreCase)
        ? "Alle muziek"
        : $"{SourceType}: {SourceValue}";

    [JsonIgnore]
    public string Summary => $"{PeriodText} • {SourceText} • {EffectMode}";
}

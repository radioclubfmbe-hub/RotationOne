namespace VersuzMusicPlanner.Models;

public sealed class VisualTemplateAssignment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string StationName { get; set; } = "";
    public DayOfWeek Day { get; set; }
    public string DayName { get; set; } = "";
    public int Hour { get; set; }
    public string PlaylistTemplate { get; set; } = "";
    public string MusicTemplate { get; set; } = "";
    public string TransitionTemplate { get; set; } = "";
    public string ClockName { get; set; } = "";
    public int BoundaryMinute { get; set; } = 58;
    public bool ForceNextHour { get; set; } = true;
    public string Notes { get; set; } = "";
    public string DayText => !string.IsNullOrWhiteSpace(DayName) ? DayName : Day switch { DayOfWeek.Monday => "Maandag", DayOfWeek.Tuesday => "Dinsdag", DayOfWeek.Wednesday => "Woensdag", DayOfWeek.Thursday => "Donderdag", DayOfWeek.Friday => "Vrijdag", DayOfWeek.Saturday => "Zaterdag", _ => "Zondag" };
    public string HourText => $"{Hour:00}:00";
    public string CellText => $"{Hour:00}:00  {ClockName}";
}

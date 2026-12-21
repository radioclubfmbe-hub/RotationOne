namespace VersuzMusicPlanner.Models;

public sealed class JinglePlanningProfile
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public bool Enabled { get; set; } = true;
    public string Name { get; set; } = "Nieuwe jingleplanning";
    public string Station { get; set; } = "Alle";
    // "Alle" = algemene imaginglaag. Een specifieke uur- of muziektemplatenaam
    // maakt een tweede programmalaag mogelijk die tegelijk met de algemene laag draait.
    public string ProgramOrTemplate { get; set; } = "Alle";
    public string DaysCsv { get; set; } = "Ma,Di,Wo,Do,Vr,Za,Zo";
    public int StartHour { get; set; } = 0;
    public int EndHour { get; set; } = 24;
    public int EveryNSongs { get; set; } = 2;
    public int MinimumRestMinutes { get; set; } = 45;
    public string SelectionMode { get; set; } = "Automatisch volgens itemregels";
    public string Reference { get; set; } = "";
    public List<string> References { get; set; } = new();
    public bool Locked { get; set; } = false;

    public bool Applies(DateTime when, string station) => Applies(when, station, "", "");

    public bool Applies(DateTime when, string station, string hourTemplate, string musicTemplate)
    {
        if (!Enabled) return false;
        if (!string.Equals(Station, "Alle", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(Station, station, StringComparison.OrdinalIgnoreCase)) return false;
        var program = string.IsNullOrWhiteSpace(ProgramOrTemplate) ? "Alle" : ProgramOrTemplate.Trim();
        if (!program.Equals("Alle", StringComparison.OrdinalIgnoreCase)
            && !program.Equals(hourTemplate ?? "", StringComparison.OrdinalIgnoreCase)
            && !program.Equals(musicTemplate ?? "", StringComparison.OrdinalIgnoreCase)) return false;
        var day = when.DayOfWeek switch
        {
            DayOfWeek.Monday => "Ma", DayOfWeek.Tuesday => "Di", DayOfWeek.Wednesday => "Wo",
            DayOfWeek.Thursday => "Do", DayOfWeek.Friday => "Vr", DayOfWeek.Saturday => "Za", _ => "Zo"
        };
        var days = (DaysCsv ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (days.Length > 0 && !days.Contains(day, StringComparer.OrdinalIgnoreCase)) return false;
        var start = Math.Clamp(StartHour, 0, 23);
        var end = Math.Clamp(EndHour, 0, 24);
        return start == end || (start < end ? when.Hour >= start && when.Hour < end : when.Hour >= start || when.Hour < end);
    }
}

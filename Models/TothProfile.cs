namespace VersuzMusicPlanner.Models;
public sealed class TothProfile
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public bool Enabled { get; set; } = true;
    public string Name { get; set; } = "Nieuwe TOTH-regel";
    public string Station { get; set; } = "Alle";
    public string ProgramOrTemplate { get; set; } = "Alle";
    public string DaysCsv { get; set; } = "Ma,Di,Wo,Do,Vr,Za,Zo";
    public int StartHour { get; set; } = 0;
    public int EndHour { get; set; } = 24;
    public string ItemType { get; set; } = "Jingle";
    public bool IsLastMinute { get; set; }
    public bool OverrideNormal { get; set; }
    public DateTime? EffectiveDate { get; set; }
    public DateTime? EndDate { get; set; }
    public string ExactHoursCsv { get; set; } = "";
    public string Reference { get; set; } = "";
    public int OffsetSeconds { get; set; } = 0;
    public bool Locked { get; set; } = true;
    public bool Applies(DateTime when, string station, string template)
    {
        if (!Enabled) return false;
        if (EffectiveDate.HasValue && when.Date < EffectiveDate.Value.Date) return false;
        if (EndDate.HasValue && when.Date > EndDate.Value.Date) return false;
        var exactHours = (ExactHoursCsv ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(x => int.TryParse(x, out var h) ? h : -1).Where(x => x >= 0 && x <= 23).ToHashSet();
        if (exactHours.Count > 0 && !exactHours.Contains(when.Hour)) return false;
        if (!string.Equals(Station, "Alle", StringComparison.OrdinalIgnoreCase) && !string.Equals(Station, station, StringComparison.OrdinalIgnoreCase)) return false;
        if (!string.Equals(ProgramOrTemplate, "Alle", StringComparison.OrdinalIgnoreCase) && !string.Equals(ProgramOrTemplate, template, StringComparison.OrdinalIgnoreCase)) return false;
        var day = when.DayOfWeek switch { DayOfWeek.Monday => "Ma", DayOfWeek.Tuesday => "Di", DayOfWeek.Wednesday => "Wo", DayOfWeek.Thursday => "Do", DayOfWeek.Friday => "Vr", DayOfWeek.Saturday => "Za", _ => "Zo" };
        var days=(DaysCsv??"").Split(',', StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
        if(days.Length>0 && !days.Contains(day,StringComparer.OrdinalIgnoreCase)) return false;
        var s=Math.Clamp(StartHour,0,23); var e=Math.Clamp(EndHour,0,24);
        return s==e || (s<e ? when.Hour>=s && when.Hour<e : when.Hour>=s || when.Hour<e);
    }
}

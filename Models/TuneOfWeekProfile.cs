namespace VersuzMusicPlanner.Models;

public sealed class TuneOfWeekProfile
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public bool Enabled { get; set; } = true;
    public string Name { get; set; } = "Nieuwe Tune of the Week";
    public string Station { get; set; } = "Alle";
    public DateTime StartDate { get; set; } = DateTime.Today;
    public DateTime EndDate { get; set; } = DateTime.Today.AddDays(6);
    public string DaysCsv { get; set; } = "Ma,Di,Wo,Do,Vr,Za,Zo";
    // Legacyvelden blijven bestaan zodat oudere .vmp-projecten zonder dataverlies openen.
    // Vanaf 1.4.29 bepaalt de normale song/stationsrotatie wanneer de Tune opnieuw aan de beurt is.
    public string ExactHoursCsv { get; set; } = "";
    public int PlaysPerDay { get; set; } = 3;
    public string SongReference { get; set; } = "";
    public string JingleReference { get; set; } = "";
    public string SourceFolderReference { get; set; } = "";
    public bool Locked { get; set; } = true;

    public bool Applies(DateTime when, string station)
    {
        if (!Enabled || when.Date < StartDate.Date || when.Date > EndDate.Date) return false;
        if (!string.Equals(Station, "Alle", StringComparison.OrdinalIgnoreCase) && !string.Equals(Station, station, StringComparison.OrdinalIgnoreCase)) return false;
        var day = when.DayOfWeek switch { DayOfWeek.Monday => "Ma", DayOfWeek.Tuesday => "Di", DayOfWeek.Wednesday => "Wo", DayOfWeek.Thursday => "Do", DayOfWeek.Friday => "Vr", DayOfWeek.Saturday => "Za", _ => "Zo" };
        var days = (DaysCsv ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return days.Length == 0 || days.Contains(day, StringComparer.OrdinalIgnoreCase);
    }

    public HashSet<int> GetHours()
    {
        var exact = (ExactHoursCsv ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(x => int.TryParse(x, out var h) ? h : -1).Where(x => x is >= 0 and <= 23).ToHashSet();
        if (exact.Count > 0) return exact;
        var count = Math.Clamp(PlaysPerDay, 1, 12);
        if (count == 1) return new HashSet<int> { 12 };
        var result = new HashSet<int>();
        for (var i = 0; i < count; i++) result.Add((int)Math.Round(7 + i * (14.0 / (count - 1))));
        return result;
    }
}

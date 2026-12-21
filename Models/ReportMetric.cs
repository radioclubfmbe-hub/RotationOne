namespace VersuzMusicPlanner.Models;
public sealed class ReportMetric
{
    public string Category { get; set; } = "";
    public int Songs { get; set; }
    public int PlannedPlays { get; set; }
    public double AverageRotationHours { get; set; }
    public string Status { get; set; } = "OK";
}

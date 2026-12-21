namespace VersuzMusicPlanner.Models;
public sealed class PlanningIssue
{
    public DateTime When { get; set; }
    public string Severity { get; set; } = "Info";
    public string Rule { get; set; } = "";
    public string Song { get; set; } = "";
    public string Message { get; set; } = "";
    public string WhenText => When.ToString("dd/MM HH:mm:ss");
}

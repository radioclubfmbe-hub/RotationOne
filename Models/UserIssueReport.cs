using System;

namespace VersuzMusicPlanner.Models;

public sealed class UserIssueReport
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;
    public string ReportedBy { get; set; } = "";
    public string AppVersion { get; set; } = "";
    public string MachineName { get; set; } = Environment.MachineName;
    public string Station { get; set; } = "";
    public string Module { get; set; } = "Algemeen";
    public string Severity { get; set; } = "Normaal";
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string StepsToReproduce { get; set; } = "";
    public string ExpectedResult { get; set; } = "";
    public string ActualResult { get; set; } = "";
    public string AttachmentPath { get; set; } = "";
    public string Status { get; set; } = "Nieuw";
    public string FollowUpNote { get; set; } = "";

    public string CreatedLocalText => CreatedUtc.ToLocalTime().ToString("dd/MM/yyyy HH:mm");
}

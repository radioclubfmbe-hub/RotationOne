namespace VersuzMusicPlanner.Models;

public sealed class SchedulerProject
{
    public ProjectSettings Settings { get; set; } = new();
    public List<SchedulerRule> Rules { get; set; } = new();
    public List<FolderInfo> Folders { get; set; } = new();
    public List<TemplateAssignment> Assignments { get; set; } = new();
    public List<ClockTemplate> Clocks { get; set; } = new();
    public List<VisualTemplateAssignment> VisualAssignments { get; set; } = new();
    public List<StationSongProfile> StationProfiles { get; set; } = new();
}

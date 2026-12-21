namespace VersuzMusicPlanner.Models;

public sealed class TemplateAssignment
{
    public long Id { get; set; }
    public TemplateKind Kind { get; set; }
    public long TemplateId { get; set; }
    public string TemplateName { get; set; } = "";
    public long? StationId { get; set; }
    public string StationName { get; set; } = "Alle / onbekend";
    public string Schedule { get; set; } = "";
    public string SourceTable { get; set; } = "";
    public string RawDetails { get; set; } = "";
    public string KindText => Kind switch
    {
        TemplateKind.Music => "Muziek",
        TemplateKind.Playlist => "Playlist",
        TemplateKind.Transition => "Overgang",
        _ => Kind.ToString()
    };
}

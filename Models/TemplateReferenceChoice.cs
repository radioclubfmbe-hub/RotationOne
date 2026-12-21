namespace VersuzMusicPlanner.Models;

public sealed class TemplateReferenceChoice
{
    public string Type { get; set; } = "";
    public string Value { get; set; } = "";
    public string Display { get; set; } = "";
    public string SearchText { get; set; } = "";
    public string ExternalId { get; set; } = "";
    public override string ToString() => Display;
}

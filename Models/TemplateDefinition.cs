namespace VersuzMusicPlanner.Models;

public enum TemplateKind
{
    Music,
    Playlist,
    Transition
}

public sealed class ImportedTemplateItem
{
    public int BlockNumber { get; set; } = 1;
    public int Order { get; set; }
    public string ElementType { get; set; } = "Item";
    public string Reference { get; set; } = "";
    public long? FolderId { get; set; }
    public long? ItemId { get; set; }
    public long? TemplateId { get; set; }
    public int TargetMinute { get; set; }
    public string Timing { get; set; } = "Volgorde";
    public string Raw { get; set; } = "";
}

public sealed class TemplateDefinition
{
    public long Id { get; set; }
    public TemplateKind Kind { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string SourceTable { get; set; } = "";
    public int AssignmentCount { get; set; }
    public string RawDetails { get; set; } = "";
    public string RawXml { get; set; } = "";
    public long? ContainerId { get; set; }
    public List<string> ImportedPositions { get; set; } = new();
    public List<ImportedTemplateItem> ImportedItems { get; set; } = new();

    public string KindText => Kind switch
    {
        TemplateKind.Music => "Muziektemplate",
        TemplateKind.Playlist => "Playlisttemplate",
        TemplateKind.Transition => "Overgangstemplate",
        _ => Kind.ToString()
    };
}

namespace VersuzMusicPlanner.Models;
public enum OccurrenceKind { History, Future }
public sealed class PlayOccurrence
{
    public DateTime When { get; set; }
    public string Station { get; set; } = "";
    public string Source { get; set; } = "";
    public OccurrenceKind Kind { get; set; }
    public string TypeText => Kind == OccurrenceKind.History ? "Gespeeld" : "Gepland";
    public string WhenText => When.ToString("dd/MM/yyyy HH:mm:ss");
}

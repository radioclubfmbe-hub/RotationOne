using System.Collections.ObjectModel;
namespace VersuzMusicPlanner.Models;

public sealed class MusicBlockTemplate
{
    public long Id { get; set; } = -DateTime.Now.Ticks;
    public string Name { get; set; } = "Nieuw muziekblok";
    public string StationName { get; set; } = "Alle zenders";
    public string Description { get; set; } = "";
    public ObservableCollection<MusicBlockPosition> Positions { get; } = new();
    public string Summary => $"{Positions.Count} posities";
}

public sealed class MusicBlockPosition
{
    public int BlockNumber { get; set; } = 1;
    public long? FolderId { get; set; }
    public int Order { get; set; }
    public string IncludeFolders { get; set; } = "";
    public string AlternativeFolders { get; set; } = "";
    public string ExcludeFolders { get; set; } = "";
    public int Weight { get; set; } = 100;
    public int MinEnergy { get; set; } = 1;
    public int MaxEnergy { get; set; } = 5;
    public int MaxDurationSeconds { get; set; } = 300;
    public bool Optional { get; set; }
    public string Notes { get; set; } = "";
}

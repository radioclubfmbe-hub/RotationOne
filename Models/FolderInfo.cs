using System.Collections.ObjectModel;
namespace VersuzMusicPlanner.Models;

public sealed class FolderInfo
{
    public long Id { get; set; }
    public long? ParentId { get; set; }
    public string Name { get; set; } = "";
    public string ParentName { get; set; } = "";
    public string FullPath { get; set; } = "";
    public int SongCount { get; set; }
    public bool IsSchedulingCategory { get; set; } = true;
    public int TargetRotationMinutes { get; set; } = 240;
    public int Priority { get; set; } = 50;
    public string Notes { get; set; } = "";
    public ObservableCollection<FolderInfo> Children { get; } = new();
    public string DisplayName => $"{Name} ({SongCount})";
}

using System.Collections.ObjectModel;

namespace VersuzMusicPlanner.Models;

public sealed class HourBlock
{
    public DateTime HourStart { get; set; }
    public string Station { get; set; } = "";
    public string TemplateName { get; set; } = "Niet toegewezen";
    public string MusicTemplateName { get; set; } = "Niet toegewezen";
    public string TransitionTemplateName { get; set; } = "Niet toegewezen";
    public int BoundaryMinute { get; set; } = 58;
    public bool ForceNextHour { get; set; } = true;
    public string Command { get; set; } = "NEXT HOUR";
    public ObservableCollection<PlaylistItem> Items { get; } = new();
    public string HourText => HourStart.ToString("HH:00");
    public string BoundaryText => $"xx:{BoundaryMinute:00}";
    public TimeSpan PlannedDuration => TimeSpan.FromSeconds(Items.Sum(x => x.Duration.TotalSeconds));
    public string PlannedDurationText => PlannedDuration.ToString(@"mm\:ss");
}

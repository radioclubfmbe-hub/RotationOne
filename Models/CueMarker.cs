namespace VersuzMusicPlanner.Models;
public sealed class CueMarker
{
    public string Name { get; set; } = "Cue In";
    public double Seconds { get; set; }
    public string Source { get; set; } = "Lokaal";
    public string TimeText => TimeSpan.FromSeconds(Math.Max(0, Seconds)).ToString(@"mm\:ss\.fff");
}

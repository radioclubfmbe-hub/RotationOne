namespace VersuzMusicPlanner.Models;
public sealed class MixSnapshot
{
    public long? SongId { get; set; }
    public DateTime Start { get; set; }
    public double FadeInSeconds { get; set; }
    public double FadeOutSeconds { get; set; }
    public double OverlapSeconds { get; set; }
    public double StartNextOffsetSeconds { get; set; }
    public double GainDb { get; set; }
    public bool Muted { get; set; }
    public bool Solo { get; set; }
    public string TransitionCurve { get; set; } = "Lineair";
}

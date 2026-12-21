namespace VersuzMusicPlanner.Models;
public sealed class StationProfileRow
{
    public Song Song { get; set; } = new();
    public StationSongProfile Profile { get; set; } = new();
    public string SongArtist => Song.Artist;
    public string SongTitle => Song.Title;
    public bool Active { get => Profile.Active; set => Profile.Active = value; }
    public string PrimaryCategory { get => Profile.PrimaryCategory; set => Profile.PrimaryCategory = value; }
    public int Priority { get => Profile.Priority; set => Profile.Priority = value; }
    public int TargetRotationMinutes { get => Profile.TargetRotationMinutes; set => Profile.TargetRotationMinutes = value; }
    public int Energy { get => Profile.Energy; set => Profile.Energy = value; }
}

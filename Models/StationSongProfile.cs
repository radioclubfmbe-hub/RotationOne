namespace VersuzMusicPlanner.Models;

public sealed class StationSongProfile
{
    public long SongId { get; set; }
    public string StationName { get; set; } = "";
    public bool Active { get; set; } = true;
    public string PrimaryCategory { get; set; } = "";
    public int Priority { get; set; } = 50;
    public int TargetRotationMinutes { get; set; } = 240;
    public int MinimumRotationMinutes { get; set; } = 120;
    public int MaximumRotationMinutes { get; set; } = 480;
    public int StartHour { get; set; }
    public int EndHour { get; set; } = 24;
    public int Energy { get; set; } = 3;
    public string Mood { get; set; } = "";
    public string SoundCode { get; set; } = "";
    public string Role { get; set; } = "Regular";
    public DateTime? JourneyStartDate { get; set; }
    public bool JourneyEnabled { get; set; }
    public int JourneyDayPhase1 { get; set; } = 7;
    public int JourneyDayPhase2 { get; set; } = 21;
    public int JourneyPhase1StartHour { get; set; } = 7;
    public int JourneyPhase1EndHour { get; set; } = 19;
    public int JourneyPhase2StartHour { get; set; } = 6;
    public int JourneyPhase2EndHour { get; set; } = 23;
    public bool IsAllowedAt(int hour) => StartHour <= EndHour ? hour >= StartHour && hour < EndHour : hour >= StartHour || hour < EndHour;
}

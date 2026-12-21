namespace VersuzMusicPlanner.Models;

public sealed class Station
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string Code { get; set; } = "";
    public string Description { get; set; } = "";
    public bool IsLocal { get; set; }

    // Elke zender kan zijn eigen dag-TPI van de advertentieplanner gebruiken.
    // Dit pad wordt in het .vmp-project bewaard.
    public string AdvertTpiFolder { get; set; } = "";

    // Optionele station-imaging rond ieder extern advertentieblok. Dit zijn verwijzingen
    // naar gewone Rotation One/mAirList database-items (bv. "Item-ID 1234").
    public string AdvertisingPubInReference { get; set; } = "";
    public string AdvertisingPubOutReference { get; set; } = "";

    // Standaard rotatiegedrag voor songs zonder expliciet stationprofiel.
    public int DefaultTargetRotationMinutes { get; set; } = 240;
    public int DefaultMinimumRotationMinutes { get; set; } = 120;
    public int DefaultMaximumRotationMinutes { get; set; } = 720;
    public int SameHourProtectionDays { get; set; } = 7;
    public int SameHourToleranceMinutes { get; set; } = 45;
    public int RotationRandomnessPercent { get; set; } = 20;
    public bool BalancedRotationEnabled { get; set; } = true;

    public override string ToString() => Name;
}

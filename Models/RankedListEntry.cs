namespace VersuzMusicPlanner.Models;

public sealed class RankedListEntry
{
    public int Order { get; set; }
    public int Key { get; set; }
    public string Artist { get; set; } = "";
    public string Title { get; set; } = "";
    public string Category { get; set; } = "";
    public string Notes { get; set; } = "";
    // SongId blijft alleen als runtime-/backwards-compatibility-hint bestaan.
    // Vanaf 1.4.33 wordt een hitlijstkoppeling primair herkend via onderstaande
    // stabiele songkenmerken, zodat een mAirList-ID of negatieve Local-ID niet
    // de identiteit van een lijstsong bepaalt.
    public long? SongId { get; set; }
    public string LinkedArtist { get; set; } = "";
    public string LinkedTitle { get; set; } = "";
    public string LinkedFileName { get; set; } = "";
    public string LinkedLocalFileName { get; set; } = "";
    public string LinkedIsrc { get; set; } = "";
    public string LinkedSpotifyId { get; set; } = "";
    public string LinkedFolderPath { get; set; } = "";
    public bool HasStableSongLink => !string.IsNullOrWhiteSpace(LinkedFileName)
        || !string.IsNullOrWhiteSpace(LinkedLocalFileName)
        || !string.IsNullOrWhiteSpace(LinkedIsrc)
        || !string.IsNullOrWhiteSpace(LinkedSpotifyId)
        || (!string.IsNullOrWhiteSpace(LinkedArtist) && !string.IsNullOrWhiteSpace(LinkedTitle));
    public string MatchStatus { get; set; } = "Niet gekoppeld";
    public string MatchedDisplay { get; set; } = "";
    public string MatchMethod { get; set; } = "";
    public int MatchConfidence { get; set; }
    public string SpotifyId { get; set; } = "";
    public string SpotifyDisplay { get; set; } = "";
    public bool Selected { get; set; } = true;
    public int? PreviousPosition { get; set; }
    public int WeeksInChart { get; set; } = 1;
    public int PeakPosition { get; set; }
    public bool IsReEntry { get; set; }
    public string MovementText
    {
        get
        {
            if (!PreviousPosition.HasValue) return IsReEntry ? "RE" : "NEW";
            var movement = PreviousPosition.Value - Key;
            return movement == 0 ? "=" : movement > 0 ? $"+{movement}" : movement.ToString();
        }
    }
    public string KeyText => Key > 0 ? Key.ToString() : "-";
    public string ConfidenceText => MatchConfidence > 0 ? $"{MatchConfidence}%" : "-";
    public string Display => $"#{KeyText} • {Artist} – {Title}";
}

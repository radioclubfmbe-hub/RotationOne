namespace VersuzMusicPlanner.Models;

public sealed class SpotifyTrackInfo
{
    public string Id { get; set; } = "";
    public string Artist { get; set; } = "";
    public string Title { get; set; } = "";
    public string Album { get; set; } = "";
    public string ReleaseDate { get; set; } = "";
    public int Popularity { get; set; }
    public int DurationMs { get; set; }
    public string Url { get; set; } = "";
    public string Isrc { get; set; } = "";
    public bool Explicit { get; set; }
    public string ImageUrl { get; set; } = "";
    public string Genres { get; set; } = "";
    public double? Tempo { get; set; }
    public double? Energy { get; set; }
    public double? Loudness { get; set; }
    public int? SpotifyKey { get; set; }
    public int? SpotifyMode { get; set; }
    public string MusicalKey { get; set; } = "";
    public string CamelotKey { get; set; } = "";
    public string Display => $"{Artist} – {Title} • {Album} • {ReleaseDate}" + (string.IsNullOrWhiteSpace(CamelotKey) ? "" : $" • {CamelotKey}");
}

using System.Collections.Generic;

namespace VersuzMusicPlanner.Models;

public sealed class ServerAudioPathMapping1506
{
    public bool Enabled { get; set; } = true;
    public string SourceRoot { get; set; } = "";
    public string ServerRoot { get; set; } = "";
    public string Description { get; set; } = "";
}

public sealed class ServerMediaConfiguration1506
{
    public List<string> AllowedAudioRoots { get; set; } = new();
    public List<ServerAudioPathMapping1506> PathMappings { get; set; } = new();
    public bool FileNameRecoveryEnabled { get; set; } = true;
}

public sealed class ServerMediaResolution1506
{
    public string OriginalPath { get; set; } = "";
    public string ResolvedPath { get; set; } = "";
    public string Status { get; set; } = "Missing";
    public string Detail { get; set; } = "";
    public bool Found { get; set; }
    public int Matches { get; set; }
}

public sealed class ServerMediaCheckResponse1506
{
    public int Total { get; set; }
    public int Found { get; set; }
    public int Exact { get; set; }
    public int Mapped { get; set; }
    public int Recovered { get; set; }
    public int Ambiguous { get; set; }
    public int Missing { get; set; }
    public List<ServerMediaResolution1506> Results { get; set; } = new();
}

public sealed class ServerMediaCheckRow1506
{
    public Song Song { get; init; } = new();
    public string Artist => Song.Artist;
    public string Title => Song.Title;
    public string SourcePath { get; init; } = "";
    public string ResolvedPath { get; set; } = "";
    public string Status { get; set; } = "";
    public string Detail { get; set; } = "";
    public bool Found { get; set; }
    public int Matches { get; set; }
    public string FoundText => Found ? "✓" : "✗";
}

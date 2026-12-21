namespace VersuzMusicPlanner.Models;
public sealed class PathMapping
{
    public string SourceRoot { get; set; } = "";
    public string LocalRoot { get; set; } = "";
    public bool Enabled { get; set; } = true;
    public string Description { get; set; } = "";
}

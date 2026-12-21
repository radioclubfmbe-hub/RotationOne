namespace VersuzMusicPlanner.Models;

public sealed class UserAccount
{
    public string UserName { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string PasswordSalt { get; set; } = "";
    public bool Enabled { get; set; } = true;
    public bool IsAdministrator { get; set; }
    public List<string> Permissions { get; set; } = new();
    public string PermissionSummary => IsAdministrator ? "Alle onderdelen" : string.Join(", ", Permissions);
}

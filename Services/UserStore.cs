using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using VersuzMusicPlanner.Models;

namespace VersuzMusicPlanner.Services;

public sealed class UserStore
{
    static readonly JsonSerializerOptions SaveJsonOptions = new() { WriteIndented = true };
    readonly string _filePath;
    public UserStore(string? filePath = null)
    {
        if (!string.IsNullOrWhiteSpace(filePath))
        {
            var customDir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrWhiteSpace(customDir)) Directory.CreateDirectory(customDir);
            _filePath = filePath;
            return;
        }
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VersuzMusicPlanner");
        Directory.CreateDirectory(folder);
        _filePath = Path.Combine(folder, "users.json");
    }

    public List<UserAccount> Load()
    {
        if (File.Exists(_filePath))
        {
            try
            {
                var loaded = JsonSerializer.Deserialize<List<UserAccount>>(File.ReadAllText(_filePath));
                if (loaded is not null) return loaded;
            }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
            {
                throw new InvalidDataException($"Gebruikersbestand '{_filePath}' kon niet veilig worden geladen: {ex.Message}", ex);
            }
        }
        var users = new List<UserAccount>();
        var admin = Create("admin", "Administrator", "admin", true, Array.Empty<string>());
        users.Add(admin); Save(users); return users;
    }

    public void Save(IEnumerable<UserAccount> users)
    {
        var json = JsonSerializer.Serialize(users, SaveJsonOptions);
        var tmpPath = _filePath + $".tmp.{Guid.NewGuid():N}";
        try
        {
            File.WriteAllText(tmpPath, json);
            File.Move(tmpPath, _filePath, overwrite: true);
        }
        finally
        {
            if (File.Exists(tmpPath))
            {
                try { File.Delete(tmpPath); } catch (IOException) { }
            }
        }
    }

    public static UserAccount Create(string userName, string displayName, string password, bool isAdmin, IEnumerable<string> permissions)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        return new UserAccount
        {
            UserName = userName.Trim(), DisplayName = string.IsNullOrWhiteSpace(displayName) ? userName.Trim() : displayName.Trim(),
            PasswordSalt = Convert.ToBase64String(salt), PasswordHash = Hash(password, salt),
            IsAdministrator = isAdmin, Permissions = permissions.Distinct(StringComparer.OrdinalIgnoreCase).ToList(), Enabled = true
        };
    }

    public static void SetPassword(UserAccount user, string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        user.PasswordSalt = Convert.ToBase64String(salt); user.PasswordHash = Hash(password, salt);
    }

    public static bool Verify(UserAccount user, string password)
    {
        try
        {
            var salt = Convert.FromBase64String(user.PasswordSalt);
            return CryptographicOperations.FixedTimeEquals(Convert.FromBase64String(user.PasswordHash), Convert.FromBase64String(Hash(password, salt)));
        }
        catch { return false; }
    }

    static string Hash(string password, byte[] salt)
    {
        var bytes = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt, 120_000, HashAlgorithmName.SHA256, 32);
        return Convert.ToBase64String(bytes);
    }
}

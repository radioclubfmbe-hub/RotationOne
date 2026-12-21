using System.Collections.ObjectModel;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Windows;
using System.Windows.Controls;

namespace RotationOne.ServerConsole;

public partial class UserManagementWindow : Window
{
    public static readonly string[] Areas = { "DATABASE", "PLAYLISTS", "MIX EDITOR", "DJ STUDIO", "LIJSTEN", "TOTH", "JINGLE PLANNING", "TUNE OF THE WEEK", "TEMPLATES", "RULES & SEPARATION", "REPORTS", "ADVERTISING", "STATIONS", "SETTINGS", "GEBRUIKERS" };
    readonly string _usersPath;
    readonly ObservableCollection<ConsoleUserRecord1514> _users = new();
    string _editingOriginalName = "";

    public UserManagementWindow(string dataFolder)
    {
        InitializeComponent();
        _usersPath = Path.Combine(dataFolder, "users.json");
        UsersPathText.Text = _usersPath;
        PermissionsList.ItemsSource = Areas;
        UsersGrid.ItemsSource = _users;
        EnsureUsersFile();
        LoadUsers();
    }

    void EnsureUsersFile()
    {
        if (File.Exists(_usersPath)) return;
        Directory.CreateDirectory(Path.GetDirectoryName(_usersPath)!);
        var admin = CreateUser("admin", "Administrator", "admin", true, Array.Empty<string>());
        WriteUsers(new List<ConsoleUserRecord1514> { admin });
    }

    void LoadUsers()
    {
        try
        {
            _users.Clear();
            foreach (var user in ReadUsers().OrderBy(x => x.UserName, StringComparer.OrdinalIgnoreCase)) _users.Add(user);
            StatusText.Text = $"{_users.Count} centrale gebruiker(s) geladen. Wijzig het standaard admin/admin-wachtwoord als dat nog niet gebeurd is.";
        }
        catch (Exception ex) { StatusText.Text = "Gebruikers konden niet worden geladen: " + ex.Message; }
    }

    List<ConsoleUserRecord1514> ReadUsers()
    {
        EnsureUsersFile();
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true, TypeInfoResolver = new DefaultJsonTypeInfoResolver() };
        return JsonSerializer.Deserialize<List<ConsoleUserRecord1514>>(File.ReadAllText(_usersPath), options) ?? new List<ConsoleUserRecord1514>();
    }

    void WriteUsers(List<ConsoleUserRecord1514> users)
    {
        var options = new JsonSerializerOptions { WriteIndented = true, TypeInfoResolver = new DefaultJsonTypeInfoResolver() };
        var temp = _usersPath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(users, options));
        File.Move(temp, _usersPath, true);
    }

    void UsersGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (UsersGrid.SelectedItem is not ConsoleUserRecord1514 user) return;
        _editingOriginalName = user.UserName;
        UserNameEdit.Text = user.UserName;
        DisplayNameEdit.Text = user.DisplayName;
        PasswordEdit.Password = "";
        UserEnabledCheck.IsChecked = user.Enabled;
        UserAdminCheck.IsChecked = user.IsAdministrator;
        PermissionsList.SelectedItems.Clear();
        foreach (var permission in user.Permissions)
            if (Areas.Contains(permission, StringComparer.OrdinalIgnoreCase)) PermissionsList.SelectedItems.Add(Areas.First(x => x.Equals(permission, StringComparison.OrdinalIgnoreCase)));
        PermissionsList.IsEnabled = !user.IsAdministrator;
    }

    void NewUser_Click(object sender, RoutedEventArgs e)
    {
        UsersGrid.SelectedItem = null;
        _editingOriginalName = "";
        UserNameEdit.Text = ""; DisplayNameEdit.Text = ""; PasswordEdit.Password = "";
        UserEnabledCheck.IsChecked = true; UserAdminCheck.IsChecked = false; PermissionsList.SelectedItems.Clear(); PermissionsList.IsEnabled = true;
        UserNameEdit.Focus();
        StatusText.Text = "Nieuwe gebruiker: vul gebruikersnaam en wachtwoord in en kies de rechten.";
    }

    void SaveUser_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var name = UserNameEdit.Text.Trim();
            if (string.IsNullOrWhiteSpace(name)) throw new InvalidOperationException("Vul een gebruikersnaam in.");
            var list = ReadUsers();
            var existing = string.IsNullOrWhiteSpace(_editingOriginalName) ? null : list.FirstOrDefault(x => x.UserName.Equals(_editingOriginalName, StringComparison.OrdinalIgnoreCase));
            var duplicate = list.FirstOrDefault(x => x.UserName.Equals(name, StringComparison.OrdinalIgnoreCase) && (existing is null || !x.UserName.Equals(existing.UserName, StringComparison.OrdinalIgnoreCase)));
            if (duplicate is not null) throw new InvalidOperationException("Er bestaat al een gebruiker met deze gebruikersnaam.");

            var permissions = PermissionsList.SelectedItems.Cast<string>().Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (existing is null)
            {
                if (string.IsNullOrWhiteSpace(PasswordEdit.Password)) throw new InvalidOperationException("Voor een nieuwe gebruiker is een wachtwoord verplicht.");
                existing = CreateUser(name, DisplayNameEdit.Text, PasswordEdit.Password, UserAdminCheck.IsChecked == true, permissions);
                list.Add(existing);
            }
            else
            {
                existing.UserName = name;
                existing.DisplayName = string.IsNullOrWhiteSpace(DisplayNameEdit.Text) ? name : DisplayNameEdit.Text.Trim();
                existing.IsAdministrator = UserAdminCheck.IsChecked == true;
                existing.Permissions = permissions;
                if (!string.IsNullOrWhiteSpace(PasswordEdit.Password)) SetPassword(existing, PasswordEdit.Password);
            }
            existing.Enabled = UserEnabledCheck.IsChecked == true;

            if (!list.Any(x => x.Enabled && x.IsAdministrator))
                throw new InvalidOperationException("Er moet minstens één actieve administrator blijven bestaan.");

            WriteUsers(list);
            _editingOriginalName = name;
            LoadUsers();
            UsersGrid.SelectedItem = _users.FirstOrDefault(x => x.UserName.Equals(name, StringComparison.OrdinalIgnoreCase));
            StatusText.Text = $"Gebruiker '{name}' centraal opgeslagen. Nieuwe logins gebruiken de wijziging meteen; een reeds aangemelde client kan best opnieuw aanmelden wanneer rechten gewijzigd zijn.";
        }
        catch (Exception ex) { StatusText.Text = "Opslaan mislukt: " + ex.Message; }
    }

    void DeleteUser_Click(object sender, RoutedEventArgs e)
    {
        if (UsersGrid.SelectedItem is not ConsoleUserRecord1514 selected) { StatusText.Text = "Selecteer eerst een gebruiker."; return; }
        if (MessageBox.Show(this, $"Gebruiker '{selected.UserName}' definitief verwijderen?", "Rotation One", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        try
        {
            var list = ReadUsers();
            var target = list.FirstOrDefault(x => x.UserName.Equals(selected.UserName, StringComparison.OrdinalIgnoreCase));
            if (target is null) { LoadUsers(); return; }
            if (target.Enabled && target.IsAdministrator && list.Count(x => x.Enabled && x.IsAdministrator) <= 1)
                throw new InvalidOperationException("De laatste actieve administrator kan niet verwijderd worden.");
            list.Remove(target);
            WriteUsers(list);
            NewUser_Click(sender, e);
            LoadUsers();
            StatusText.Text = $"Gebruiker '{selected.UserName}' verwijderd.";
        }
        catch (Exception ex) { StatusText.Text = "Verwijderen mislukt: " + ex.Message; }
    }

    void Refresh_Click(object sender, RoutedEventArgs e) => LoadUsers();
    void AdminCheck_Changed(object sender, RoutedEventArgs e) { if (PermissionsList is not null) PermissionsList.IsEnabled = UserAdminCheck.IsChecked != true; }
    void SelectAllPermissions_Click(object sender, RoutedEventArgs e)
    {
        if (UserAdminCheck.IsChecked == true) return;
        PermissionsList.SelectedItems.Clear();
        foreach (var area in Areas) PermissionsList.SelectedItems.Add(area);
    }
    void ClearPermissions_Click(object sender, RoutedEventArgs e) => PermissionsList.SelectedItems.Clear();

    static ConsoleUserRecord1514 CreateUser(string name, string display, string password, bool admin, IEnumerable<string> permissions)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        return new ConsoleUserRecord1514
        {
            UserName = name.Trim(),
            DisplayName = string.IsNullOrWhiteSpace(display) ? name.Trim() : display.Trim(),
            PasswordSalt = Convert.ToBase64String(salt),
            PasswordHash = Hash(password, salt),
            Enabled = true,
            IsAdministrator = admin,
            Permissions = permissions.Distinct(StringComparer.OrdinalIgnoreCase).ToList()
        };
    }

    static void SetPassword(ConsoleUserRecord1514 user, string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        user.PasswordSalt = Convert.ToBase64String(salt);
        user.PasswordHash = Hash(password, salt);
    }

    static string Hash(string password, byte[] salt)
        => Convert.ToBase64String(Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt, 120_000, HashAlgorithmName.SHA256, 32));
}

public sealed class ConsoleUserRecord1514
{
    public string UserName { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string PasswordSalt { get; set; } = "";
    public bool Enabled { get; set; } = true;
    public bool IsAdministrator { get; set; }
    public List<string> Permissions { get; set; } = new();
}

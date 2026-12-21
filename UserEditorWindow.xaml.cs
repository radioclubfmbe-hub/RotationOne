using System.Windows;
using VersuzMusicPlanner.Models;
using VersuzMusicPlanner.Services;

namespace VersuzMusicPlanner;

public partial class UserEditorWindow : Window
{
    public static readonly string[] Areas = { "DATABASE", "PLAYLISTS", "MIX EDITOR", "DJ STUDIO", "LIJSTEN", "TOTH", "JINGLE PLANNING", "TUNE OF THE WEEK", "TEMPLATES", "RULES & SEPARATION", "REPORTS", "ADVERTISING", "STATIONS", "SETTINGS", "GEBRUIKERS" };
    readonly UserAccount? _existing;
    public UserAccount? Result { get; private set; }
    public string EnteredPassword { get; private set; } = "";
    public UserEditorWindow(UserAccount? existing = null)
    {
        InitializeComponent(); _existing = existing; PermissionsList.ItemsSource = Areas;
        if (existing is null) return;
        UserNameBox.Text = existing.UserName; DisplayNameBox.Text = existing.DisplayName; EnabledCheck.IsChecked = existing.Enabled; AdminCheck.IsChecked = existing.IsAdministrator;
        foreach (var p in existing.Permissions) if (PermissionsList.Items.Contains(p)) PermissionsList.SelectedItems.Add(p);
    }
    void AdminCheck_Changed(object sender, RoutedEventArgs e) { if (PermissionsList is not null) PermissionsList.IsEnabled = AdminCheck.IsChecked != true; }
    void Cancel_Click(object sender, RoutedEventArgs e) { DialogResult = false; Close(); }
    void Save_Click(object sender, RoutedEventArgs e)
    {
        var name = UserNameBox.Text.Trim(); if (string.IsNullOrWhiteSpace(name)) { MessageBox.Show("Vul een gebruikersnaam in."); return; }
        if (_existing is null && string.IsNullOrWhiteSpace(PasswordBox.Password)) { MessageBox.Show("Vul een wachtwoord in."); return; }
        var permissions = PermissionsList.SelectedItems.Cast<string>().ToList();
        EnteredPassword = PasswordBox.Password;
        var user = _existing ?? UserStore.Create(name, DisplayNameBox.Text, PasswordBox.Password, AdminCheck.IsChecked == true, permissions);
        user.UserName = name; user.DisplayName = string.IsNullOrWhiteSpace(DisplayNameBox.Text) ? name : DisplayNameBox.Text.Trim(); user.Enabled = EnabledCheck.IsChecked == true; user.IsAdministrator = AdminCheck.IsChecked == true; user.Permissions = permissions;
        if (_existing is not null && !string.IsNullOrWhiteSpace(PasswordBox.Password)) UserStore.SetPassword(user, PasswordBox.Password);
        Result = user; DialogResult = true; Close();
    }
}

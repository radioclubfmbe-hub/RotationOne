using System;
using System.Threading.Tasks;
using System.Windows;
using VersuzMusicPlanner.Models;
using VersuzMusicPlanner.Services;

namespace VersuzMusicPlanner;

public partial class LoginWindow : Window
{
    readonly UserStore _store = new();
    public UserAccount? AuthenticatedUser { get; private set; }

    public LoginWindow()
    {
        InitializeComponent();
        var settings = RemoteClientService1505.LoadSettings();
        if (ServerClientMode1516.IsServerClient)
        {
            Title = "Rotation One Server Client – aanmelden";
            UseServerCheck.IsChecked = true;
            UseServerCheck.IsEnabled = false;
            ServerAddressBox.Text = ServerClientMode1516.LocalServerAddress;
            ServerAddressBox.IsReadOnly = true;
            ServerAddressBox.ToolTip = "Deze volledige client draait op de Rotation One server-pc en verbindt lokaal met de centrale server.";
        }
        else
        {
            UseServerCheck.IsChecked = settings.UseServer;
            ServerAddressBox.Text = string.IsNullOrWhiteSpace(settings.ServerAddress) ? "http://127.0.0.1:5500" : settings.ServerAddress;
        }
        UpdateServerControls();
        PasswordBox.Focus();
    }

    async void Login_Click(object sender, RoutedEventArgs e)
    {
        if (UseServerCheck.IsChecked == true)
        {
            await LoginRemoteAsync();
            return;
        }

        var users = _store.Load();
        var user = users.Find(x => x.Enabled && x.UserName.Equals(UserNameBox.Text.Trim(), StringComparison.OrdinalIgnoreCase));
        if (user is null || !UserStore.Verify(user, PasswordBox.Password))
        {
            LoginStatusText.Text = "Onjuiste lokale gebruikersnaam of wachtwoord.";
            return;
        }
        RemoteClientService1505.SaveSettings(new RemoteClientSettings1505 { UseServer = false, ServerAddress = ServerAddressBox.Text.Trim() });
        LocalProfileService1510.Activate(user.UserName, "LOCAL");
        AuthenticatedUser = user;
        DialogResult = true;
        Close();
    }

    async Task LoginRemoteAsync()
    {
        try
        {
            LoginStatusText.Text = "Verbinden met Rotation One Server…";
            var result = await RemoteClientService1505.LoginAsync(ServerAddressBox.Text.Trim(), UserNameBox.Text.Trim(), PasswordBox.Password);
            if (!result.Success || result.User is null)
            {
                LoginStatusText.Text = result.Message;
                return;
            }

            RemoteClientService1505.SaveSettings(new RemoteClientSettings1505 { UseServer = true, ServerAddress = ServerAddressBox.Text.Trim() });
            LocalProfileService1510.Activate(result.User.UserName, RemoteClientService1505.ServerAddress);

            // 1.5.38: meld deze pc al vóór de updatecheck aan de server. Ook een client die
            // wegens een verplichte update niet verder mag, blijft zo zichtbaar in Web > Updates.
            await RemoteClientService1505.SendUpdateHeartbeat1536Async();

            // Een verplichte update wordt al vóór het openen van het hoofdvenster afgevangen.
            // Zo kan een te oude client nooit nog centrale data wijzigen.
            var updateStatus1536 = await RemoteClientService1505.GetCurrentUpdate1536Async();
            if (updateStatus1536?.UpdateAvailable == true && updateStatus1536.Mandatory)
            {
                LoginStatusText.Text = $"Verplichte update {updateStatus1536.LatestVersion} beschikbaar.";
                var updateWindow = new UpdateWindow1536(updateStatus1536) { Owner = this };
                updateWindow.ShowDialog();
                if (updateWindow.UpdateStarted) return;
                if (updateWindow.UpdateStillRequired)
                {
                    LoginStatusText.Text = $"Deze client moet eerst worden bijgewerkt naar {updateStatus1536.LatestVersion}.";
                    return;
                }
                LoginStatusText.Text = updateWindow.ReleaseWasWithdrawn
                    ? "De verplichte release is ingetrokken; aanmelden gaat verder."
                    : "De update is niet langer verplicht; aanmelden gaat verder.";
            }

            var lockResult = await RemoteClientService1505.AcquireEditLockAsync();
            LoginStatusText.Text = result.Message + " " + lockResult.Message;
            AuthenticatedUser = result.User;
            DialogResult = true;
            Close();
        }
        catch (Exception ex)
        {
            LoginStatusText.Text = "Serververbinding mislukt: " + ex.Message;
        }
    }

    async void TestServer_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            LoginStatusText.Text = "Server testen…";
            var result = await RemoteClientService1505.TestServerAsync(ServerAddressBox.Text.Trim());
            LoginStatusText.Text = result.Message;
        }
        catch (Exception ex) { LoginStatusText.Text = ex.Message; }
    }

    void UseServerCheck_Changed(object sender, RoutedEventArgs e) => UpdateServerControls();

    void UpdateServerControls()
    {
        if (ServerAddressBox is null) return;
        ServerAddressBox.IsEnabled = UseServerCheck.IsChecked == true;
        if (ServerClientMode1516.IsServerClient)
        {
            ServerAddressBox.IsEnabled = true;
            ServerAddressBox.IsReadOnly = true;
        }
    }
}

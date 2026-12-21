using System;
using System.ComponentModel;
using System.Threading;
using System.Windows;
using VersuzMusicPlanner.Services;

namespace VersuzMusicPlanner;

public partial class UpdateWindow1536 : Window
{
    ClientUpdateStatus1536 _update;
    readonly CancellationTokenSource _cts = new();
    bool _allowMandatoryClose;
    public bool UpdateStarted { get; private set; }
    public bool ReleaseWasWithdrawn { get; private set; }
    public bool UpdateStillRequired => _update.UpdateAvailable && _update.Mandatory;

    public UpdateWindow1536(ClientUpdateStatus1536 update)
    {
        _update = update;
        InitializeComponent();
        ClientUpdateService1536.ReleaseWithdrawn += ReleaseWithdrawn1536;
        ApplyStatus1536(update);
        _ = WatchReleaseAsync1536();
    }


    public void ApplyStatus1536(ClientUpdateStatus1536 update)
    {
        _update = update;
        CurrentVersionText.Text = string.IsNullOrWhiteSpace(update.CurrentVersion) ? RemoteClientService1505.ClientVersion1536 : update.CurrentVersion;
        LatestVersionText.Text = update.LatestVersion;
        ReleaseNotesText.Text = string.IsNullOrWhiteSpace(update.ReleaseNotes) ? "Verbeteringen en correcties voor Rotation One." : update.ReleaseNotes;
        ReleaseWasWithdrawn = false;
        if (update.Mandatory)
        {
            HeadingText.Text = "Verplichte update";
            HeadingText.Foreground = (System.Windows.Media.Brush)FindResource("Warning");
            LaterButton.Content = "Afsluiten";
            StatusText.Text = $"Deze client is niet meer compatibel. Minimaal vereist: {update.MinimumClientVersion}. Werk bij om verder te gaan.";
        }
        else
        {
            HeadingText.Text = "Nieuwe update beschikbaar";
            HeadingText.Foreground = (System.Windows.Media.Brush)FindResource("Accent2");
            LaterButton.Content = "Later";
            StatusText.Text = "De update wordt veilig vanaf je eigen Rotation One Server gedownload en gecontroleerd.";
        }
    }

    async System.Threading.Tasks.Task WatchReleaseAsync1536()
    {
        while (!_cts.IsCancellationRequested)
        {
            try
            {
                await System.Threading.Tasks.Task.Delay(TimeSpan.FromSeconds(5), _cts.Token).ConfigureAwait(false);
                var fresh = await RemoteClientService1505.GetCurrentUpdate1536Async(_cts.Token).ConfigureAwait(false);
                if (fresh is null) continue; // netwerkfout/geen antwoord: bestaande status niet zomaar opheffen
                if (!fresh.UpdateAvailable)
                {
                    await Dispatcher.InvokeAsync(ReleaseWithdrawn1536);
                    return;
                }
                if (!string.Equals(fresh.LatestVersion, _update.LatestVersion, StringComparison.OrdinalIgnoreCase)
                    || fresh.Mandatory != _update.Mandatory
                    || !string.Equals(fresh.Sha256, _update.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    await Dispatcher.InvokeAsync(() => ApplyStatus1536(fresh));
                }
            }
            catch (OperationCanceledException) { return; }
            catch { }
        }
    }

    async void Install_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            InstallButton.IsEnabled = false;
            LaterButton.IsEnabled = false;
            DownloadProgress.Visibility = Visibility.Visible;
            StatusText.Text = "Update downloaden…";
            var progress = new Progress<double>(p =>
            {
                DownloadProgress.Value = Math.Clamp(p * 100d, 0, 100);
                StatusText.Text = $"Update downloaden… {DownloadProgress.Value:0}%";
            });
            var installer = await ClientUpdateService1536.DownloadVerifiedInstallerAsync(_update, progress, _cts.Token);
            StatusText.Text = "Checksum OK. Installer starten…";
            UpdateStarted = ClientUpdateService1536.LaunchInstallerAndExit(installer);
            if (!UpdateStarted) throw new InvalidOperationException("De installer kon niet worden gestart.");
            DialogResult = true;
            Close();
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            StatusText.Text = "Update mislukt: " + ex.Message;
            MessageBox.Show(ex.Message, "Rotation One Update", MessageBoxButton.OK, MessageBoxImage.Error);
            InstallButton.IsEnabled = true;
            LaterButton.IsEnabled = true;
        }
    }

    void Later_Click(object sender, RoutedEventArgs e)
    {
        if (_update.Mandatory)
        {
            _allowMandatoryClose = true;
            Application.Current.Shutdown();
            return;
        }
        DialogResult = false;
        Close();
    }

    void ReleaseWithdrawn1536()
    {
        ReleaseWasWithdrawn = true;
        _update.UpdateAvailable = false;
        _update.Mandatory = false;
        _allowMandatoryClose = true;
        StatusText.Text = "Deze release is door de serverbeheerder ingetrokken en wordt niet meer aangeboden.";
        try { DialogResult = false; } catch { }
        Close();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (_update.Mandatory && !UpdateStarted && !_allowMandatoryClose && !Application.Current.Dispatcher.HasShutdownStarted)
        {
            e.Cancel = true;
            MessageBox.Show(
                "Deze Rotation One-versie is niet meer compatibel met de server. Werk eerst bij of kies Afsluiten.",
                "Verplichte Rotation One-update",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }
        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        ClientUpdateService1536.ReleaseWithdrawn -= ReleaseWithdrawn1536;
        try { _cts.Cancel(); _cts.Dispose(); } catch { }
        base.OnClosed(e);
    }
}

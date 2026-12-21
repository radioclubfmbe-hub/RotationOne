using System;
using System.Threading;
using System.Windows;
using Microsoft.Win32;
using VersuzMusicPlanner.Services;

namespace VersuzMusicPlanner;

public partial class SelfUpdateWindow : Window
{
    private readonly SelfUpdateService _service = new();
    private SelfUpdateCheckResult? _lastResult;
    private CancellationTokenSource? _cts;
    private bool _loadingConfig;

    public SelfUpdateWindow(SelfUpdateCheckResult? preloadedResult = null)
    {
        InitializeComponent();
        CurrentVersionText.Text = $"Huidige versie: {SelfUpdateService.GetCurrentAppVersion()}";

        _loadingConfig = true;
        var cfg = _service.LoadConfig();
        FeedUrlBox.Text = cfg.FeedUrl;
        AutoCheckBox.IsChecked = cfg.AutoCheckEnabled;
        AutoInstallBox.IsChecked = cfg.AutoInstallOnStartup;
        _loadingConfig = false;

        if (preloadedResult is not null)
        {
            _lastResult = preloadedResult;
            if (preloadedResult.UpdateAvailable)
            {
                ResultSummaryText.Text = $"Nieuwe versie beschikbaar: {preloadedResult.LatestVersion} (huidig: {preloadedResult.CurrentVersion})";
                ReleaseNotesBox.Text = string.IsNullOrWhiteSpace(preloadedResult.Manifest.ReleaseNotes)
                    ? "Geen release notes opgegeven."
                    : preloadedResult.Manifest.ReleaseNotes;
                InstallButton.IsEnabled = true;
                StatusDetailText.Text = "Automatische controle vond een nieuwe update. Klik op 'Update & Herstart'.";
            }
        }
    }

    private void AutoOption_Changed(object sender, RoutedEventArgs e)
    {
        if (_loadingConfig) return;
        _service.SaveConfig(new SelfUpdateConfig(
            FeedUrlBox.Text.Trim(),
            AutoCheckBox.IsChecked == true,
            AutoInstallBox.IsChecked == true));
    }

    private void BrowseManifest_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "Kies latest.json update-manifest",
            Filter = "JSON-manifest (*.json)|*.json|Alle bestanden (*.*)|*.*"
        };
        if (dlg.ShowDialog(this) == true)
        {
            FeedUrlBox.Text = dlg.FileName;
        }
    }

    private async void CheckNow_Click(object sender, RoutedEventArgs e)
    {
        var source = FeedUrlBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(source))
        {
            ResultSummaryText.Text = "Geef eerst een URL of bestandspad naar latest.json op.";
            return;
        }

        _cts?.Cancel();
        _cts = new CancellationTokenSource();
        SetBusy(true, "Controleren op updates…");
        InstallButton.IsEnabled = false;

        try
        {
            _service.SaveFeedSource(source);
            var result = await _service.CheckForUpdateAsync(source, cancellationToken: _cts.Token);
            _lastResult = result;

            if (result.UpdateAvailable)
            {
                ResultSummaryText.Text = $"Nieuwe versie beschikbaar: {result.LatestVersion} (huidig: {result.CurrentVersion})";
                ReleaseNotesBox.Text = string.IsNullOrWhiteSpace(result.Manifest.ReleaseNotes)
                    ? "Geen release notes opgegeven."
                    : result.Manifest.ReleaseNotes;
                InstallButton.IsEnabled = true;
                StatusDetailText.Text = "Klik op 'Update & Herstart' om automatisch te downloaden en installeren.";
            }
            else
            {
                ResultSummaryText.Text = $"Rotation One {result.CurrentVersion} is helemaal up-to-date.";
                ReleaseNotesBox.Text = result.Manifest.ReleaseNotes ?? string.Empty;
                StatusDetailText.Text = $"Laatste versie op bron: {result.LatestVersion}";
            }
        }
        catch (OperationCanceledException)
        {
            StatusDetailText.Text = "Controle geannuleerd.";
        }
        catch (Exception ex)
        {
            ResultSummaryText.Text = "Updatecontrole mislukt.";
            StatusDetailText.Text = ex.Message;
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async void InstallAndRestart_Click(object sender, RoutedEventArgs e)
    {
        if (_lastResult is null || !_lastResult.UpdateAvailable) return;

        var source = FeedUrlBox.Text.Trim();
        _cts?.Cancel();
        _cts = new CancellationTokenSource();
        SetBusy(true, "Updatepakket downloaden…");
        DownloadProgressBar.Visibility = Visibility.Visible;
        DownloadProgressBar.Value = 0;

        try
        {
            var progress = new Progress<double>(pct => DownloadProgressBar.Value = pct);
            var zipPath = await _service.DownloadAndVerifyZipAsync(_lastResult.Manifest, source, progress, _cts.Token);

            StatusDetailText.Text = "Update voorbereiden en herstarten…";
            SelfUpdateService.StageAndLaunchUpdater(zipPath);
            Application.Current.Shutdown();
        }
        catch (OperationCanceledException)
        {
            StatusDetailText.Text = "Download geannuleerd.";
            SetBusy(false);
        }
        catch (Exception ex)
        {
            StatusDetailText.Text = "Installeren mislukt: " + ex.Message;
            SetBusy(false);
        }
    }

    private void SetBusy(bool busy, string? status = null)
    {
        CheckButton.IsEnabled = !busy;
        FeedUrlBox.IsEnabled = !busy;
        if (!busy && _lastResult?.UpdateAvailable == true)
            InstallButton.IsEnabled = true;
        else if (busy)
            InstallButton.IsEnabled = false;

        if (!string.IsNullOrWhiteSpace(status))
            StatusDetailText.Text = status;
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        _cts?.Cancel();
        Close();
    }
}

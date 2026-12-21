using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.AspNetCore.SignalR.Client;

namespace VersuzMusicPlanner.Services;

/// <summary>
/// 1.5.36 – clientkant van de centrale updater.
/// Doet een statuscheck bij login, houdt een SignalR-verbinding open en meldt de
/// client elke minuut bij de server zodat het dashboard alle pc-versies kan tonen.
/// </summary>
public static class ClientUpdateService1536
{
    static readonly SemaphoreSlim StartGate = new(1, 1);
    static HubConnection? _hub;
    static CancellationTokenSource? _lifetime;
    static ClientUpdateStatus1536? _lastShown;
    static DateTimeOffset _lastShownUtc = DateTimeOffset.MinValue;
    public static event Action? ReleaseWithdrawn;

    public static async Task StartAsync()
    {
        if (!RemoteClientService1505.IsRemoteSession) return;
        await StartGate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_lifetime is not null) return;
            _lifetime = new CancellationTokenSource();
            var token = _lifetime.Token;

            await RemoteClientService1505.SendUpdateHeartbeat1536Async(token).ConfigureAwait(false);
            var initial = await RemoteClientService1505.GetCurrentUpdate1536Async(token).ConfigureAwait(false);
            if (initial?.UpdateAvailable == true) ShowUpdate(initial);

            var hubUrl = RemoteClientService1505.ServerAddress.TrimEnd('/') + "/hubs/updates";
            _hub = new HubConnectionBuilder()
                .WithUrl(hubUrl, options =>
                {
                    options.AccessTokenProvider = () => Task.FromResult<string?>(RemoteClientService1505.UpdateAccessToken1536);
                })
                .WithAutomaticReconnect(new[]
                {
                    TimeSpan.Zero,
                    TimeSpan.FromSeconds(2),
                    TimeSpan.FromSeconds(5),
                    TimeSpan.FromSeconds(15),
                    TimeSpan.FromSeconds(30)
                })
                .Build();

            _hub.On<object>("UpdateAvailable", payload => { _ = RefreshAndShowAsync(); });
            _hub.On<object>("UpdateWithdrawn", payload =>
            {
                _lastShown = null;
                _lastShownUtc = DateTimeOffset.MinValue;
                Application.Current.Dispatcher.BeginInvoke(new Action(() => ReleaseWithdrawn?.Invoke()));
            });
            _hub.On<ServerMaintenanceNotice1536>("ServerMaintenance", notice => ShowMaintenance(notice));

            try { await _hub.StartAsync(token).ConfigureAwait(false); }
            catch { /* De periodieke HTTP check blijft werken als SignalR tijdelijk niet kan verbinden. */ }

            _ = Task.Run(() => HeartbeatLoopAsync(token), token);
        }
        finally { StartGate.Release(); }
    }

    public static async Task StopAsync()
    {
        var cts = _lifetime;
        _lifetime = null;
        try { cts?.Cancel(); } catch { }
        if (_hub is not null)
        {
            try { await _hub.StopAsync().ConfigureAwait(false); } catch { }
            try { await _hub.DisposeAsync().ConfigureAwait(false); } catch { }
            _hub = null;
        }
        try { cts?.Dispose(); } catch { }
    }

    public static async Task<ClientUpdateStatus1536?> CheckNowAsync(CancellationToken cancellationToken = default)
    {
        if (!RemoteClientService1505.IsRemoteSession) return null;
        await RemoteClientService1505.SendUpdateHeartbeat1536Async(cancellationToken).ConfigureAwait(false);
        return await RemoteClientService1505.GetCurrentUpdate1536Async(cancellationToken).ConfigureAwait(false);
    }

    public static async Task<string> DownloadVerifiedInstallerAsync(
        ClientUpdateStatus1536 update,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (!update.PackageReady) throw new InvalidOperationException("De server meldt een update, maar het installerbestand staat nog niet klaar.");
        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "RotationOne",
            "Updates",
            update.LatestVersion);
        Directory.CreateDirectory(folder);
        var fileName = string.IsNullOrWhiteSpace(update.PackageFileName)
            ? $"RotationOne_Update_{update.LatestVersion}.exe"
            : Path.GetFileName(update.PackageFileName);
        var destination = Path.Combine(folder, fileName);

        await RemoteClientService1505.DownloadUpdatePackage1536Async(update, destination, progress, cancellationToken).ConfigureAwait(false);

        if (string.IsNullOrWhiteSpace(update.Sha256))
            throw new InvalidOperationException("De server gaf geen SHA256-checksum voor deze update.");
        var actual = await ComputeSha256Async(destination, cancellationToken).ConfigureAwait(false);
        if (!actual.Equals(update.Sha256.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            try { File.Delete(destination); } catch { }
            throw new InvalidOperationException("De update is beschadigd of onvolledig: SHA256-controle mislukt.");
        }
        return destination;
    }

    public static bool LaunchInstallerAndExit(string installerPath)
    {
        if (!File.Exists(installerPath)) return false;
        var psi = new ProcessStartInfo
        {
            FileName = installerPath,
            Arguments = "/CLIENTKIND=" + RemoteClientService1505.ClientKind1536,
            UseShellExecute = true,
            Verb = "runas",
            WorkingDirectory = Path.GetDirectoryName(installerPath) ?? Environment.CurrentDirectory
        };
        Process.Start(psi);
        Application.Current.Dispatcher.BeginInvoke(new Action(() => Application.Current.Shutdown()));
        return true;
    }

    static async Task HeartbeatLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(TimeSpan.FromMinutes(1), token).ConfigureAwait(false);
                await RemoteClientService1505.SendUpdateHeartbeat1536Async(token).ConfigureAwait(false);
                // HTTP fallback: ook zonder SignalR krijgt een openstaande client de update.
                var status = await RemoteClientService1505.GetCurrentUpdate1536Async(token).ConfigureAwait(false);
                if (status?.UpdateAvailable == true) ShowUpdate(status);
            }
            catch (OperationCanceledException) { break; }
            catch { }
        }
    }

    static async Task RefreshAndShowAsync()
    {
        try
        {
            var status = await RemoteClientService1505.GetCurrentUpdate1536Async().ConfigureAwait(false);
            if (status?.UpdateAvailable == true) ShowUpdate(status);
        }
        catch { }
    }

    static void ShowUpdate(ClientUpdateStatus1536 status)
    {
        // Voorkom dat een reconnect/heartbeat dezelfde popup iedere minuut opnieuw opent.
        if (_lastShown?.LatestVersion == status.LatestVersion && DateTimeOffset.UtcNow - _lastShownUtc < TimeSpan.FromMinutes(30)) return;
        _lastShown = status;
        _lastShownUtc = DateTimeOffset.UtcNow;
        Application.Current.Dispatcher.BeginInvoke(new Action(() =>
        {
            try
            {
                foreach (Window openWindow in Application.Current.Windows)
                {
                    if (openWindow is UpdateWindow1536 existing)
                    {
                        existing.ApplyStatus1536(status);
                        existing.Activate();
                        return;
                    }
                }
                var owner = Application.Current.MainWindow;
                var window = new UpdateWindow1536(status);
                if (owner is not null && owner.IsVisible) window.Owner = owner;
                window.ShowDialog();
            }
            catch { }
        }));
    }

    static void ShowMaintenance(ServerMaintenanceNotice1536 notice)
    {
        Application.Current.Dispatcher.BeginInvoke(new Action(() =>
        {
            var when = notice.RestartUtc.HasValue ? notice.RestartUtc.Value.ToLocalTime().ToString("HH:mm") : "binnenkort";
            MessageBox.Show(
                $"{notice.Message}\n\nVerwachte herstart: {when}.\nSla eventuele wijzigingen nu op.",
                "Rotation One Server-update",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }));
    }

    static async Task<string> ComputeSha256Async(string path, CancellationToken token)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 256, useAsync: true);
        using var sha = SHA256.Create();
        var hash = await sha.ComputeHashAsync(stream, token).ConfigureAwait(false);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}

public sealed class ServerMaintenanceNotice1536
{
    public string Message { get; set; } = "Rotation One Server wordt bijgewerkt.";
    public int Minutes { get; set; }
    public DateTimeOffset? RestartUtc { get; set; }
    public bool MandatoryDisconnect { get; set; }
}

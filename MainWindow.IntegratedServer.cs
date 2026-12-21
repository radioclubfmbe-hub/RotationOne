using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using WpfMessageBox = System.Windows.MessageBox;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    private static readonly HttpClient IntegratedServerHttp = new() { Timeout = TimeSpan.FromSeconds(2) };
    private static readonly JsonSerializerOptions IntegratedServerJsonOptions = new() { WriteIndented = true };
    private DispatcherTimer? _integratedServerTimer;
    private Process? _managedServerProcess;
    private bool _sidebarCollapsed;

    private void InitializeIntegratedServer()
    {
        LoadIntegratedServerConfig();
        _integratedServerTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _integratedServerTimer.Tick += async (_, _) => await RefreshIntegratedServerStatusAsync();
        _integratedServerTimer.Start();
        _ = RefreshIntegratedServerStatusAsync();
    }

    private void ToggleSidebar_Click(object sender, RoutedEventArgs e)
    {
        if (SidebarColumn is null) return;
        _sidebarCollapsed = !_sidebarCollapsed;
        SidebarColumn.Width = _sidebarCollapsed ? new GridLength(0) : new GridLength(178);
    }

    private string? ResolveServerExePath()
    {
        var baseDir = AppContext.BaseDirectory;
        foreach (var candidate in new[]
        {
            Path.Combine(baseDir, "Server", "RotationOne.Server.exe"),
            Path.Combine(baseDir, "RotationOne.Server.exe"),
            Path.GetFullPath(Path.Combine(baseDir, "..", "RotationOne.Server", "RotationOne.Server.exe"))
        })
        {
            if (File.Exists(candidate)) return candidate;
        }
        return null;
    }

    private string ResolveServerConfigPath()
    {
        var exe = ResolveServerExePath();
        var dir = exe is not null ? Path.GetDirectoryName(exe)! : AppContext.BaseDirectory;
        return Path.Combine(dir, "serverconfig.json");
    }

    private void LoadIntegratedServerConfig()
    {
        try
        {
            var exe = ResolveServerExePath();
            var cfgPath = ResolveServerConfigPath();
            IntegratedServerPathText.Text = exe is not null
                ? $"Server: {exe}"
                : "RotationOne.Server.exe niet gevonden naast de app (gebruik de release-zip of bouw RotationOne.Server).";

            if (!File.Exists(cfgPath)) return;
            var obj = JsonNode.Parse(File.ReadAllText(cfgPath))?.AsObject();
            if (obj is null) return;

            IntegratedServerApiPortBox.Text = obj["Port"]?.ToString() ?? "5500";
            IntegratedServerWebPortBox.Text = obj["WebPort"]?.ToString() ?? "5501";
            IntegratedServerWebEnabledCheck.IsChecked = obj["WebUiEnabled"]?.GetValue<bool>() ?? true;
            IntegratedServerProjectBox.Text = obj["ProjectPath"]?.GetValue<string>() ?? "";
            IntegratedServerDataFolderBox.Text = obj["DataFolder"]?.GetValue<string>() ?? "";
        }
        catch (Exception ex)
        {
            IntegratedServerStatusText.Text = "● Configuratie kon niet worden gelezen: " + ex.Message;
        }
    }

    private bool SaveIntegratedServerConfig()
    {
        if (!int.TryParse(IntegratedServerApiPortBox.Text, out var apiPort) || apiPort < 1 || apiPort > 65535)
        {
            WpfMessageBox.Show("Geef een geldige API-poort op (1–65535).", "Server", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
        if (!int.TryParse(IntegratedServerWebPortBox.Text, out var webPort) || webPort < 1 || webPort > 65535 || webPort == apiPort)
        {
            WpfMessageBox.Show("Geef een geldige Web-poort op (verschillend van de API-poort).", "Server", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        var cfgPath = ResolveServerConfigPath();
        JsonObject obj;
        try
        {
            obj = File.Exists(cfgPath)
                ? JsonNode.Parse(File.ReadAllText(cfgPath))?.AsObject() ?? new JsonObject()
                : new JsonObject();
        }
        catch (Exception)
        {
            obj = new JsonObject();
        }

        obj["Port"] = apiPort;
        obj["WebPort"] = webPort;
        obj["WebUiEnabled"] = IntegratedServerWebEnabledCheck.IsChecked == true;
        obj["BindAddress"] ??= "0.0.0.0";
        obj["ProjectPath"] = IntegratedServerProjectBox.Text.Trim();
        if (!string.IsNullOrWhiteSpace(IntegratedServerDataFolderBox.Text))
            obj["DataFolder"] = IntegratedServerDataFolderBox.Text.Trim();

        var dir = Path.GetDirectoryName(cfgPath);
        if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);
        var tmpPath = cfgPath + $".tmp.{Guid.NewGuid():N}";
        try
        {
            File.WriteAllText(tmpPath, obj.ToJsonString(IntegratedServerJsonOptions), Encoding.UTF8);
            File.Move(tmpPath, cfgPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(tmpPath)) { try { File.Delete(tmpPath); } catch (IOException) { } }
        }

        StatusText.Text = "●  Serverinstellingen opgeslagen.";
        return true;
    }

    private async Task RefreshIntegratedServerStatusAsync()
    {
        try
        {
            var port = int.TryParse(IntegratedServerApiPortBox.Text, out var p) ? p : 5500;
            using var resp = await IntegratedServerHttp.GetAsync($"http://127.0.0.1:{port}/api/v1/health");
            var running = resp.IsSuccessStatusCode;
            IntegratedServerStatusText.Text = running
                ? $"● Server draait (API-poort {port}, Web-poort {IntegratedServerWebPortBox.Text})"
                : "● Server reageert niet";
            IntegratedServerStatusText.Foreground = (Brush)FindResource(running ? "Success" : "Warning");
            IntegratedServerStartButton.IsEnabled = !running;
            IntegratedServerStopButton.IsEnabled = running;
        }
        catch (Exception)
        {
            IntegratedServerStatusText.Text = "● Server gestopt";
            IntegratedServerStatusText.Foreground = (Brush)FindResource("Muted");
            IntegratedServerStartButton.IsEnabled = true;
            IntegratedServerStopButton.IsEnabled = false;
        }
    }

    private async void IntegratedServerStart_Click(object sender, RoutedEventArgs e)
    {
        var exe = ResolveServerExePath();
        if (exe is null)
        {
            WpfMessageBox.Show("RotationOne.Server.exe werd niet gevonden.", "Server starten", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (!SaveIntegratedServerConfig()) return;

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = exe,
                WorkingDirectory = Path.GetDirectoryName(exe)!,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            _managedServerProcess = Process.Start(psi);
            IntegratedServerStatusText.Text = "● Server wordt gestart…";
            await Task.Delay(1200);
            await RefreshIntegratedServerStatusAsync();
        }
        catch (Exception ex)
        {
            WpfMessageBox.Show("Server kon niet worden gestart: " + ex.Message, "Server", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void IntegratedServerStop_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_managedServerProcess is { HasExited: false })
                _managedServerProcess.Kill(entireProcessTree: true);

            foreach (var proc in Process.GetProcessesByName("RotationOne.Server"))
            {
                try { proc.Kill(entireProcessTree: true); } catch (Exception) { }
            }
            await Task.Delay(400);
            await RefreshIntegratedServerStatusAsync();
        }
        catch (Exception ex)
        {
            WpfMessageBox.Show("Server kon niet worden gestopt: " + ex.Message, "Server", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void IntegratedServerOpenWeb_Click(object sender, RoutedEventArgs e)
    {
        var port = int.TryParse(IntegratedServerWebPortBox.Text, out var p) ? p : 5501;
        Process.Start(new ProcessStartInfo($"http://127.0.0.1:{port}") { UseShellExecute = true });
    }

    private void IntegratedServerBrowseProject_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "Rotation One project (*.vmp)|*.vmp|Alle bestanden|*.*" };
        if (dlg.ShowDialog(this) == true)
            IntegratedServerProjectBox.Text = dlg.FileName;
    }

    private void IntegratedServerUseCurrentProject_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_currentProjectPath))
        {
            WpfMessageBox.Show("Er is momenteel geen .vmp-projectbestand geopend.", "Server", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        IntegratedServerProjectBox.Text = _currentProjectPath;
    }

    private void IntegratedServerSaveConfig_Click(object sender, RoutedEventArgs e)
    {
        SaveIntegratedServerConfig();
    }
}

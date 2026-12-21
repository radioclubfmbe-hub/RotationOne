using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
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
    private readonly StringBuilder _integratedServerLog = new();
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
            IntegratedServerBackupBox.Text = obj["BackupFolder"]?.GetValue<string>() ?? "";
            IntegratedServerUploadBox.Text = obj["UploadAudioRoot"]?.GetValue<string>() ?? "";
            IntegratedServerTrafficBox.Text = obj["TrafficRoot"]?.GetValue<string>() ?? "";
            IntegratedServerExportBox.Text = obj["ExportRoot"]?.GetValue<string>() ?? "";
            IntegratedServerPlayoutRootBox.Text = obj["PlayoutPathRoot"]?.GetValue<string>() ?? IntegratedServerExportBox.Text;
            IntegratedServerMldbBox.Text = obj["ServerMairListDatabasePath"]?.GetValue<string>() ?? "";
            IntegratedServerMldbReadOnlyCheck.IsChecked = obj["ServerMairListReadOnly"]?.GetValue<bool>() ?? true;
            IntegratedServerOriginalPathsCheck.IsChecked = obj["UseOriginalMairListPathsDirectly"]?.GetValue<bool>() ?? true;
            IntegratedServerFileRecoveryCheck.IsChecked = obj["FileNameRecoveryEnabled"]?.GetValue<bool>() ?? true;
            IntegratedServerAudioRootsBox.Text = string.Join(Environment.NewLine, ReadJsonStringArray(obj["AllowedAudioRoots"]));
            IntegratedServerDbRootsBox.Text = string.Join(Environment.NewLine, ReadJsonStringArray(obj["AllowedDatabaseRoots"]));

            if (obj["AudioPathMappings"] is JsonArray audioMaps)
            {
                IntegratedServerAudioMappingsBox.Text = string.Join(Environment.NewLine,
                    audioMaps.OfType<JsonObject>()
                        .Where(x => x["Enabled"]?.GetValue<bool>() != false)
                        .Select(x => $"{x["SourceRoot"]?.GetValue<string>()} => {x["ServerRoot"]?.GetValue<string>()}"));
            }
            if (obj["PlayoutPathMappings"] is JsonArray playoutMaps)
            {
                IntegratedServerPlayoutMappingsBox.Text = string.Join(Environment.NewLine,
                    playoutMaps.OfType<JsonObject>()
                        .Where(x => x["Enabled"]?.GetValue<bool>() != false)
                        .Select(x => $"{x["ServerRoot"]?.GetValue<string>()} => {x["PlayoutRoot"]?.GetValue<string>()}"));
            }
        }
        catch (Exception ex)
        {
            IntegratedServerStatusText.Text = "● Configuratie kon niet worden gelezen: " + ex.Message;
        }
    }

    private static IEnumerable<string> ReadJsonStringArray(JsonNode? node) =>
        node is JsonArray arr
            ? arr.Select(x => x?.GetValue<string>() ?? "").Where(x => !string.IsNullOrWhiteSpace(x))
            : Array.Empty<string>();

    private static JsonArray ToJsonLines(string text)
    {
        var arr = new JsonArray();
        foreach (var line in (text ?? "")
            .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.Trim())
            .Where(x => x.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase))
        {
            arr.Add(line);
        }
        return arr;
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
        if (!string.IsNullOrWhiteSpace(IntegratedServerDataFolderBox.Text)) obj["DataFolder"] = IntegratedServerDataFolderBox.Text.Trim();
        if (!string.IsNullOrWhiteSpace(IntegratedServerBackupBox.Text)) obj["BackupFolder"] = IntegratedServerBackupBox.Text.Trim();
        if (!string.IsNullOrWhiteSpace(IntegratedServerUploadBox.Text)) obj["UploadAudioRoot"] = IntegratedServerUploadBox.Text.Trim();
        if (!string.IsNullOrWhiteSpace(IntegratedServerTrafficBox.Text)) obj["TrafficRoot"] = IntegratedServerTrafficBox.Text.Trim();
        if (!string.IsNullOrWhiteSpace(IntegratedServerExportBox.Text)) obj["ExportRoot"] = IntegratedServerExportBox.Text.Trim();
        obj["PlayoutPathRoot"] = string.IsNullOrWhiteSpace(IntegratedServerPlayoutRootBox.Text)
            ? IntegratedServerExportBox.Text.Trim()
            : IntegratedServerPlayoutRootBox.Text.Trim();
        obj["ServerMairListDatabasePath"] = IntegratedServerMldbBox.Text.Trim();
        obj["ServerMairListReadOnly"] = IntegratedServerMldbReadOnlyCheck.IsChecked == true;
        obj["UseOriginalMairListPathsDirectly"] = IntegratedServerOriginalPathsCheck.IsChecked == true;
        obj["FileNameRecoveryEnabled"] = IntegratedServerFileRecoveryCheck.IsChecked == true;
        obj["AllowedAudioRoots"] = ToJsonLines(IntegratedServerAudioRootsBox.Text);
        obj["AllowedDatabaseRoots"] = ToJsonLines(IntegratedServerDbRootsBox.Text);

        var audioMaps = new JsonArray();
        foreach (var line in (IntegratedServerAudioMappingsBox.Text ?? "").Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = line.Split(new[] { "=>" }, 2, StringSplitOptions.TrimEntries);
            if (parts.Length == 2 && parts[0].Length > 0 && parts[1].Length > 0)
                audioMaps.Add(new JsonObject { ["Enabled"] = true, ["SourceRoot"] = parts[0], ["ServerRoot"] = parts[1], ["Description"] = "Ingebouwde Console" });
        }
        obj["AudioPathMappings"] = audioMaps;

        var playoutMaps = new JsonArray();
        foreach (var line in (IntegratedServerPlayoutMappingsBox.Text ?? "").Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = line.Split(new[] { "=>" }, 2, StringSplitOptions.TrimEntries);
            if (parts.Length == 2 && parts[0].Length > 0 && parts[1].Length > 0)
                playoutMaps.Add(new JsonObject { ["Enabled"] = true, ["ServerRoot"] = parts[0], ["PlayoutRoot"] = parts[1], ["Description"] = "Ingebouwde Console" });
        }
        obj["PlayoutPathMappings"] = playoutMaps;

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
        AppendIntegratedServerLog("Serverinstellingen opgeslagen in serverconfig.json.");
        return true;
    }

    private void AppendIntegratedServerLog(string line)
    {
        if (string.IsNullOrWhiteSpace(line)) return;
        Dispatcher.BeginInvoke(() =>
        {
            if (_integratedServerLog.Length > 24_000)
                _integratedServerLog.Remove(0, _integratedServerLog.Length - 16_000);
            _integratedServerLog.Append('[').Append(DateTime.Now.ToString("HH:mm:ss")).Append("] ").AppendLine(line);
            IntegratedServerConsoleLogBox.Text = _integratedServerLog.ToString();
            IntegratedServerConsoleLogBox.ScrollToEnd();
        });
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
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            _managedServerProcess = new Process { StartInfo = psi, EnableRaisingEvents = true };
            _managedServerProcess.OutputDataReceived += (_, args) => { if (args.Data is not null) AppendIntegratedServerLog(args.Data); };
            _managedServerProcess.ErrorDataReceived += (_, args) => { if (args.Data is not null) AppendIntegratedServerLog("ERR: " + args.Data); };
            _managedServerProcess.Exited += (_, _) => AppendIntegratedServerLog("Serverproces afgesloten.");
            _managedServerProcess.Start();
            _managedServerProcess.BeginOutputReadLine();
            _managedServerProcess.BeginErrorReadLine();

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
            AppendIntegratedServerLog("Server gestopt.");
            await Task.Delay(400);
            await RefreshIntegratedServerStatusAsync();
        }
        catch (Exception ex)
        {
            WpfMessageBox.Show("Server kon niet worden gestopt: " + ex.Message, "Server", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async void IntegratedServerRestart_Click(object sender, RoutedEventArgs e)
    {
        IntegratedServerStop_Click(sender, e);
        await Task.Delay(800);
        IntegratedServerStart_Click(sender, e);
    }

    private async void IntegratedServerTestApi_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var port = int.TryParse(IntegratedServerApiPortBox.Text, out var p) ? p : 5500;
            var body = await IntegratedServerHttp.GetStringAsync($"http://127.0.0.1:{port}/api/health");
            AppendIntegratedServerLog($"API OK ({port}): {body}");
            StatusText.Text = $"●  Server API OK (poort {port})";
        }
        catch (Exception ex)
        {
            AppendIntegratedServerLog($"API-test mislukt: {ex.Message}");
            StatusText.Text = "●  Server API-test mislukt.";
        }
    }

    private void IntegratedServerOpenWeb_Click(object sender, RoutedEventArgs e)
    {
        var port = int.TryParse(IntegratedServerWebPortBox.Text, out var p) ? p : 5501;
        Process.Start(new ProcessStartInfo($"http://127.0.0.1:{port}") { UseShellExecute = true });
    }

    private void IntegratedServerFirewall_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var exe = ResolveServerExePath();
            var serverDir = exe is not null ? Path.GetDirectoryName(exe)! : AppContext.BaseDirectory;
            var script = Path.Combine(serverDir, "Tools", "OPEN_ROTATION_ONE_FIREWALL.cmd");
            if (!File.Exists(script))
            {
                WpfMessageBox.Show($"Firewall-script niet gevonden: {script}", "Server", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            Process.Start(new ProcessStartInfo(script)
            {
                UseShellExecute = true,
                Verb = "runas",
                WorkingDirectory = Path.GetDirectoryName(script)!
            });
        }
        catch (Exception ex)
        {
            WpfMessageBox.Show("Firewall-tool kon niet starten: " + ex.Message, "Server", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void IntegratedServerBrowseProject_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "Rotation One project (*.vmp)|*.vmp|Alle bestanden|*.*" };
        if (dlg.ShowDialog(this) == true)
            IntegratedServerProjectBox.Text = dlg.FileName;
    }

    private void IntegratedServerBrowseMldb_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "mAirList database (*.mldb)|*.mldb|Alle bestanden|*.*" };
        if (dlg.ShowDialog(this) == true)
            IntegratedServerMldbBox.Text = dlg.FileName;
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

    private void IntegratedServerClearLog_Click(object sender, RoutedEventArgs e)
    {
        _integratedServerLog.Clear();
        IntegratedServerConsoleLogBox.Clear();
    }
}

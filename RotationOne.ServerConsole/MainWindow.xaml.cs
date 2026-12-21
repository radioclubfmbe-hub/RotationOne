using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using System.Windows;
using Microsoft.Win32;

namespace RotationOne.ServerConsole;

public partial class MainWindow : Window
{
    readonly string _serverFolder;
    readonly string _configPath;
    JsonObject _cfg = new();
    public MainWindow()
    {
        InitializeComponent();
        var assemblyVersion = typeof(MainWindow).Assembly.GetName().Version;
        var visibleVersion = assemblyVersion is null ? "0.0.0" : $"{assemblyVersion.Major}.{assemblyVersion.Minor}.{Math.Max(0, assemblyVersion.Build)}";
        Title = $"Rotation One Server Console {visibleVersion}";
        var here = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        _serverFolder = File.Exists(Path.Combine(here, "serverconfig.json")) ? here : Directory.GetParent(here)?.FullName ?? here;
        _configPath = Path.Combine(_serverFolder, "serverconfig.json");
        ConfigPathText.Text = _configPath;
        LoadConfig();
    }
    void LoadConfig()
    {
        try
        {
            _cfg = File.Exists(_configPath) ? JsonNode.Parse(File.ReadAllText(_configPath))?.AsObject() ?? new JsonObject() : new JsonObject();
            ApiPortEdit.Text = Get("Port", "5500"); WebPortEdit.Text = Get("WebPort", "5501"); WebEnabledCheck.IsChecked = GetBool("WebUiEnabled", true);
            ProjectPathEdit.Text = Get("ProjectPath"); DataFolderEdit.Text = Get("DataFolder"); BackupFolderEdit.Text = Get("BackupFolder"); UploadRootEdit.Text = Get("UploadAudioRoot"); TrafficRootEdit.Text = Get("TrafficRoot"); ExportRootEdit.Text = Get("ExportRoot"); PlayoutRootEdit.Text = Get("PlayoutPathRoot", ExportRootEdit.Text);
            ServerDatabasePathEdit.Text = Get("ServerMairListDatabasePath"); ServerDatabaseReadOnlyCheck.IsChecked = GetBool("ServerMairListReadOnly", true); UseOriginalMairListPathsCheck.IsChecked = GetBool("UseOriginalMairListPathsDirectly", true);
            AudioRootsEdit.Text = string.Join(Environment.NewLine, GetArray("AllowedAudioRoots")); DatabaseRootsEdit.Text = string.Join(Environment.NewLine, GetArray("AllowedDatabaseRoots"));
            FileRecoveryCheck.IsChecked = GetBool("FileNameRecoveryEnabled", true);
            if (_cfg["AudioPathMappings"] is JsonArray audioMaps)
                AudioMappingsEdit.Text = string.Join(Environment.NewLine, audioMaps.OfType<JsonObject>().Where(x => x["Enabled"]?.GetValue<bool>() != false).Select(x => $"{x["SourceRoot"]?.GetValue<string>()} => {x["ServerRoot"]?.GetValue<string>()}"));
            if (_cfg["PlayoutPathMappings"] is JsonArray maps)
                MappingsEdit.Text = string.Join(Environment.NewLine, maps.OfType<JsonObject>().Where(x => x["Enabled"]?.GetValue<bool>() != false).Select(x => $"{x["ServerRoot"]?.GetValue<string>()} => {x["PlayoutRoot"]?.GetValue<string>()}"));
            var projectStatus = File.Exists(ProjectPathEdit.Text) ? "Centraal project gevonden" : "WAARSCHUWING: centraal .vmp-bestand bestaat niet";
            StatusText.Text = $"Configuratie geladen. {projectStatus}. " +
                              $"Server-audiomappen: {GetArray("AllowedAudioRoots").Count()}. " +
                              $"Bron→server mappings: {((_cfg["AudioPathMappings"] as JsonArray)?.Count ?? 0)}. " +
                              $"Playout mappings: {((_cfg["PlayoutPathMappings"] as JsonArray)?.Count ?? 0)}.";
        }
        catch(Exception ex){ StatusText.Text="Configuratie kon niet worden geladen: "+ex.Message; }
    }
    string Get(string key,string fallback="") => _cfg[key]?.ToString() ?? fallback;
    bool GetBool(string key,bool fallback) => _cfg[key] is JsonValue v && v.TryGetValue<bool>(out var b) ? b : fallback;
    IEnumerable<string> GetArray(string key) => _cfg[key] is JsonArray a ? a.Select(x=>x?.GetValue<string>()??"").Where(x=>!string.IsNullOrWhiteSpace(x)) : Array.Empty<string>();
    static JsonArray Lines(string text) { var a=new JsonArray(); foreach(var x in text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Select(x=>x.Trim()).Where(x=>x.Length>0).Distinct(StringComparer.OrdinalIgnoreCase)) a.Add(x); return a; }
    void Save_Click(object sender,RoutedEventArgs e) => SaveConfig();
    bool SaveConfig()
    {
        try
        {
            if(!int.TryParse(ApiPortEdit.Text,out var api)||api<1||api>65535) throw new InvalidOperationException("Ongeldige API-poort.");
            if(!int.TryParse(WebPortEdit.Text,out var web)||web<1||web>65535||web==api) throw new InvalidOperationException("Ongeldige webpoort of gelijk aan API-poort.");
            _cfg["Port"]=api; _cfg["WebPort"]=web; _cfg["WebUiEnabled"]=WebEnabledCheck.IsChecked==true; _cfg["BindAddress"] ??= "0.0.0.0";
            _cfg["ProjectPath"]=ProjectPathEdit.Text.Trim(); _cfg["DataFolder"]=DataFolderEdit.Text.Trim(); _cfg["BackupFolder"]=BackupFolderEdit.Text.Trim(); _cfg["UploadAudioRoot"]=UploadRootEdit.Text.Trim(); _cfg["TrafficRoot"]=TrafficRootEdit.Text.Trim(); _cfg["ExportRoot"]=ExportRootEdit.Text.Trim(); _cfg["PlayoutPathRoot"]=string.IsNullOrWhiteSpace(PlayoutRootEdit.Text)?ExportRootEdit.Text.Trim():PlayoutRootEdit.Text.Trim();
            _cfg["ServerMairListDatabasePath"] = ServerDatabasePathEdit.Text.Trim(); _cfg["ServerMairListReadOnly"] = ServerDatabaseReadOnlyCheck.IsChecked == true; _cfg["UseOriginalMairListPathsDirectly"] = UseOriginalMairListPathsCheck.IsChecked == true;
            _cfg["AllowedAudioRoots"]=Lines(AudioRootsEdit.Text);
            var databaseRoots = Lines(DatabaseRootsEdit.Text);
            if (!string.IsNullOrWhiteSpace(ServerDatabasePathEdit.Text))
            {
                try
                {
                    var dbDir = Path.GetDirectoryName(Path.GetFullPath(ServerDatabasePathEdit.Text.Trim()));
                    if (!string.IsNullOrWhiteSpace(dbDir) && !databaseRoots.Any(x => string.Equals(x?.GetValue<string>(), dbDir, StringComparison.OrdinalIgnoreCase))) databaseRoots.Add(dbDir);
                }
                catch { }
            }
            _cfg["AllowedDatabaseRoots"] = databaseRoots; _cfg["FileNameRecoveryEnabled"]=FileRecoveryCheck.IsChecked==true;
            var audioMaps=new JsonArray(); foreach(var line in AudioMappingsEdit.Text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){var parts=line.Split(new[]{"=>"},2,StringSplitOptions.TrimEntries); if(parts.Length==2&&parts[0].Length>0&&parts[1].Length>0) audioMaps.Add(new JsonObject{{"Enabled",true},{"SourceRoot",parts[0]},{"ServerRoot",parts[1]},{"Description","Server Console"}});} _cfg["AudioPathMappings"]=audioMaps;
            var maps=new JsonArray(); foreach(var line in MappingsEdit.Text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){var parts=line.Split(new[]{"=>"},2,StringSplitOptions.TrimEntries); if(parts.Length==2&&parts[0].Length>0&&parts[1].Length>0) maps.Add(new JsonObject{{"Enabled",true},{"ServerRoot",parts[0]},{"PlayoutRoot",parts[1]},{"Description","Server Console"}});} _cfg["PlayoutPathMappings"]=maps;
            var jsonOptions = new JsonSerializerOptions
            {
                WriteIndented = true,
                TypeInfoResolver = new DefaultJsonTypeInfoResolver()
            };
            File.WriteAllText(_configPath, _cfg.ToJsonString(jsonOptions)); StatusText.Text="Configuratie opgeslagen. Herstart de server om poorten/paden volledig toe te passen."; return true;
        } catch(Exception ex){StatusText.Text="Opslaan mislukt: "+ex.Message;return false;}
    }
    void BrowseProject_Click(object sender,RoutedEventArgs e){var d=new OpenFileDialog{Filter="Rotation One project (*.vmp)|*.vmp|Alle bestanden|*.*"};if(d.ShowDialog(this)==true)ProjectPathEdit.Text=d.FileName;}
    void BrowseServerDatabase_Click(object sender, RoutedEventArgs e){var d=new OpenFileDialog{Filter="mAirList database (*.mldb)|*.mldb|Alle bestanden|*.*", FileName=ServerDatabasePathEdit.Text};if(d.ShowDialog(this)==true)ServerDatabasePathEdit.Text=d.FileName;}

    void OpenProjectMappings_Click(object sender, RoutedEventArgs e)
    {
        if (!SaveConfig()) return;
        var window = new ProjectMappingAssistantWindow(_configPath, ProjectPathEdit.Text.Trim()) { Owner = this };
        window.ShowDialog();
        LoadConfig();
    }

    void OpenUsers_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var dataFolder = DataFolderEdit.Text.Trim();
            if (string.IsNullOrWhiteSpace(dataFolder)) throw new InvalidOperationException("Vul eerst de ServerData-map in.");
            Directory.CreateDirectory(dataFolder);
            var window = new UserManagementWindow(dataFolder) { Owner = this };
            window.ShowDialog();
        }
        catch (Exception ex) { StatusText.Text = "Gebruikersbeheer kon niet openen: " + ex.Message; }
    }
    void OpenApiKeys_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!SaveConfig()) return;
            var window = new IntegrationApiKeyManagementWindow(_configPath) { Owner = this };
            window.ShowDialog();
            LoadConfig();
        }
        catch (Exception ex) { StatusText.Text = "API-keybeheer kon niet openen: " + ex.Message; }
    }

    string ServerExe => Path.Combine(_serverFolder,"RotationOne.Server.exe");
    void Start_Click(object sender,RoutedEventArgs e){if(!SaveConfig())return; try{if(!File.Exists(ServerExe))throw new FileNotFoundException("RotationOne.Server.exe niet gevonden",ServerExe);Process.Start(new ProcessStartInfo(ServerExe){WorkingDirectory=_serverFolder,UseShellExecute=true});StatusText.Text="Server gestart.";}catch(Exception ex){StatusText.Text=ex.Message;}}
    void Stop_Click(object sender,RoutedEventArgs e){try{var n=0;foreach(var p in Process.GetProcessesByName("RotationOne.Server")){p.Kill(true);n++;}StatusText.Text=n==0?"Er draaide geen RotationOne.Server-proces.":$"{n} serverproces(sen) gestopt.";}catch(Exception ex){StatusText.Text=ex.Message;}}
    async void Restart_Click(object sender,RoutedEventArgs e){if(!SaveConfig())return;Stop_Click(sender,e);await Task.Delay(800);Start_Click(sender,e);}
    async void Test_Click(object sender,RoutedEventArgs e){try{using var c=new HttpClient{Timeout=TimeSpan.FromSeconds(5)};var t=await c.GetStringAsync($"http://127.0.0.1:{ApiPortEdit.Text}/api/health");StatusText.Text="API OK: "+t;}catch(Exception ex){StatusText.Text="API-test mislukt: "+ex.Message;}}
    void OpenWeb_Click(object sender,RoutedEventArgs e){try{Process.Start(new ProcessStartInfo($"http://127.0.0.1:{WebPortEdit.Text}/"){UseShellExecute=true});}catch(Exception ex){StatusText.Text=ex.Message;}}
    void OpenServerClient_Click(object sender,RoutedEventArgs e){try{var exe=Path.Combine(_serverFolder,"ServerClient","RotationOne.ServerClient.exe");if(!File.Exists(exe))throw new FileNotFoundException("RotationOne.ServerClient.exe niet gevonden. Voer MAAK_ALLE_EXE.cmd uit en kopieer de volledige Server-map.",exe);Process.Start(new ProcessStartInfo(exe){WorkingDirectory=Path.GetDirectoryName(exe)!,UseShellExecute=true});StatusText.Text="Volledige Server Client gestart.";}catch(Exception ex){StatusText.Text="Server Client kon niet starten: "+ex.Message;}}
    void Firewall_Click(object sender,RoutedEventArgs e){try{var f=Path.Combine(_serverFolder,"Tools","OPEN_ROTATION_ONE_FIREWALL.cmd");if(!File.Exists(f))throw new FileNotFoundException("Firewall-tool niet gevonden",f);Process.Start(new ProcessStartInfo(f){UseShellExecute=true,Verb="runas",WorkingDirectory=Path.GetDirectoryName(f)!});}catch(Exception ex){StatusText.Text=ex.Message;}}
}

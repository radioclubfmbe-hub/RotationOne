using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using System.Windows;
using System.Windows.Controls;

namespace RotationOne.ServerConsole;

public partial class IntegrationApiKeyManagementWindow : Window
{
    readonly string _configPath;
    JsonObject _cfg = new();
    public ObservableCollection<IntegrationApiKeyRow1537> Keys { get; } = new();

    public IntegrationApiKeyManagementWindow(string configPath)
    {
        InitializeComponent();
        DataContext = this;
        _configPath = configPath;
        LoadConfig();
    }

    void LoadConfig()
    {
        try
        {
            _cfg = File.Exists(_configPath)
                ? JsonNode.Parse(File.ReadAllText(_configPath))?.AsObject() ?? new JsonObject()
                : new JsonObject();

            IntegrationEnabledCheck.IsChecked = GetBool("PlayoutIntegrationEnabled", true);
            LoopbackWithoutKeyCheck.IsChecked = GetBool("IntegrationAllowLoopbackWithoutKey", true);
            ScheduleDaysEdit.Text = GetInt("IntegrationScheduleDays", 7).ToString();

            Keys.Clear();
            if (_cfg["IntegrationApiKeys"] is JsonArray array)
            {
                foreach (var obj in array.OfType<JsonObject>())
                    Keys.Add(IntegrationApiKeyRow1537.FromJson(obj));
            }

            // Migratie van <= 1.5.36: de bestaande key blijft exact dezelfde key.
            if (Keys.Count == 0)
            {
                var legacy = _cfg["IntegrationApiKey"]?.GetValue<string>()?.Trim() ?? "";
                Keys.Add(IntegrationApiKeyRow1537.Create("Standaard / legacy", string.IsNullOrWhiteSpace(legacy) ? GenerateSecret() : legacy));
            }

            KeysGrid.SelectedIndex = Keys.Count > 0 ? 0 : -1;
            RefreshSelectedSecret();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "API-keyconfiguratie kon niet worden geladen:\n" + ex.Message, "Rotation One", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    bool GetBool(string key, bool fallback) => _cfg[key] is JsonValue v && v.TryGetValue<bool>(out var b) ? b : fallback;
    int GetInt(string key, int fallback) => _cfg[key] is JsonValue v && v.TryGetValue<int>(out var i) ? i : fallback;

    static string GenerateSecret() => "ro1_" + Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();

    IntegrationApiKeyRow1537? Selected => KeysGrid.SelectedItem as IntegrationApiKeyRow1537;

    void KeysGrid_SelectionChanged(object sender, SelectionChangedEventArgs e) => RefreshSelectedSecret();

    void RefreshSelectedSecret() => SelectedKeyText.Text = Selected?.Key ?? "";

    void NewKey_Click(object sender, RoutedEventArgs e)
    {
        var baseName = "Nieuwe integratie";
        var name = baseName;
        var n = 2;
        while (Keys.Any(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase))) name = $"{baseName} {n++}";
        var row = IntegrationApiKeyRow1537.Create(name, GenerateSecret());
        Keys.Add(row);
        KeysGrid.SelectedItem = row;
        KeysGrid.ScrollIntoView(row);
        RefreshSelectedSecret();
        Clipboard.SetText(row.Key);
        MessageBox.Show(this, "Nieuwe API-key gemaakt en naar het klembord gekopieerd. Geef de sleutel alleen aan de toepassing die hem nodig heeft.", "Nieuwe API-key", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    void RotateKey_Click(object sender, RoutedEventArgs e)
    {
        var row = Selected;
        if (row is null) return;
        if (MessageBox.Show(this, $"Een nieuwe key maken voor '{row.Name}'? De huidige key werkt na opslaan + serverherstart niet meer.", "API-key roteren", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        row.Key = GenerateSecret();
        row.CreatedUtc = DateTimeOffset.UtcNow;
        KeysGrid.Items.Refresh();
        RefreshSelectedSecret();
        Clipboard.SetText(row.Key);
    }

    void ToggleKey_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } row) return;
        row.Enabled = !row.Enabled;
        KeysGrid.Items.Refresh();
    }

    void DeleteKey_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } row) return;
        if (Keys.Count <= 1)
        {
            MessageBox.Show(this, "Laat minstens één API-key bestaan. Je kunt de laatste key wel intrekken door 'Aan' uit te zetten.", "Rotation One", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (MessageBox.Show(this, $"API-key '{row.Name}' definitief verwijderen?", "API-key verwijderen", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        Keys.Remove(row);
        RefreshSelectedSecret();
    }

    void AllPermissions_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } row) return;
        row.ReadStatus = row.ReadStations = row.ReadSchedules = row.ReadMedia = row.ReadMusic = row.ReadCharts = row.WriteCharts = row.WritePlayoutStatus = row.WriteSchedules = row.Realtime = true;
        KeysGrid.Items.Refresh();
    }

    void ReadOnlyPermissions_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } row) return;
        row.ReadStatus = row.ReadStations = row.ReadSchedules = row.ReadMedia = row.ReadMusic = row.ReadCharts = true;
        row.WriteCharts = row.WritePlayoutStatus = row.WriteSchedules = false;
        row.Realtime = true;
        KeysGrid.Items.Refresh();
    }

    void CopySelectedKey_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } row || string.IsNullOrWhiteSpace(row.Key)) return;
        Clipboard.SetText(row.Key);
    }

    void Save_Click(object sender, RoutedEventArgs e)
    {
        if (SaveConfig())
            MessageBox.Show(this, "API-keybeheer opgeslagen. Herstart RotationOne.Server zodat nieuwe, gewijzigde of ingetrokken keys actief worden.", "Rotation One", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    bool SaveConfig()
    {
        try
        {
            if (!int.TryParse(ScheduleDaysEdit.Text, out var scheduleDays) || scheduleDays < 1 || scheduleDays > 14)
                throw new InvalidOperationException("IntegrationScheduleDays moet tussen 1 en 14 liggen.");
            if (Keys.Count == 0) throw new InvalidOperationException("Er moet minstens één API-key bestaan.");

            foreach (var row in Keys)
            {
                row.Name = (row.Name ?? "").Trim();
                row.Key = (row.Key ?? "").Trim();
                if (string.IsNullOrWhiteSpace(row.Name)) throw new InvalidOperationException("Elke API-key moet een naam hebben.");
                if (string.IsNullOrWhiteSpace(row.Key)) throw new InvalidOperationException($"API-key '{row.Name}' heeft geen sleutel.");
            }
            if (Keys.GroupBy(x => x.Key, StringComparer.Ordinal).Any(g => g.Count() > 1))
                throw new InvalidOperationException("Twee integraties gebruiken dezelfde API-key. Roteer één van beide keys.");

            _cfg["PlayoutIntegrationEnabled"] = IntegrationEnabledCheck.IsChecked == true;
            _cfg["IntegrationAllowLoopbackWithoutKey"] = LoopbackWithoutKeyCheck.IsChecked == true;
            _cfg["IntegrationScheduleDays"] = scheduleDays;
            _cfg["IntegrationApiKey"] = ""; // deprecated sinds 1.5.37; voorkomt dat een verwijderde legacy key geldig blijft.

            var arr = new JsonArray();
            foreach (var row in Keys) arr.Add(row.ToJson());
            _cfg["IntegrationApiKeys"] = arr;

            var options = new JsonSerializerOptions { WriteIndented = true, TypeInfoResolver = new DefaultJsonTypeInfoResolver() };
            var temp = _configPath + ".apikeys.tmp";
            File.WriteAllText(temp, _cfg.ToJsonString(options));
            File.Move(temp, _configPath, true);
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Opslaan mislukt:\n" + ex.Message, "Rotation One", MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }
    }

    void Close_Click(object sender, RoutedEventArgs e) => Close();
}

public sealed class IntegrationApiKeyRow1537 : INotifyPropertyChanged
{
    string _name = "Integration";
    string _key = "";
    bool _enabled = true;
    bool _readStatus = true, _readStations = true, _readSchedules = true, _readMedia = true, _readMusic = true, _readCharts = true, _writeCharts = false, _writePlayoutStatus = true, _writeSchedules = true, _realtime = true;
    DateTimeOffset _createdUtc = DateTimeOffset.UtcNow;

    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get => _name; set { _name = value; Changed(); } }
    public string Key { get => _key; set { _key = value; Changed(); Changed(nameof(Preview)); } }
    public bool Enabled { get => _enabled; set { _enabled = value; Changed(); } }
    public bool ReadStatus { get => _readStatus; set { _readStatus = value; Changed(); } }
    public bool ReadStations { get => _readStations; set { _readStations = value; Changed(); } }
    public bool ReadSchedules { get => _readSchedules; set { _readSchedules = value; Changed(); } }
    public bool ReadMedia { get => _readMedia; set { _readMedia = value; Changed(); } }
    public bool ReadMusic { get => _readMusic; set { _readMusic = value; Changed(); } }
    public bool ReadCharts { get => _readCharts; set { _readCharts = value; Changed(); } }
    public bool WriteCharts { get => _writeCharts; set { _writeCharts = value; Changed(); } }
    public bool WritePlayoutStatus { get => _writePlayoutStatus; set { _writePlayoutStatus = value; Changed(); } }
    public bool WriteSchedules { get => _writeSchedules; set { _writeSchedules = value; Changed(); } }
    public bool Realtime { get => _realtime; set { _realtime = value; Changed(); } }
    public DateTimeOffset CreatedUtc { get => _createdUtc; set { _createdUtc = value; Changed(); Changed(nameof(CreatedUtcText)); } }
    public string Preview => string.IsNullOrWhiteSpace(Key) ? "(geen key)" : Key.Length <= 15 ? Key : Key[..10] + "••••" + Key[^4..];
    public string CreatedUtcText => CreatedUtc.ToUniversalTime().ToString("yyyy-MM-dd HH:mm");

    public static IntegrationApiKeyRow1537 Create(string name, string key) => new() { Name = name, Key = key, CreatedUtc = DateTimeOffset.UtcNow };

    public static IntegrationApiKeyRow1537 FromJson(JsonObject obj)
    {
        static bool B(JsonObject o, string k, bool f = true) => o[k] is JsonValue v && v.TryGetValue<bool>(out var b) ? b : f;
        var row = new IntegrationApiKeyRow1537
        {
            Id = obj["Id"]?.GetValue<string>() ?? Guid.NewGuid().ToString("N"),
            Name = obj["Name"]?.GetValue<string>() ?? "Integration",
            Key = obj["Key"]?.GetValue<string>() ?? "",
            Enabled = B(obj, "Enabled"),
            ReadStatus = B(obj, "ReadStatus"),
            ReadStations = B(obj, "ReadStations"),
            ReadSchedules = B(obj, "ReadSchedules"),
            ReadMedia = B(obj, "ReadMedia"),
            ReadMusic = B(obj, "ReadMusic"),
            ReadCharts = B(obj, "ReadCharts"),
            WriteCharts = B(obj, "WriteCharts", false),
            WritePlayoutStatus = B(obj, "WritePlayoutStatus"),
            WriteSchedules = B(obj, "WriteSchedules"),
            Realtime = B(obj, "Realtime")
        };
        if (obj["CreatedUtc"] is JsonValue cv && cv.TryGetValue<DateTimeOffset>(out var created)) row.CreatedUtc = created;
        return row;
    }

    public JsonObject ToJson() => new()
    {
        ["Id"] = string.IsNullOrWhiteSpace(Id) ? Guid.NewGuid().ToString("N") : Id,
        ["Name"] = Name,
        ["Key"] = Key,
        ["Enabled"] = Enabled,
        ["ReadStatus"] = ReadStatus,
        ["ReadStations"] = ReadStations,
        ["ReadSchedules"] = ReadSchedules,
        ["ReadMedia"] = ReadMedia,
        ["ReadMusic"] = ReadMusic,
        ["ReadCharts"] = ReadCharts,
        ["WriteCharts"] = WriteCharts,
        ["WritePlayoutStatus"] = WritePlayoutStatus,
        ["WriteSchedules"] = WriteSchedules,
        ["Realtime"] = Realtime,
        ["CreatedUtc"] = CreatedUtc
    };

    public event PropertyChangedEventHandler? PropertyChanged;
    void Changed([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using System.Windows;
using Microsoft.Win32;

namespace RotationOne.ServerConsole;

public partial class ProjectMappingAssistantWindow : Window
{
    readonly string _configPath;
    readonly ObservableCollection<MappingSuggestionRow1514> _rows = new();
    readonly HashSet<string> _sourceFiles = new(StringComparer.OrdinalIgnoreCase);
    readonly List<(string Source, string Server)> _pairedFiles = new();
    List<string> _allowedAudioRoots = new();
    bool _useOriginalPathsDirectly = true;

    public ProjectMappingAssistantWindow(string configPath, string projectPath)
    {
        InitializeComponent();
        _configPath = configPath;
        ProjectPathText.Text = projectPath;
        MappingsGrid.ItemsSource = _rows;
        Loaded += (_, _) => Analyze();
    }

    void Analyze_Click(object sender, RoutedEventArgs e) => Analyze();

    void Analyze()
    {
        try
        {
            _rows.Clear();
            _sourceFiles.Clear();
            _pairedFiles.Clear();
            LogicalFoldersText.Clear();

            if (!File.Exists(ProjectPathText.Text))
                throw new FileNotFoundException("Het centrale .vmp-bestand werd niet gevonden.", ProjectPathText.Text);

            var config = LoadJsonObject(_configPath);
            _allowedAudioRoots = ReadStringArray(config, "AllowedAudioRoots").ToList();
            _useOriginalPathsDirectly = config["UseOriginalMairListPathsDirectly"] is not JsonValue directValue || !directValue.TryGetValue<bool>(out var direct) || direct;
            var existingMappings = ReadExistingMappings(config);

            var root = JsonNode.Parse(File.ReadAllText(ProjectPathText.Text))?.AsObject()
                       ?? throw new InvalidDataException("Het .vmp-bestand bevat geen geldig JSON-object.");

            ReadSongs(root);
            ReadOtherSourceMediaPaths(root);
            var logicalFolders = ReadLogicalFolders(root);
            LogicalFoldersText.Text = logicalFolders.Count == 0
                ? "Geen LocalFolders in dit project gevonden."
                : string.Join(Environment.NewLine, logicalFolders.Take(1000));

            var inferred = BuildInferredMappings();
            var covered = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var suggestion in inferred.OrderByDescending(x => x.Count))
            {
                var sourceRoot = suggestion.SourceRoot;
                var current = existingMappings.TryGetValue(sourceRoot, out var existing) ? existing : suggestion.ServerRoot;
                if (_useOriginalPathsDirectly && Directory.Exists(sourceRoot)) current = sourceRoot;
                var files = _sourceFiles.Where(x => IsUnder(x, sourceRoot)).ToList();
                foreach (var f in files) covered.Add(f);
                _rows.Add(new MappingSuggestionRow1514
                {
                    SourceRoot = sourceRoot,
                    ServerRoot = current,
                    ItemCount = files.Count,
                    Example = files.FirstOrDefault() ?? "",
                    Status = BuildStatus(current, existingMappings.ContainsKey(sourceRoot) ? "Bestaande mapping" : "Automatisch uit songparen")
                });
            }

            foreach (var group in _sourceFiles.Where(x => !covered.Contains(x)).GroupBy(DeriveGeneralRoot, StringComparer.OrdinalIgnoreCase).Where(g => !string.IsNullOrWhiteSpace(g.Key)))
            {
                var sourceRoot = group.Key;
                var existing = FindInheritedMapping(existingMappings, sourceRoot);
                var server = existing.ServerRoot;
                var statusPrefix = string.IsNullOrWhiteSpace(existing.SourceRoot) ? "Nog koppelen" : $"Erft van {existing.SourceRoot}";
                if (_useOriginalPathsDirectly && Directory.Exists(sourceRoot))
                {
                    server = sourceRoot;
                    statusPrefix = "Origineel mAirList-pad bestaat rechtstreeks op server";
                }
                _rows.Add(new MappingSuggestionRow1514
                {
                    SourceRoot = sourceRoot,
                    ServerRoot = server,
                    ItemCount = group.Count(),
                    Example = group.First(),
                    Status = BuildStatus(server, statusPrefix)
                });
            }

            // Bestaande mappings die niet meer door een actueel bestand geraakt worden blijven zichtbaar en behouden.
            foreach (var kv in existingMappings)
            {
                if (_rows.Any(x => x.SourceRoot.Equals(kv.Key, StringComparison.OrdinalIgnoreCase))) continue;
                _rows.Add(new MappingSuggestionRow1514
                {
                    SourceRoot = kv.Key,
                    ServerRoot = kv.Value,
                    ItemCount = _sourceFiles.Count(x => IsUnder(x, kv.Key)),
                    Example = "Bestaande serverconfig-mapping",
                    Status = BuildStatus(kv.Value, "Bestaande mapping")
                });
            }

            SummaryText.Text = $"Project geanalyseerd: {_sourceFiles.Count:N0} unieke bronbestanden, {_pairedFiles.Count:N0} FileName↔ServerFileName-paren, " +
                               $"{logicalFolders.Count:N0} logische bibliotheekfolders. Hiervoor zijn {_rows.Count:N0} hoofdmapping(s) nodig in plaats van één koppeling per submap.";
            StatusText.Text = "Analyse klaar. Controleer alleen de hoofdmappen waarvan 'Toepassen op server' nog leeg is.";
        }
        catch (Exception ex)
        {
            StatusText.Text = "Projectanalyse mislukt: " + ex.Message;
        }
    }

    void ReadSongs(JsonObject root)
    {
        if (root["Songs"] is not JsonArray songs) return;
        foreach (var node in songs.OfType<JsonObject>())
        {
            var source = GetString(node, "FileName");
            var server = GetString(node, "ServerFileName");
            if (IsMediaFilePath(source)) _sourceFiles.Add(NormalizePath(source));
            if (IsMediaFilePath(source) && IsMediaFilePath(server) && !PathEquals(source, server))
                _pairedFiles.Add((NormalizePath(source), NormalizePath(server)));
        }
    }

    void ReadOtherSourceMediaPaths(JsonObject root)
    {
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "FallbackFileName", "ExternalFallbackFileName", "HookEffectFileName", "LinkedFileName"
        };
        Walk(root, (name, value) =>
        {
            if (keys.Contains(name) && IsMediaFilePath(value)) _sourceFiles.Add(NormalizePath(value));
        });
    }

    static List<string> ReadLogicalFolders(JsonObject root)
    {
        var list = new List<string>();
        if (root["LocalFolders"] is JsonArray folders)
        {
            foreach (var f in folders.OfType<JsonObject>())
            {
                var full = GetString(f, "FullPath");
                var name = GetString(f, "Name");
                if (!string.IsNullOrWhiteSpace(full)) list.Add(full);
                else if (!string.IsNullOrWhiteSpace(name)) list.Add(name);
            }
        }
        return list.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
    }

    List<InferredMapping1514> BuildInferredMappings()
    {
        var pairs = new Dictionary<string, InferredMapping1514>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in _pairedFiles)
        {
            var inferred = InferRootPair(pair.Source, pair.Server);
            if (inferred is null) continue;
            var key = inferred.Value.SourceRoot + "\n" + inferred.Value.ServerRoot;
            if (!pairs.TryGetValue(key, out var row))
                pairs[key] = row = new InferredMapping1514(inferred.Value.SourceRoot, inferred.Value.ServerRoot, 0);
            pairs[key] = row with { Count = row.Count + 1 };
        }

        // Per bronroot gebruiken we de serverroot met de meeste bevestigde songparen.
        return pairs.Values
            .GroupBy(x => x.SourceRoot, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.OrderByDescending(x => x.Count).First())
            .ToList();
    }

    static (string SourceRoot, string ServerRoot)? InferRootPair(string source, string server)
    {
        try
        {
            var sDir = Path.GetDirectoryName(source);
            var tDir = Path.GetDirectoryName(server);
            if (string.IsNullOrWhiteSpace(sDir) || string.IsNullOrWhiteSpace(tDir)) return null;
            var sRoot = Path.GetPathRoot(sDir) ?? "";
            var tRoot = Path.GetPathRoot(tDir) ?? "";
            var s = SplitRemainder(sDir, sRoot);
            var t = SplitRemainder(tDir, tRoot);
            var common = 0;
            while (common < s.Length && common < t.Length && s[^(common + 1)].Equals(t[^(common + 1)], StringComparison.OrdinalIgnoreCase)) common++;
            while (common > 0 && (s.Length - common < 1 || t.Length - common < 1)) common--;
            var sPrefix = CombineRoot(sRoot, s.Take(s.Length - common));
            var tPrefix = CombineRoot(tRoot, t.Take(t.Length - common));
            if (string.IsNullOrWhiteSpace(sPrefix) || string.IsNullOrWhiteSpace(tPrefix)) return null;
            return (sPrefix, tPrefix);
        }
        catch { return null; }
    }

    static string DeriveGeneralRoot(string filePath)
    {
        try
        {
            var dir = Path.GetDirectoryName(filePath) ?? "";
            var root = Path.GetPathRoot(dir) ?? "";
            var parts = SplitRemainder(dir, root);
            if (parts.Length == 0) return dir;
            var take = 1;
            if (parts[0].Equals("Users", StringComparison.OrdinalIgnoreCase) && parts.Length >= 3) take = Math.Min(3, parts.Length);
            return CombineRoot(root, parts.Take(take));
        }
        catch { return Path.GetDirectoryName(filePath) ?? ""; }
    }

    void ChooseServerFolder_Click(object sender, RoutedEventArgs e)
    {
        if (MappingsGrid.SelectedItem is not MappingSuggestionRow1514 row)
        {
            StatusText.Text = "Selecteer eerst een bronmap in de tabel.";
            return;
        }
        var dlg = new OpenFolderDialog { Title = $"Kies servermap voor {row.SourceRoot}", Multiselect = false };
        if (!string.IsNullOrWhiteSpace(row.ServerRoot) && Directory.Exists(row.ServerRoot)) dlg.InitialDirectory = row.ServerRoot;
        if (dlg.ShowDialog(this) == true)
        {
            row.ServerRoot = dlg.FolderName;
            row.Status = BuildStatus(row.ServerRoot, "Handmatig gekozen");
            MappingsGrid.Items.Refresh();
        }
    }

    void AutoMatch_Click(object sender, RoutedEventArgs e)
    {
        var matched = 0;
        foreach (var row in _rows.Where(x => string.IsNullOrWhiteSpace(x.ServerRoot)))
        {
            var sourceLeaf = LeafName(row.SourceRoot);
            var candidates = new List<string>();
            foreach (var allowed in _allowedAudioRoots.Where(Directory.Exists))
            {
                if (LeafName(allowed).Equals(sourceLeaf, StringComparison.OrdinalIgnoreCase)) candidates.Add(allowed);
                foreach (var dir in EnumerateDirectoriesLimited(allowed, 3, 1500))
                    if (LeafName(dir).Equals(sourceLeaf, StringComparison.OrdinalIgnoreCase)) candidates.Add(dir);
            }
            var unique = candidates.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (unique.Count == 1)
            {
                row.ServerRoot = unique[0];
                row.Status = BuildStatus(row.ServerRoot, "Auto-match op mapnaam");
                matched++;
            }
        }
        MappingsGrid.Items.Refresh();
        StatusText.Text = matched == 0 ? "Geen eenduidige extra mapnamen gevonden." : $"{matched} bronmap(pen) automatisch aan een servermap gekoppeld.";
    }

    void SaveMappings_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var cfg = LoadJsonObject(_configPath);
            var mapBySource = ReadExistingMappings(cfg);
            foreach (var row in _rows.Where(x => !string.IsNullOrWhiteSpace(x.SourceRoot) && !string.IsNullOrWhiteSpace(x.ServerRoot)))
            {
                var source = row.SourceRoot.Trim(); var server = row.ServerRoot.Trim();
                if (source.Equals(server, StringComparison.OrdinalIgnoreCase)) mapBySource.Remove(source);
                else mapBySource[source] = server;
            }

            var mappings = new JsonArray();
            foreach (var kv in mapBySource.OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase))
            {
                mappings.Add(new JsonObject
                {
                    ["Enabled"] = true,
                    ["SourceRoot"] = kv.Key,
                    ["ServerRoot"] = kv.Value,
                    ["Description"] = "Automatisch projectmapping 1.5.23"
                });
            }
            cfg["AudioPathMappings"] = mappings;

            var audioRoots = ReadStringArray(cfg, "AllowedAudioRoots").ToList();
            foreach (var serverRoot in mapBySource.Values.Where(x => !string.IsNullOrWhiteSpace(x)))
                if (!audioRoots.Contains(serverRoot, StringComparer.OrdinalIgnoreCase)) audioRoots.Add(serverRoot);
            foreach (var row in _rows.Where(x => !string.IsNullOrWhiteSpace(x.SourceRoot) && x.SourceRoot.Equals(x.ServerRoot, StringComparison.OrdinalIgnoreCase) && Directory.Exists(x.SourceRoot)))
                if (!audioRoots.Contains(row.SourceRoot, StringComparer.OrdinalIgnoreCase)) audioRoots.Add(row.SourceRoot);
            var roots = new JsonArray(); foreach (var r in audioRoots.Distinct(StringComparer.OrdinalIgnoreCase)) roots.Add(r);
            cfg["AllowedAudioRoots"] = roots;

            WriteJsonObject(_configPath, cfg);
            foreach (var row in _rows) row.Status = BuildStatus(row.ServerRoot, string.IsNullOrWhiteSpace(row.ServerRoot) ? "Nog koppelen" : "Opgeslagen");
            MappingsGrid.Items.Refresh();
            StatusText.Text = $"Serverpaden opgeslagen. Bestaande originele mAirList-hoofdmappen worden rechtstreeks toegestaan; alleen werkelijk verschillende locaties krijgen een mapping. Eén hoofdmap geldt automatisch voor alle submappen. Herstart de Rotation One Server om de configuratie opnieuw in te lezen.";
        }
        catch (Exception ex) { StatusText.Text = "Opslaan mislukt: " + ex.Message; }
    }

    void Close_Click(object sender, RoutedEventArgs e) { DialogResult = true; Close(); }

    static Dictionary<string, string> ReadExistingMappings(JsonObject cfg)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (cfg["AudioPathMappings"] is not JsonArray maps) return result;
        foreach (var m in maps.OfType<JsonObject>())
        {
            if (m["Enabled"] is JsonValue ev && ev.TryGetValue<bool>(out var enabled) && !enabled) continue;
            var source = GetString(m, "SourceRoot"); var server = GetString(m, "ServerRoot");
            if (!string.IsNullOrWhiteSpace(source) && !string.IsNullOrWhiteSpace(server)) result[source] = server;
        }
        return result;
    }

    static (string SourceRoot, string ServerRoot) FindInheritedMapping(Dictionary<string, string> mappings, string sourceRoot)
    {
        var hit = mappings.Where(x => IsUnder(sourceRoot, x.Key)).OrderByDescending(x => x.Key.Length).FirstOrDefault();
        return string.IsNullOrWhiteSpace(hit.Key) ? ("", "") : (hit.Key, TranslatePath(sourceRoot, hit.Key, hit.Value));
    }

    static string TranslatePath(string path, string sourceRoot, string serverRoot)
    {
        if (path.Equals(sourceRoot, StringComparison.OrdinalIgnoreCase)) return serverRoot;
        var relative = path[sourceRoot.TrimEnd('\\', '/').Length..].TrimStart('\\', '/');
        return string.IsNullOrWhiteSpace(relative) ? serverRoot : Path.Combine(serverRoot, relative);
    }

    static string BuildStatus(string? serverRoot, string prefix)
        => string.IsNullOrWhiteSpace(serverRoot) ? "⚠ Nog koppelen" : Directory.Exists(serverRoot) ? $"✓ {prefix}" : $"⚠ {prefix}; servermap niet gevonden";

    static IEnumerable<string> EnumerateDirectoriesLimited(string root, int maxDepth, int maxCount)
    {
        var queue = new Queue<(string Path, int Depth)>(); queue.Enqueue((root, 0)); var count = 0;
        while (queue.Count > 0 && count < maxCount)
        {
            var current = queue.Dequeue(); if (current.Depth >= maxDepth) continue;
            IEnumerable<string> dirs;
            try { dirs = Directory.EnumerateDirectories(current.Path); } catch { continue; }
            foreach (var dir in dirs)
            {
                yield return dir; count++; if (count >= maxCount) yield break;
                queue.Enqueue((dir, current.Depth + 1));
            }
        }
    }

    static void Walk(JsonNode? node, Action<string, string> stringValue)
    {
        if (node is JsonObject obj)
        {
            foreach (var kv in obj)
            {
                if (kv.Value is JsonValue v && v.TryGetValue<string>(out var text) && text is not null) stringValue(kv.Key, text);
                else Walk(kv.Value, stringValue);
            }
        }
        else if (node is JsonArray arr) foreach (var child in arr) Walk(child, stringValue);
    }

    static bool IsMediaFilePath(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        var ext = Path.GetExtension(value);
        return new[] { ".mp3", ".wav", ".flac", ".m4a", ".aac", ".ogg", ".wma" }.Contains(ext, StringComparer.OrdinalIgnoreCase)
               && (Path.IsPathRooted(value) || value.StartsWith("\\\\"));
    }

    static bool IsUnder(string path, string root)
    {
        var p = NormalizePath(path).TrimEnd('\\', '/'); var r = NormalizePath(root).TrimEnd('\\', '/');
        return p.Equals(r, StringComparison.OrdinalIgnoreCase) || p.StartsWith(r + "\\", StringComparison.OrdinalIgnoreCase) || p.StartsWith(r + "/", StringComparison.OrdinalIgnoreCase);
    }
    static bool PathEquals(string a, string b) => NormalizePath(a).Equals(NormalizePath(b), StringComparison.OrdinalIgnoreCase);
    static string NormalizePath(string value) => (value ?? "").Trim().Trim('"').Replace('/', '\\');
    static string LeafName(string path) => Path.GetFileName(path.TrimEnd('\\', '/'));
    static string[] SplitRemainder(string path, string root) => path[root.Length..].Trim('\\', '/').Split(new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    static string CombineRoot(string root, IEnumerable<string> parts)
    {
        var p = parts.ToArray(); if (p.Length == 0) return root.TrimEnd('\\', '/');
        return Path.Combine(new[] { root }.Concat(p).ToArray()).TrimEnd('\\', '/');
    }
    static string GetString(JsonObject obj, string key) => obj[key]?.GetValue<string>() ?? "";
    static JsonObject LoadJsonObject(string path)
    {
        if (!File.Exists(path)) return new JsonObject();
        using var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1024 * 256, FileOptions.SequentialScan);
        return JsonNode.Parse(input)?.AsObject() ?? new JsonObject();
    }
    static IEnumerable<string> ReadStringArray(JsonObject obj, string key) => obj[key] is JsonArray arr ? arr.Select(x => x?.GetValue<string>() ?? "").Where(x => !string.IsNullOrWhiteSpace(x)) : Array.Empty<string>();
    static void WriteJsonObject(string path, JsonObject obj)
    {
        var options = new JsonSerializerOptions { WriteIndented = true, TypeInfoResolver = new DefaultJsonTypeInfoResolver() };
        var temp = path + ".tmp"; File.WriteAllText(temp, obj.ToJsonString(options)); File.Move(temp, path, true);
    }
}

public sealed class MappingSuggestionRow1514
{
    public string SourceRoot { get; set; } = "";
    public int ItemCount { get; set; }
    public string Example { get; set; } = "";
    public string ServerRoot { get; set; } = "";
    public string Status { get; set; } = "";
}

readonly record struct InferredMapping1514(string SourceRoot, string ServerRoot, int Count);

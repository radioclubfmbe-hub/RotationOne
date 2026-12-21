using Microsoft.Data.Sqlite;
using System.Xml.Linq;
using System.Globalization;
using System.Text.RegularExpressions;
using VersuzMusicPlanner.Models;

namespace VersuzMusicPlanner.Services;

public sealed class MldbImportResult
{
    public List<string> Tables { get; } = new();
    public List<Song> Songs { get; } = new();
    public List<Station> Stations { get; } = new();
    public int HistoryCount { get; set; }
    public int FutureCount { get; set; }
    public int FolderLinkCount { get; set; }
    public List<TemplateDefinition> Templates { get; } = new();
    public List<TemplateAssignment> TemplateAssignments { get; } = new();
    public List<FolderInfo> Folders { get; } = new();
    public string Diagnostic { get; set; } = "";
}

public static class MldbInspector
{
    private static readonly Regex BlockIndexHintRegex = new(
        @"(?:sub\s*playlist|subplaylist|music\s*block|musicblock|block|playlist|items?)[^0-9]*([0-4])",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex WrapperElementRegex = new(
        @"^(DBTemplateItem|TemplateItem|MusicTemplateItem|DBMusicTemplateItem|PlaylistTemplateItem)$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex SemanticElementRegex = new(
        @"Random|Advertising|Commercial|Dummy|StartOfHour|EndOfHour|MusicBlock|Command|News|Folder|Category|SpecificItem|ItemReference",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex SemanticAttrRegex = new(
        @"^(Type|Class|FolderID|FolderId|ItemID|ItemId|TemplateID|TemplateId|MusicTemplateID|MusicBlockIndex)$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    public static MldbImportResult InspectReadOnly(string path)
    {
        var result = new MldbImportResult();
        var cs = new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadOnly }.ToString();
        using var db = new SqliteConnection(cs);
        db.Open();

        result.Tables.AddRange(ReadObjectNames(db));
        var diagnostics = new List<string>();

        ImportStations(db, result, diagnostics);
        ImportSongs(db, result, diagnostics);
        ImportCueAndMixData(db, result, diagnostics);
        ImportTemplates(db, result, diagnostics);

        if (result.Songs.Count > 0)
        {
            ImportFolders(db, result, diagnostics);
            ResolveTemplateFolderReferences(result, diagnostics);
            ImportMusicTemplateContents(db, result, diagnostics);
            ImportOccurrences(db, "playlistlog", OccurrenceKind.History, result, diagnostics);
            ImportOccurrences(db, "playlist", OccurrenceKind.Future, result, diagnostics);
        }

        result.Diagnostic =
            $"Database uitsluitend in alleen-lezenmodus geopend.\n" +
            $"Songs: {result.Songs.Count}\n" +
            $"Zenders: {result.Stations.Count}\n" +
            $"Mapkoppelingen: {result.FolderLinkCount}\n" +
            $"Historische draaibeurten: {result.HistoryCount}\n" +
            $"Toekomstige draaibeurten: {result.FutureCount}\n" +
            $"Templates: {result.Templates.Count}\n" +
            $"Template-toewijzingen: {result.TemplateAssignments.Count}";

        if (diagnostics.Count > 0)
            result.Diagnostic += "\n\nSCHEMA / IMPORTDETAILS\n- " + string.Join("\n- ", diagnostics);
        return result;
    }

    private static List<string> ReadObjectNames(SqliteConnection db)
    {
        var list = new List<string>();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT name FROM sqlite_master WHERE type IN ('table','view') ORDER BY name";
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(r.GetString(0));
        return list;
    }

    private static void ImportStations(SqliteConnection db, MldbImportResult result, List<string> diag)
    {
        if (!TableExists(db, "stations")) return;
        var cols = GetColumns(db, "stations");
        diag.Add($"stations: {string.Join(", ", cols)}");
        var id = Pick(cols, "idx", "id", "station_id", "stationid");
        var name = Pick(cols, "name", "title", "station_name", "description");
        if (id is null || name is null) return;

        using var cmd = db.CreateCommand();
        cmd.CommandText = $"SELECT {Q(id)}, {Q(name)} FROM {Q("stations")} ORDER BY {Q(name)}";
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            var stationName = S(r.GetValue(1));
            if (!string.IsNullOrWhiteSpace(stationName))
                result.Stations.Add(new Station { Id = L(r.GetValue(0)), Name = stationName });
        }
    }

    private static void ImportSongs(SqliteConnection db, MldbImportResult result, List<string> diag)
    {
        if (!TableExists(db, "items")) return;
        var cols = GetColumns(db, "items");
        diag.Add($"items: {string.Join(", ", cols)}");
        var id = Pick(cols, "idx", "id", "item_id", "itemid");
        var artist = Pick(cols, "artist", "artist_name", "artistname");
        var title = Pick(cols, "title", "name", "item_title");
        var file = Pick(cols, "filename", "file_name", "filepath", "file_path", "url");
        var duration = Pick(cols, "duration", "length", "playtime");
        var itemType = Pick(cols, "type", "itemtype", "item_type", "class", "kind");
        var storageCol = Pick(cols, "storage", "storage_id", "storageid", "storage_idx");
        if (id is null || (title is null && file is null)) return;

        var storageRoots = ReadStorageRoots(db, diag);
        using var cmd = db.CreateCommand();
        cmd.CommandText = $"SELECT {Q(id)}, {Sel(artist, "''")}, {Sel(title, "''")}, {Sel(file, "''")}, {Sel(duration, "0")}, {Sel(storageCol, "NULL")}, {Sel(itemType, "''")} FROM {Q("items")} LIMIT 100000";
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            var storedFilename = S(r.GetValue(3));
            var filename = ReconstructStoredPath(storedFilename, r.GetValue(5), storageRoots);
            var songTitle = S(r.GetValue(2));
            if (string.IsNullOrWhiteSpace(songTitle) && !string.IsNullOrWhiteSpace(filename))
                songTitle = Path.GetFileNameWithoutExtension(filename);
            if (string.IsNullOrWhiteSpace(songTitle)) continue;
            result.Songs.Add(new Song
            {
                Id = L(r.GetValue(0)), Artist = S(r.GetValue(1)), Title = songTitle,
                ItemType = NormalizeLibraryItemType(S(r.GetValue(6))),
                FileName = filename, LocalFileName = filename, RawDurationValue = S(r.GetValue(4)), Duration = ParseDuration(r.GetValue(4)), DurationSource = "mAirList"
            });
        }
    }

    private static Dictionary<long, string> ReadStorageRoots(SqliteConnection db, List<string> diag)
    {
        var map = new Dictionary<long, string>();
        if (!TableExists(db, "storages")) return map;
        var cols = GetColumns(db, "storages");
        diag.Add($"storages: {string.Join(", ", cols)}");
        var id = Pick(cols, "idx", "id", "storage_id", "storageid");
        var path = Pick(cols, "path", "folder", "root", "basepath", "base_path", "location", "directory", "filename");
        if (id is null || path is null) return map;
        using var cmd = db.CreateCommand();
        cmd.CommandText = $"SELECT {Q(id)}, {Q(path)} FROM {Q("storages")}";
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            var value = S(r.GetValue(1)).Trim().Trim('"').Replace('/', '\\');
            if (!string.IsNullOrWhiteSpace(value)) map[L(r.GetValue(0))] = value.TrimEnd('\\');
        }
        return map;
    }

    private static string ReconstructStoredPath(string filename, object storageValue, Dictionary<long, string> storageRoots)
    {
        var clean = (filename ?? "").Trim().Trim('"').Replace('/', '\\');
        if (clean.StartsWith("file:///", StringComparison.OrdinalIgnoreCase))
            clean = Uri.UnescapeDataString(clean[8..]).Replace('/', '\\');
        if (Path.IsPathRooted(clean) || clean.StartsWith("\\")) return clean;
        if (storageValue is not null && storageValue is not DBNull && storageRoots.TryGetValue(L(storageValue), out var root))
            return Path.Combine(root, clean.TrimStart('\\'));
        return clean;
    }

    private static void ImportFolders(SqliteConnection db, MldbImportResult result, List<string> diag)
    {
        if (!TableExists(db, "folders") || !TableExists(db, "item_folders")) return;
        var fc = GetColumns(db, "folders");
        var ic = GetColumns(db, "item_folders");
        diag.Add($"folders: {string.Join(", ", fc)}");
        diag.Add($"item_folders: {string.Join(", ", ic)}");
        var folderId = Pick(fc, "idx", "id", "folder_id", "folderid");
        var folderName = Pick(fc, "name", "title", "description");
        var parentCol = Pick(fc, "parent", "parent_id", "parentid", "parent_idx", "parentfolder", "parent_folder");
        var linkItem = Pick(ic, "item", "item_id", "itemid", "item_idx");
        var linkFolder = Pick(ic, "folder", "folder_id", "folderid", "folder_idx");
        if (folderId is null || folderName is null || linkItem is null || linkFolder is null) return;

        var folders = new Dictionary<long, string>();
        using (var cmd = db.CreateCommand())
        {
            cmd.CommandText = $"SELECT {Q(folderId)}, {Q(folderName)}, {Sel(parentCol, "NULL")} FROM {Q("folders")}";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var fid = L(r.GetValue(0));
                var fname = S(r.GetValue(1));
                folders[fid] = fname;
                long? parentId = r.GetValue(2) is DBNull ? null : L(r.GetValue(2));
                result.Folders.Add(new FolderInfo { Id = fid, Name = fname, ParentId = parentId });
            }
        }
        foreach (var folder in result.Folders)
        {
            if (folder.ParentId.HasValue && folders.TryGetValue(folder.ParentId.Value, out var parentName))
                folder.ParentName = parentName;
        }
        string BuildPath(FolderInfo folder, HashSet<long>? seen = null)
        {
            seen ??= new HashSet<long>();
            if (!seen.Add(folder.Id)) return folder.Name;
            if (!folder.ParentId.HasValue) return folder.Name;
            var parent = result.Folders.FirstOrDefault(x => x.Id == folder.ParentId.Value);
            return parent is null ? folder.Name : BuildPath(parent, seen) + " / " + folder.Name;
        }
        foreach (var folder in result.Folders) folder.FullPath = BuildPath(folder);

        var songMap = result.Songs.ToDictionary(x => x.Id);
        using (var cmd = db.CreateCommand())
        {
            cmd.CommandText = $"SELECT {Q(linkItem)}, {Q(linkFolder)} FROM {Q("item_folders")}";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                if (!songMap.TryGetValue(L(r.GetValue(0)), out var song)) continue;
                var folderIdValue = L(r.GetValue(1));
                if (!folders.TryGetValue(folderIdValue, out var folder) || string.IsNullOrWhiteSpace(folder)) continue;
                var info = result.Folders.FirstOrDefault(x => x.Id == folderIdValue);
                var uniqueFolder = info is null || string.IsNullOrWhiteSpace(info.FullPath) ? folder : info.FullPath;
                if (song.Category == "Onbekend") song.Category = uniqueFolder;
                var names = song.AllFolders.Split(new[] { " | " }, StringSplitOptions.RemoveEmptyEntries).ToList();
                if (!names.Contains(uniqueFolder, StringComparer.OrdinalIgnoreCase)) names.Add(uniqueFolder);
                song.AllFolders = string.Join(" | ", names);
                var ids = song.FolderIdsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();
                if (!ids.Contains(folderIdValue.ToString())) ids.Add(folderIdValue.ToString());
                song.FolderIdsCsv = string.Join(",", ids);
                if (info is not null) info.SongCount++;
                result.FolderLinkCount++;
            }
        }

        // mAirList-versies verschillen in hoe/waar het itemtype wordt opgeslagen.
        // Als het type ontbreekt, gebruiken we alleen duidelijke map-/titeltermen als veilige hint.
        foreach (var song in result.Songs)
            song.ItemType = InferLibraryItemType(song.ItemType, song.AllFolders, song.Artist, song.Title);
    }

    private static string NormalizeLibraryItemType(string? raw)
    {
        var value = (raw ?? "").Trim();
        if (string.IsNullOrWhiteSpace(value)) return "Muziek";
        if (value.Contains("sweep", StringComparison.OrdinalIgnoreCase)) return "Sweeper";
        if (value.Contains("promo", StringComparison.OrdinalIgnoreCase)) return "Promo";
        if (value.Contains("jingle", StringComparison.OrdinalIgnoreCase) || value.Contains("liner", StringComparison.OrdinalIgnoreCase) || value.Contains("station id", StringComparison.OrdinalIgnoreCase)) return "Jingle";
        if (value.Contains("imag", StringComparison.OrdinalIgnoreCase)) return "Imaging";
        if (value.Contains("advert", StringComparison.OrdinalIgnoreCase) || value.Contains("commercial", StringComparison.OrdinalIgnoreCase) || value.Contains("reclame", StringComparison.OrdinalIgnoreCase)) return "Commercial";
        if (value.Contains("news", StringComparison.OrdinalIgnoreCase) || value.Contains("nieuws", StringComparison.OrdinalIgnoreCase)) return "Nieuws";
        if (value.Contains("voice", StringComparison.OrdinalIgnoreCase) || value.Contains("voicetrack", StringComparison.OrdinalIgnoreCase)) return "Voice track";
        if (value.Contains("bed", StringComparison.OrdinalIgnoreCase)) return "Bed";
        if (value.Contains("music", StringComparison.OrdinalIgnoreCase) || value.Contains("muziek", StringComparison.OrdinalIgnoreCase) || value == "0") return "Muziek";
        return "Muziek";
    }

    private static string InferLibraryItemType(string current, string folders, string artist, string title)
    {
        if (!string.IsNullOrWhiteSpace(current) && !current.Equals("Muziek", StringComparison.OrdinalIgnoreCase)) return current;
        var text = $"{folders} {artist} {title}";
        if (text.Contains("sweeper", StringComparison.OrdinalIgnoreCase)) return "Sweeper";
        if (text.Contains("promo", StringComparison.OrdinalIgnoreCase)) return "Promo";
        if (text.Contains("jingle", StringComparison.OrdinalIgnoreCase) || text.Contains("liner", StringComparison.OrdinalIgnoreCase) || text.Contains("station id", StringComparison.OrdinalIgnoreCase) || text.Contains("station-id", StringComparison.OrdinalIgnoreCase)) return "Jingle";
        if (text.Contains("imaging", StringComparison.OrdinalIgnoreCase)) return "Imaging";
        if (text.Contains("commercial", StringComparison.OrdinalIgnoreCase) || text.Contains("reclame", StringComparison.OrdinalIgnoreCase)) return "Commercial";
        if (text.Contains("nieuws", StringComparison.OrdinalIgnoreCase) || text.Contains("news", StringComparison.OrdinalIgnoreCase)) return "Nieuws";
        return "Muziek";
    }

    private static void ImportCueAndMixData(SqliteConnection db, MldbImportResult result, List<string> diag)
    {
        var songs = result.Songs.ToDictionary(x => x.Id);
        var imported = 0;

        void AddMarker(long itemId, string rawName, object? rawPosition, string source)
        {
            if (!songs.TryGetValue(itemId, out var song)) return;
            var name = NormalizeCueName(rawName);
            if (string.IsNullOrWhiteSpace(name)) return;
            var seconds = ParseCuePosition(rawPosition, song.Duration);
            if (seconds < 0 || double.IsNaN(seconds) || double.IsInfinity(seconds)) return;
            if (song.Duration > TimeSpan.Zero && seconds > song.Duration.TotalSeconds + 60) return;
            var existing = song.CueMarkers.FirstOrDefault(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (existing is null)
                song.CueMarkers.Add(new CueMarker { Name = name, Seconds = seconds, Source = source });
            else
            {
                existing.Seconds = seconds;
                existing.Source = source;
            }
            imported++;
        }

        if (TableExists(db, "item_cuemarkers"))
        {
            var cols = GetColumns(db, "item_cuemarkers");
            diag.Add($"item_cuemarkers: {string.Join(", ", cols)}");
            var item = Pick(cols, "item", "item_id", "itemid", "item_idx");
            var name = Pick(cols, "name", "type", "marker", "marker_type", "position_type", "cue_type", "kind");
            var pos = Pick(cols, "position", "value", "time", "offset", "ticks", "sample", "seconds");
            var xml = Pick(cols, "xmldata", "xml", "data", "value");
            if (item is not null)
            {
                using var cmd = db.CreateCommand();
                cmd.CommandText = $"SELECT * FROM {Q("item_cuemarkers")}";
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    var itemId = L(r[item]);
                    if (name is not null && pos is not null && r[pos] is not DBNull)
                        AddMarker(itemId, S(r[name]), r[pos], "mAirList cue marker");
                    if (xml is not null && r[xml] is not DBNull)
                        ParseCueXml(S(r[xml]), itemId, AddMarker, "mAirList cue XML");
                }
            }
        }

        if (TableExists(db, "item_cuedata"))
        {
            var cols = GetColumns(db, "item_cuedata");
            diag.Add($"item_cuedata: {string.Join(", ", cols)}");
            var item = Pick(cols, "item", "item_id", "itemid", "item_idx");
            var xml = Pick(cols, "xmldata", "xml", "data", "value");
            if (item is not null && xml is not null)
            {
                using var cmd = db.CreateCommand();
                cmd.CommandText = $"SELECT {Q(item)}, {Q(xml)} FROM {Q("item_cuedata")}";
                using var r = cmd.ExecuteReader();
                while (r.Read())
                    if (r.GetValue(1) is not DBNull)
                        ParseCueXml(S(r.GetValue(1)), L(r.GetValue(0)), AddMarker, "mAirList cue data");
            }
        }

        // Nieuwere schema's bewaren algemene iteminformatie, waaronder cue/mixdata, ook in items.xmldata.
        if (TableExists(db, "items"))
        {
            var cols = GetColumns(db, "items");
            var id = Pick(cols, "idx", "id", "item_id", "itemid");
            var xml = Pick(cols, "xmldata", "xml", "data");
            if (id is not null && xml is not null)
            {
                using var cmd = db.CreateCommand();
                cmd.CommandText = $"SELECT {Q(id)}, {Q(xml)} FROM {Q("items")} WHERE {Q(xml)} IS NOT NULL AND length({Q(xml)}) > 0";
                using var r = cmd.ExecuteReader();
                while (r.Read()) ParseCueXml(S(r.GetValue(1)), L(r.GetValue(0)), AddMarker, "mAirList item XML");
            }
        }

        foreach (var song in result.Songs)
        {
            var ordered = song.CueMarkers.OrderBy(x => x.Seconds).ToList();
            song.CueMarkers.Clear();
            foreach (var cue in ordered) song.CueMarkers.Add(cue);
        }
        diag.Add($"Cue-/mixpunten: {imported} markerwaarden gekoppeld aan {result.Songs.Count(x => x.CueMarkers.Count > 0)} items.");
    }

    private static void ParseCueXml(string xml, long itemId, Action<long, string, object?, string> add, string source)
    {
        if (string.IsNullOrWhiteSpace(xml) || !xml.Contains('<')) return;
        try
        {
            var doc = XDocument.Parse(xml, LoadOptions.None);
            foreach (var el in doc.Descendants())
            {
                var directName = NormalizeCueName(el.Name.LocalName);
                var declaredName = NormalizeCueName(
                    el.Attribute("Name")?.Value ?? el.Attribute("name")?.Value ??
                    el.Attribute("Type")?.Value ?? el.Attribute("type")?.Value ??
                    el.Attribute("Kind")?.Value ?? el.Attribute("kind")?.Value ??
                    el.Attribute("CueType")?.Value ?? el.Attribute("cuetype")?.Value ??
                    el.Attribute("MarkerType")?.Value ?? el.Attribute("markertype")?.Value ?? "");
                var markerName = !string.IsNullOrWhiteSpace(declaredName) ? declaredName : directName;
                var value = el.Attribute("Position")?.Value ?? el.Attribute("position")?.Value ??
                            el.Attribute("Value")?.Value ?? el.Attribute("value")?.Value ??
                            el.Attribute("Time")?.Value ?? el.Attribute("time")?.Value ??
                            el.Attribute("Offset")?.Value ?? el.Attribute("offset")?.Value ??
                            el.Attribute("Ticks")?.Value ?? el.Attribute("ticks")?.Value ??
                            el.Attribute("Samples")?.Value ?? el.Attribute("samples")?.Value ??
                            (!el.HasElements ? el.Value : "");
                if (!string.IsNullOrWhiteSpace(markerName) && !string.IsNullOrWhiteSpace(value))
                    add(itemId, markerName, value, source);

                // Some schemas store each marker as a named attribute on CueData/MixData.
                foreach (var attribute in el.Attributes())
                {
                    var attributeName = NormalizeCueName(attribute.Name.LocalName);
                    if (!string.IsNullOrWhiteSpace(attributeName) && !string.IsNullOrWhiteSpace(attribute.Value))
                        add(itemId, attributeName, attribute.Value, source + " attribute");
                }

                // Other schemas use child nodes such as <Marker><Type>StartNext</Type><Position>...</Position>.
                if (string.IsNullOrWhiteSpace(markerName))
                {
                    var childName = NormalizeCueName(el.Elements().FirstOrDefault(x =>
                        x.Name.LocalName.Equals("Type", StringComparison.OrdinalIgnoreCase) ||
                        x.Name.LocalName.Equals("Name", StringComparison.OrdinalIgnoreCase) ||
                        x.Name.LocalName.Equals("Kind", StringComparison.OrdinalIgnoreCase))?.Value ?? "");
                    var childValue = el.Elements().FirstOrDefault(x =>
                        x.Name.LocalName.Equals("Position", StringComparison.OrdinalIgnoreCase) ||
                        x.Name.LocalName.Equals("Value", StringComparison.OrdinalIgnoreCase) ||
                        x.Name.LocalName.Equals("Time", StringComparison.OrdinalIgnoreCase) ||
                        x.Name.LocalName.Equals("Offset", StringComparison.OrdinalIgnoreCase))?.Value;
                    if (!string.IsNullOrWhiteSpace(childName) && !string.IsNullOrWhiteSpace(childValue))
                        add(itemId, childName, childValue, source + " child");
                }
            }
        }
        catch { }
    }

    private static string NormalizeCueName(string raw)
    {
        var trimmed = (raw ?? "").Trim();
        if (int.TryParse(trimmed, out var numeric))
        {
            var names = new[] { "Cue In", "Fade In", "Ramp 1 / Intro 1", "Ramp 2 / Intro 2", "Ramp 3 / Intro 3", "Hook In", "Hook Fade", "Hook Out", "Loop In", "Loop Out", "Outro", "Start Next", "Fade Out", "Fade End", "Cue Out", "Preroll", "Anchor" };
            if (numeric >= 0 && numeric < names.Length) return names[numeric];
            if (numeric > 0 && numeric <= names.Length) return names[numeric - 1];
        }
        var key = new string(trimmed.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
        return key switch
        {
            "cuein" or "ptcuein" => "Cue In",
            "fadein" or "ptfadein" => "Fade In",
            "ramp1" or "ptramp1" or "intro1" => "Ramp 1 / Intro 1",
            "ramp2" or "ptramp2" or "intro2" => "Ramp 2 / Intro 2",
            "ramp3" or "ptramp3" or "intro3" => "Ramp 3 / Intro 3",
            "hookin" or "pthookin" => "Hook In",
            "hookfade" or "pthookfade" => "Hook Fade",
            "hookout" or "pthookout" => "Hook Out",
            "loopin" or "ptloopin" => "Loop In",
            "loopout" or "ptloopout" => "Loop Out",
            "outro" or "ptoutro" => "Outro",
            "startnext" or "ptstartnext" or "next" or "mixpoint" or "startnextposition" or "nextstart" or "startnexttime" or "startnextpos" or "startnextoffset" or "nextposition" or "nextoffset" or "stn" or "sta" => "Start Next",
            "fadeout" or "ptfadeout" => "Fade Out",
            "fadeend" or "ptfadeend" => "Fade End",
            "cueout" or "ptcueout" or "endposition" or "cueoutposition" or "cueoutpos" or "endcue" or "cuu" => "Cue Out",
            "preroll" or "ptpreroll" => "Preroll",
            "anchor" or "ptanchor" => "Anchor",
            _ => ""
        };
    }

    private static double ParseCuePosition(object? value, TimeSpan duration)
    {
        if (value is null || value is DBNull) return -1;
        var text = S(value).Trim();
        if (TimeSpan.TryParse(text, CultureInfo.InvariantCulture, out var ts)) return ts.TotalSeconds;
        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var raw) &&
            !double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out raw)) return -1;
        if (raw < 0) return -1;
        // mAirList cuepunten worden doorgaans in 100-nanoseconde-eenheden opgeslagen.
        if (raw > 1_000_000 || (duration > TimeSpan.Zero && raw > duration.TotalSeconds * 1000)) return raw / 10_000_000d;
        if (raw > 100_000 && duration > TimeSpan.Zero && raw / 1000d <= duration.TotalSeconds + 60) return raw / 1000d;
        return raw;
    }

    private static void ImportOccurrences(SqliteConnection db, string table, OccurrenceKind kind, MldbImportResult result, List<string> diag)
    {
        if (!TableExists(db, table)) return;
        var cols = GetColumns(db, table);
        diag.Add($"{table}: {string.Join(", ", cols)}");

        var itemCol = Pick(cols, "item", "item_id", "itemid", "item_idx", "library_item", "libraryitem");
        var stationCol = Pick(cols, "station", "station_id", "stationid", "station_idx");
        var timeCol = Pick(cols, "starttime", "start_time", "start", "time", "datetime", "played", "timestamp", "scheduled", "eventtime");
        var artistCol = Pick(cols, "artist");
        var titleCol = Pick(cols, "title", "name");
        if (timeCol is null || (itemCol is null && titleCol is null)) return;

        var stationMap = result.Stations.ToDictionary(x => x.Id, x => x.Name);
        var songsById = result.Songs.ToDictionary(x => x.Id);
        var songsByText = result.Songs
            .GroupBy(x => Normalize(x.Artist) + "|" + Normalize(x.Title))
            .ToDictionary(x => x.Key, x => x.First());

        using var cmd = db.CreateCommand();
        cmd.CommandText = $"SELECT {Sel(itemCol, "NULL")}, {Sel(stationCol, "NULL")}, {Q(timeCol)}, {Sel(artistCol, "''")}, {Sel(titleCol, "''")} FROM {Q(table)} ORDER BY {Q(timeCol)} DESC LIMIT 300000";
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            Song? song = null;
            if (itemCol is not null && r.GetValue(0) is not DBNull)
                songsById.TryGetValue(L(r.GetValue(0)), out song);
            if (song is null && titleCol is not null)
                songsByText.TryGetValue(Normalize(S(r.GetValue(3))) + "|" + Normalize(S(r.GetValue(4))), out song);
            if (song is null) continue;
            var when = ParseDate(r.GetValue(2));
            if (!when.HasValue) continue;

            var station = "Onbekende zender";
            if (stationCol is not null && r.GetValue(1) is not DBNull)
            {
                var raw = r.GetValue(1);
                if (!stationMap.TryGetValue(L(raw), out station!)) station = S(raw);
            }
            song.Occurrences.Add(new PlayOccurrence { When = when.Value, Station = station, Source = table, Kind = kind });
            if (kind == OccurrenceKind.History) result.HistoryCount++; else result.FutureCount++;
        }
    }


    private static void ImportTemplates(SqliteConnection db, MldbImportResult result, List<string> diag)
    {
        var definitions = new[]
        {
            (Table: "musictemplates", Kind: TemplateKind.Music),
            (Table: "templates", Kind: TemplateKind.Playlist),
            (Table: "transitiontemplates", Kind: TemplateKind.Transition)
        };

        foreach (var def in definitions)
        {
            if (!TableExists(db, def.Table)) continue;
            var cols = GetColumns(db, def.Table);
            diag.Add($"{def.Table}: {string.Join(", ", cols)}");
            var idCol = Pick(cols, "idx", "id", "template_id", "templateid");
            var nameCol = Pick(cols, "name", "title", "description", "template_name");
            if (idCol is null) continue;

            using var cmd = db.CreateCommand();
            cmd.CommandText = $"SELECT * FROM {Q(def.Table)} ORDER BY {Q(idCol)}";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var id = L(r[idCol]);
                var name = nameCol is null ? $"{def.Kind} {id}" : S(r[nameCol]);
                if (string.IsNullOrWhiteSpace(name)) name = $"{def.Kind} {id}";
                var containerCol = Pick(cols, "container", "container_id", "containerid", "container_idx", "item", "item_id", "itemid", "item_idx", "rootitem", "root_item", "rootitem_id", "root_item_id", "content", "content_id", "content_idx");
                long? containerId = containerCol is null || r[containerCol] is DBNull ? null : L(r[containerCol]);
                var template = new TemplateDefinition
                {
                    Id = id,
                    Kind = def.Kind,
                    Name = name,
                    Description = ReadFirst(r, cols, "comment", "notes", "description"),
                    SourceTable = def.Table,
                    RawDetails = ReaderToDetails(r),
                    ContainerId = containerId
                };
                var xmlCol = Pick(cols, "xmldata", "xml", "data", "definition", "content");
                if (xmlCol is not null && r[xmlCol] is not DBNull)
                {
                    template.RawXml = S(r[xmlCol]);
                    foreach (var item in ParseTemplateXmlItems(template.RawXml, def.Kind))
                    {
                        template.ImportedItems.Add(item);
                        template.ImportedPositions.Add(item.Reference);
                    }
                }
                result.Templates.Add(template);
            }
        }

        var assignments = new[]
        {
            (Table: "musictemplate_assignment", Kind: TemplateKind.Music),
            (Table: "template_assignment", Kind: TemplateKind.Playlist),
            (Table: "transitiontemplate_assignment", Kind: TemplateKind.Transition)
        };
        var stationMap = result.Stations.ToDictionary(x => x.Id, x => x.Name);

        foreach (var ass in assignments)
        {
            if (!TableExists(db, ass.Table)) continue;
            var cols = GetColumns(db, ass.Table);
            diag.Add($"{ass.Table}: {string.Join(", ", cols)}");
            var idCol = Pick(cols, "idx", "id", "assignment_id");
            var templateCol = Pick(cols, "template", "template_id", "templateid", "musictemplate", "transitiontemplate");
            var stationCol = Pick(cols, "station", "station_id", "stationid", "station_idx");
            if (templateCol is null) continue;

            using var cmd = db.CreateCommand();
            cmd.CommandText = $"SELECT * FROM {Q(ass.Table)}";
            using var r = cmd.ExecuteReader();
            long autoId = 1;
            while (r.Read())
            {
                var templateId = L(r[templateCol]);
                long? stationId = null;
                var stationName = "Alle / onbekend";
                if (stationCol is not null && r[stationCol] is not DBNull)
                {
                    stationId = L(r[stationCol]);
                    if (!stationMap.TryGetValue(stationId.Value, out stationName!)) stationName = S(r[stationCol]);
                }
                var template = result.Templates.FirstOrDefault(x => x.Kind == ass.Kind && x.Id == templateId);
                if (template is not null) template.AssignmentCount++;

                result.TemplateAssignments.Add(new TemplateAssignment
                {
                    Id = idCol is null ? autoId++ : L(r[idCol]),
                    Kind = ass.Kind,
                    TemplateId = templateId,
                    TemplateName = template?.Name ?? $"Template {templateId}",
                    StationId = stationId,
                    StationName = string.IsNullOrWhiteSpace(stationName) ? "Alle / onbekend" : stationName,
                    Schedule = BuildScheduleText(r, cols),
                    SourceTable = ass.Table,
                    RawDetails = ReaderToDetails(r)
                });
            }
        }
    }

    private static IEnumerable<ImportedTemplateItem> ParseTemplateXmlItems(string xml, TemplateKind kind)
    {
        var output = new List<ImportedTemplateItem>();
        if (string.IsNullOrWhiteSpace(xml) || !xml.Contains('<')) return output;

        try
        {
            var doc = XDocument.Parse(xml, LoadOptions.PreserveWhitespace);
            var root = doc.Root;
            if (root is null) return output;

            // Exact mAirList schema used by the supplied database diagnosis.
            // Music templates contain direct BlockConfig elements and every BlockConfigItem
            // represents one position. Duplicate folder references are intentional and must
            // therefore never be collapsed.
            if (kind == TemplateKind.Music && root.Name.LocalName.Equals("TDBMusicTemplate", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var blockElement in root.Elements().Where(e => e.Name.LocalName.Equals("BlockConfig", StringComparison.OrdinalIgnoreCase)))
                {
                    var block = 1;
                    if (int.TryParse(blockElement.Attribute("Block")?.Value, out var parsedBlock)) block = Math.Max(1, parsedBlock);
                    var order = 0;
                    foreach (var item in blockElement.Elements().Where(e => e.Name.LocalName.Equals("BlockConfigItem", StringComparison.OrdinalIgnoreCase)))
                    {
                        order++;
                        long? folderId = null;
                        if (long.TryParse(item.Attribute("Folder")?.Value, out var parsedFolder)) folderId = parsedFolder;
                        output.Add(new ImportedTemplateItem
                        {
                            BlockNumber = block,
                            Order = order,
                            ElementType = "Map",
                            FolderId = folderId,
                            Reference = folderId.HasValue ? $"Map-ID {folderId.Value}" : "Niet gekoppelde map",
                            Raw = item.ToString(SaveOptions.DisableFormatting)
                        });
                    }
                }
                return output.OrderBy(x => x.BlockNumber).ThenBy(x => x.Order).ToList();
            }

            // Hour templates contain direct DBTemplateItem children. Read the Class, Block,
            // Item, timing and fixed-time attributes exactly as stored by mAirList.
            if (kind == TemplateKind.Playlist && root.Name.LocalName.Equals("DBTemplate", StringComparison.OrdinalIgnoreCase))
            {
                var order = 0;
                foreach (var item in root.Elements().Where(e => e.Name.LocalName.Equals("DBTemplateItem", StringComparison.OrdinalIgnoreCase)))
                {
                    order++;
                    var cls = item.Attribute("Class")?.Value ?? "Onbekend";
                    var type = NormalizeTemplateType(cls);
                    int block = 1;
                    if (int.TryParse(item.Attribute("Block")?.Value, out var parsedBlock)) block = Math.Max(1, parsedBlock);
                    long? itemId = null;
                    if (long.TryParse(item.Attribute("Item")?.Value, out var parsedItem)) itemId = parsedItem;
                    var timing = item.Attribute("Timing")?.Value;
                    var fixTime = item.Attribute("FixTime")?.Value;
                    var minute = ParseMinute(fixTime ?? "");
                    string reference = type switch
                    {
                        "Muziekblok" => $"Muziekblok {block}",
                        "Advertising" => block > 1 ? $"Advertising blok {block}" : "Advertising blok 1",
                        "Begin uur" => item.Attribute("ItemTitle")?.Value ?? "Begin uur",
                        "Einde uur" => item.Attribute("ItemTitle")?.Value ?? "Einde uur",
                        "Specifiek item" when itemId.HasValue => $"Item-ID {itemId.Value}",
                        _ => item.Attribute("ItemTitle")?.Value ?? cls
                    };
                    output.Add(new ImportedTemplateItem
                    {
                        BlockNumber = block,
                        Order = order,
                        ElementType = type,
                        Reference = reference,
                        ItemId = itemId,
                        TargetMinute = minute,
                        Timing = string.IsNullOrWhiteSpace(timing) ? "Volgorde" : timing,
                        Raw = item.ToString(SaveOptions.DisableFormatting)
                    });
                }
                return output.OrderBy(x => x.Order).ToList();
            }

            var all = doc.Descendants().ToList();

            int BlockOf(XElement element)
            {
                foreach (var current in element.AncestorsAndSelf())
                {
                    var text = current.Name.LocalName + " " +
                               string.Join(" ", current.Attributes().Select(a => a.Name.LocalName + "=" + a.Value));
                    var match = BlockIndexHintRegex.Match(text);
                    if (match.Success && int.TryParse(match.Groups[1].Value, out var n))
                        return n == 0 ? 1 : Math.Clamp(n, 1, 4);

                    var indexValue = ReadXmlValueDeep(current, "Block", "BlockIndex", "BlockNumber", "SubPlaylist", "SubPlaylistIndex", "PlaylistIndex", "MusicBlockIndex");
                    if (int.TryParse(indexValue, out n)) return n == 0 ? 1 : Math.Clamp(n, 1, 4);
                }
                return 1;
            }

            bool IsWrapper(XElement e) => WrapperElementRegex.IsMatch(e.Name.LocalName);

            bool IsSemantic(XElement e)
            {
                var n = e.Name.LocalName;
                if (SemanticElementRegex.IsMatch(n))
                    return true;
                return e.Attributes().Any(a => SemanticAttrRegex.IsMatch(a.Name.LocalName));
            }

            // Prefer the outer mAirList item wrapper. The old importer kept the deepest child,
            // which often discarded the TemplateID/FolderID stored on the wrapper.
            var candidates = all.Where(IsWrapper)
                .Where(e => !e.Ancestors().Any(IsWrapper))
                .ToList();
            if (candidates.Count == 0)
            {
                candidates = all.Where(IsSemantic)
                    .Where(e => !e.Ancestors().Any(IsSemantic))
                    .ToList();
            }

            var orderByBlock = new Dictionary<int, int>();
            foreach (var el in candidates)
            {
                var block = kind == TemplateKind.Music ? BlockOf(el) : 1;
                orderByBlock.TryGetValue(block, out var order);
                orderByBlock[block] = ++order;

                var typeRaw = ReadXmlValueDeep(el, "Type", "Class", "ItemType", "Kind", "ObjectType");
                if (string.IsNullOrWhiteSpace(typeRaw))
                {
                    var semanticChild = el.Descendants().FirstOrDefault(IsSemantic);
                    typeRaw = semanticChild?.Name.LocalName ?? el.Name.LocalName;
                }
                var type = NormalizeTemplateType(typeRaw + " " + el.Name.LocalName);

                long? folderId = ParseLongXml(el, "FolderID", "FolderId", "Folder", "FolderIdx", "FolderIndex", "CategoryID", "CategoryId");
                long? itemId = ParseLongXml(el, "ItemID", "ItemId", "Item", "ItemIdx", "DatabaseItemID", "DatabaseItemId");
                long? templateId = ParseLongXml(el, "TemplateID", "TemplateId", "MusicTemplateID", "MusicTemplateId", "Template", "MusicTemplate");
                int? musicBlockNumber = ParseIntXml(el, "MusicBlockIndex", "MusicBlock", "BlockNumber", "BlockIndex");

                var name = ReadXmlValueDeep(el, "Name", "Title", "Caption", "Description", "Command", "Value", "Text");
                var mode = ReadXmlValueDeep(el, "Mode", "Selection", "Method");
                var timing = ReadXmlValueDeep(el, "Timing", "TimeType", "FixedTimeType");
                var minuteText = ReadXmlValueDeep(el, "Minute", "TargetMinute", "Time", "StartTime");
                var targetMinute = ParseMinute(minuteText);

                string reference;
                if (folderId.HasValue) reference = $"Map-ID {folderId.Value}";
                else if (type == "Muziekblok" && musicBlockNumber.HasValue) reference = $"Muziekblok {Math.Clamp(musicBlockNumber.Value == 0 ? 1 : musicBlockNumber.Value, 1, 4)}";
                else if (templateId.HasValue) reference = $"Muziektemplate-ID {templateId.Value}";
                else if (itemId.HasValue) reference = $"Item-ID {itemId.Value}";
                else if (!string.IsNullOrWhiteSpace(name)) reference = name.Trim();
                else reference = typeRaw.Trim();

                if (!string.IsNullOrWhiteSpace(mode) && !reference.Contains(mode, StringComparison.OrdinalIgnoreCase))
                    reference += " • " + mode.Trim();

                output.Add(new ImportedTemplateItem
                {
                    BlockNumber = block,
                    Order = order,
                    ElementType = type,
                    Reference = reference,
                    FolderId = folderId,
                    ItemId = itemId,
                    TemplateId = templateId,
                    TargetMinute = targetMinute,
                    Timing = string.IsNullOrWhiteSpace(timing) ? "Volgorde" : timing.Trim(),
                    Raw = el.ToString(SaveOptions.DisableFormatting)
                });
            }

            // Independently scan all folder/category references. mAirList music templates often
            // place the actual folder IDs deeper inside Block1..Block4 collections.
            if (kind == TemplateKind.Music)
            {
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var existing in output.Where(x => x.FolderId.HasValue))
                    seen.Add($"{existing.BlockNumber}:{existing.FolderId}");

                foreach (var el in all.Where(e => Regex.IsMatch(e.Name.LocalName, @"Folder|Category", RegexOptions.IgnoreCase)))
                {
                    var folderId = ParseLongXml(el, "ID", "Id", "FolderID", "FolderId", "Value", "CategoryID", "CategoryId");
                    if (!folderId.HasValue && long.TryParse(el.Value.Trim(), out var rawId)) folderId = rawId;
                    if (!folderId.HasValue) continue;
                    var block = BlockOf(el);
                    var key = $"{block}:{folderId.Value}";
                    if (!seen.Add(key)) continue;
                    orderByBlock.TryGetValue(block, out var order);
                    orderByBlock[block] = ++order;
                    output.Add(new ImportedTemplateItem
                    {
                        BlockNumber = block,
                        Order = order,
                        ElementType = "Map",
                        FolderId = folderId,
                        Reference = $"Map-ID {folderId.Value}",
                        Raw = el.ToString(SaveOptions.DisableFormatting)
                    });
                }
            }
        }
        catch { }
        return output.OrderBy(x => x.BlockNumber).ThenBy(x => x.Order).ToList();
    }

    private static string ReadXmlValue(XElement element, params string[] names)
    {
        foreach (var name in names)
        {
            var attr = element.Attributes().FirstOrDefault(a => a.Name.LocalName.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (attr is not null && !string.IsNullOrWhiteSpace(attr.Value)) return attr.Value;
            var child = element.Elements().FirstOrDefault(a => a.Name.LocalName.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (child is not null && !string.IsNullOrWhiteSpace(child.Value)) return child.Value;
        }
        return "";
    }

    private static string ReadXmlValueDeep(XElement element, params string[] names)
    {
        var direct = ReadXmlValue(element, names);
        if (!string.IsNullOrWhiteSpace(direct)) return direct;
        foreach (var descendant in element.Descendants())
        {
            if (!names.Any(name => descendant.Name.LocalName.Equals(name, StringComparison.OrdinalIgnoreCase))) continue;
            var value = descendant.Value.Trim();
            if (!string.IsNullOrWhiteSpace(value)) return value;
        }
        return "";
    }

    private static long? ParseLongXml(XElement element, params string[] names)
    {
        var value = ReadXmlValueDeep(element, names);
        if (long.TryParse(value, out var n)) return n;
        return null;
    }

    private static int? ParseIntXml(XElement element, params string[] names)
    {
        var value = ReadXmlValueDeep(element, names);
        return int.TryParse(value, out var n) ? n : null;
    }

    private static int ParseMinute(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return 0;
        if (TimeSpan.TryParse(value, out var time)) return Math.Clamp((int)time.TotalMinutes, 0, 59);
        if (double.TryParse(value, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var number))
        {
            if (number > 3600) number /= 60d;
            return Math.Clamp((int)Math.Floor(number), 0, 59);
        }
        return 0;
    }

    private static string NormalizeTemplateType(string raw)
    {
        var value = raw.ToLowerInvariant();
        if (value.Contains("startofhour")) return "Begin uur";
        if (value.Contains("endofhour")) return "Einde uur";
        if (value.Contains("advert") || value.Contains("commercial")) return "Advertising";
        if (value.Contains("regional")) return "Regional";
        if (value.Contains("musicblock") || value.Contains("musictemplate")) return "Muziekblok";
        if (value.Contains("random") || value.Contains("folder") || value.Contains("category")) return "Map";
        if (value.Contains("dummy")) return "Dummy";
        if (value.Contains("command")) return "Commando";
        if (value.Contains("news")) return "Nieuws";
        if (value.Contains("specific") || value.Contains("item")) return "Specifiek item";
        return raw;
    }

    private static string BuildScheduleText(SqliteDataReader reader, List<string> columns)
    {
        var preferred = new[] { "day", "weekday", "hour", "start", "starttime", "end", "endtime", "date", "region", "priority" };
        var parts = new List<string>();
        foreach (var key in preferred)
        {
            var col = columns.FirstOrDefault(c => c.Equals(key, StringComparison.OrdinalIgnoreCase));
            if (col is null || reader[col] is DBNull) continue;
            var value = S(reader[col]);
            if (!string.IsNullOrWhiteSpace(value)) parts.Add($"{col}: {value}");
        }
        return parts.Count == 0 ? "Toewijzing uit mAirList" : string.Join(" • ", parts);
    }

    private static string ReadFirst(SqliteDataReader reader, List<string> columns, params string[] candidates)
    {
        var col = Pick(columns, candidates);
        return col is null || reader[col] is DBNull ? "" : S(reader[col]);
    }

    private static string ReaderToDetails(SqliteDataReader reader)
    {
        var lines = new List<string>();
        for (var i = 0; i < reader.FieldCount; i++)
        {
            var value = reader.IsDBNull(i) ? "NULL" : S(reader.GetValue(i));
            if (value.Length > 2000) value = value[..2000] + "…";
            lines.Add($"{reader.GetName(i)} = {value}");
        }
        return string.Join(Environment.NewLine, lines);
    }


    private static void ResolveTemplateFolderReferences(MldbImportResult result, List<string> diag)
    {
        var foldersById = result.Folders
            .GroupBy(x => x.Id)
            .ToDictionary(g => g.Key, g => g.First());
        var resolved = 0;
        var unresolved = 0;

        foreach (var template in result.Templates)
        {
            foreach (var imported in template.ImportedItems)
            {
                if (!imported.FolderId.HasValue) continue;
                if (foldersById.TryGetValue(imported.FolderId.Value, out var folder))
                {
                    imported.Reference = string.IsNullOrWhiteSpace(folder.FullPath) ? folder.Name : folder.FullPath;
                    resolved++;
                }
                else
                {
                    imported.Reference = $"Map-ID {imported.FolderId.Value} (niet gevonden in folders)";
                    unresolved++;
                }
            }

            if (template.ImportedItems.Count > 0)
            {
                template.ImportedPositions.Clear();
                foreach (var imported in template.ImportedItems.OrderBy(x => x.BlockNumber).ThenBy(x => x.Order))
                    template.ImportedPositions.Add(string.IsNullOrWhiteSpace(imported.Reference)
                        ? (imported.FolderId.HasValue ? $"Map-ID {imported.FolderId.Value}" : imported.ElementType)
                        : imported.Reference);
            }
        }

        diag.Add($"Template-mappen: {resolved} mapreferenties opgelost, {unresolved} niet opgelost.");
    }

    private static void ImportMusicTemplateContents(SqliteConnection db, MldbImportResult result, List<string> diag)
    {
        if (!TableExists(db, "item_containercontent")) return;
        var cols = GetColumns(db, "item_containercontent");
        diag.Add($"item_containercontent: {string.Join(", ", cols)}");
        var containerCol = Pick(cols, "container", "container_id", "containerid", "container_idx", "parent", "parent_id", "parent_idx", "item_container", "template", "template_id", "musictemplate");
        var itemCol = Pick(cols, "item", "item_id", "itemid", "item_idx", "child", "child_id", "child_idx", "content", "content_id", "content_idx");
        var orderCol = Pick(cols, "position", "sort", "sortorder", "sort_order", "ord", "order", "sequence", "idx");
        if (containerCol is null || itemCol is null)
        {
            diag.Add("Template-inhoud: container- of itemkolom niet herkend.");
            return;
        }

        var foldersById = result.Folders.ToDictionary(x => x.Id);
        var itemFolders = new Dictionary<long, List<long>>();
        if (TableExists(db, "item_folders"))
        {
            var ic = GetColumns(db, "item_folders");
            var li = Pick(ic, "item", "item_id", "itemid", "item_idx");
            var lf = Pick(ic, "folder", "folder_id", "folderid", "folder_idx");
            if (li is not null && lf is not null)
            {
                using var q = db.CreateCommand();
                q.CommandText = $"SELECT {Q(li)}, {Q(lf)} FROM {Q("item_folders")}";
                using var rr = q.ExecuteReader();
                while (rr.Read())
                {
                    var iid = L(rr.GetValue(0));
                    var fid = L(rr.GetValue(1));
                    if (!itemFolders.TryGetValue(iid, out var list)) itemFolders[iid] = list = new List<long>();
                    if (!list.Contains(fid)) list.Add(fid);
                }
            }
        }

        // Alle items lezen, ook containers, commando's en template-items. De gewone songimport
        // bevat alleen de velden die voor de muziekbibliotheek nodig zijn.
        var itemLabels = new Dictionary<long, string>();
        var itemTypes = new Dictionary<long, string>();
        if (TableExists(db, "items"))
        {
            var ic = GetColumns(db, "items");
            var iid = Pick(ic, "idx", "id", "item_id", "itemid");
            var title = Pick(ic, "title", "name", "item_title");
            var artist = Pick(ic, "artist", "artist_name", "artistname");
            var type = Pick(ic, "type", "itemtype", "item_type", "class", "kind");
            var file = Pick(ic, "filename", "file_name", "filepath", "file_path", "url");
            if (iid is not null)
            {
                using var q = db.CreateCommand();
                q.CommandText = $"SELECT {Q(iid)}, {Sel(artist, "''")}, {Sel(title, "''")}, {Sel(type, "''")}, {Sel(file, "''")} FROM {Q("items")}";
                using var rr = q.ExecuteReader();
                while (rr.Read())
                {
                    var id = L(rr.GetValue(0));
                    var a = S(rr.GetValue(1));
                    var t = S(rr.GetValue(2));
                    var ty = S(rr.GetValue(3));
                    var f = S(rr.GetValue(4));
                    var label = string.Join(" – ", new[] { a, t }.Where(x => !string.IsNullOrWhiteSpace(x)));
                    if (string.IsNullOrWhiteSpace(label)) label = !string.IsNullOrWhiteSpace(f) ? Path.GetFileName(f) : $"item-id {id}";
                    itemLabels[id] = label;
                    itemTypes[id] = ty;
                }
            }
        }

        var edges = new Dictionary<long, List<(long Child, long Order)>>();
        using (var cmd = db.CreateCommand())
        {
            cmd.CommandText = $"SELECT {Q(containerCol)}, {Q(itemCol)}, {Sel(orderCol, "0")} FROM {Q("item_containercontent")} ORDER BY {Q(containerCol)}, {Sel(orderCol, "0")}";
            using var r = cmd.ExecuteReader();
            long fallbackOrder = 0;
            while (r.Read())
            {
                var parent = L(r.GetValue(0));
                var child = L(r.GetValue(1));
                var ord = r.GetValue(2) is DBNull ? fallbackOrder++ : L(r.GetValue(2));
                if (!edges.TryGetValue(parent, out var list)) edges[parent] = list = new List<(long, long)>();
                list.Add((child, ord));
            }
        }

        string FolderLabel(long itemId)
        {
            if (!itemFolders.TryGetValue(itemId, out var ids)) return "";
            return string.Join(" || ", ids.Select(id => foldersById.TryGetValue(id, out var f) ? (string.IsNullOrWhiteSpace(f.FullPath) ? f.Name : f.FullPath) : "")
                .Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase));
        }

        string Describe(long itemId)
        {
            var folders = FolderLabel(itemId);
            var label = itemLabels.TryGetValue(itemId, out var l) ? l : $"item-id {itemId}";
            var type = itemTypes.TryGetValue(itemId, out var ty) && !string.IsNullOrWhiteSpace(ty) ? $" [{ty}]" : "";
            if (!string.IsNullOrWhiteSpace(folders)) return folders;
            return label + type;
        }

        List<string> Resolve(long root)
        {
            var output = new List<string>();
            var seen = new HashSet<long>();
            void Walk(long parent, int depth)
            {
                if (depth > 8 || !seen.Add(parent)) return;
                if (!edges.TryGetValue(parent, out var children)) return;
                foreach (var entry in children.OrderBy(x => x.Order))
                {
                    var child = entry.Child;
                    var folder = FolderLabel(child);
                    if (!string.IsNullOrWhiteSpace(folder)) output.Add(folder);
                    else if (edges.ContainsKey(child)) Walk(child, depth + 1);
                    else output.Add(Describe(child));
                }
            }
            Walk(root, 0);
            return output;
        }

        foreach (var template in result.Templates)
        {
            // Resolve structured XML references to stable full folder paths and template names.
            foreach (var imported in template.ImportedItems)
            {
                if (imported.FolderId.HasValue && foldersById.TryGetValue(imported.FolderId.Value, out var importedFolder))
                    imported.Reference = string.IsNullOrWhiteSpace(importedFolder.FullPath) ? importedFolder.Name : importedFolder.FullPath;
                else if (imported.TemplateId.HasValue)
                {
                    var linked = result.Templates.FirstOrDefault(x => x.Kind == TemplateKind.Music && x.Id == imported.TemplateId.Value);
                    if (linked is not null) imported.Reference = linked.Name;
                }
                else if (imported.ItemId.HasValue && itemLabels.TryGetValue(imported.ItemId.Value, out var itemLabel))
                {
                    imported.Reference = itemLabel;
                }
            }
            if (template.ImportedItems.Count > 0)
            {
                template.ImportedPositions.Clear();
                foreach (var imported in template.ImportedItems.OrderBy(x => x.BlockNumber).ThenBy(x => x.Order))
                    template.ImportedPositions.Add(imported.Reference);
            }

            var roots = new List<long> { template.Id };
            if (template.ContainerId.HasValue) roots.Insert(0, template.ContainerId.Value);

            // Sommige mAirList-versies bewaren de containerreferentie in een anders benoemde
            // numerieke kolom. Neem daarom alle plausibele ID's uit de ruwe detailregels mee.
            foreach (var line in template.RawDetails.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var eq = line.IndexOf('=');
                if (eq < 0) continue;
                var key = line[..eq].Trim();
                if (!(key.Contains("item", StringComparison.OrdinalIgnoreCase) || key.Contains("container", StringComparison.OrdinalIgnoreCase) || key.Contains("content", StringComparison.OrdinalIgnoreCase) || key.Contains("root", StringComparison.OrdinalIgnoreCase))) continue;
                if (long.TryParse(line[(eq + 1)..].Trim(), out var value) && value > 0) roots.Add(value);
            }

            if (template.ImportedPositions.Count > 0)
            {
                for (var i = 0; i < template.ImportedPositions.Count; i++)
                {
                    template.ImportedPositions[i] = Regex.Replace(template.ImportedPositions[i], @"Folder(?:ID|Id):\s*(\d+)", match =>
                    {
                        if (!long.TryParse(match.Groups[1].Value, out var folderId) || !foldersById.TryGetValue(folderId, out var folder)) return match.Value;
                        return "Map: " + (string.IsNullOrWhiteSpace(folder.FullPath) ? folder.Name : folder.FullPath);
                    }, RegexOptions.IgnoreCase);
                }
                template.RawDetails += Environment.NewLine + Environment.NewLine + "GESTRUCTUREERDE XML-INHOUD" + Environment.NewLine +
                    string.Join(Environment.NewLine, template.ImportedItems.OrderBy(x => x.BlockNumber).ThenBy(x => x.Order)
                        .Select(x => $"Blok {x.BlockNumber}, positie {x.Order}: {x.ElementType} — {x.Reference}"));
            }
            var positions = new List<string>();
            foreach (var root in roots.Distinct())
            {
                positions = Resolve(root);
                if (positions.Count > 0) break;
            }
            foreach (var position in positions)
            {
                if (!template.ImportedPositions.Any(x => x.Equals(position, StringComparison.OrdinalIgnoreCase)))
                    template.ImportedPositions.Add(position);
            }
            if (template.ImportedPositions.Count > 0)
            {
                template.RawDetails += Environment.NewLine + Environment.NewLine + "INHOUD" + Environment.NewLine +
                    string.Join(Environment.NewLine, template.ImportedPositions.Select((x, i) => $"Positie {i + 1}: {x}"));
            }
            else
            {
                template.RawDetails += Environment.NewLine + Environment.NewLine + "INHOUD: geen gekoppelde containerregels gevonden.";
            }
        }
        diag.Add($"Template-inhoud: {result.Templates.Count(x => x.ImportedPositions.Count > 0)}/{result.Templates.Count} templates met inhoud gekoppeld.");
    }

    private static DateTime? ParseDate(object value)
    {
        if (value is null || value is DBNull) return null;
        if (value is DateTime dt) return dt;
        var text = S(value);
        if (DateTime.TryParse(text, out dt)) return dt;
        if (double.TryParse(text, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var n))
        {
            try
            {
                if (n > 10_000_000_000_000) return new DateTime(Convert.ToInt64(n));
                if (n > 10_000_000_000) return DateTimeOffset.FromUnixTimeMilliseconds(Convert.ToInt64(n)).LocalDateTime;
                if (n > 1_000_000_000) return DateTimeOffset.FromUnixTimeSeconds(Convert.ToInt64(n)).LocalDateTime;
                if (n > 20_000) return DateTime.FromOADate(n);
            }
            catch { }
        }
        return null;
    }

    private static TimeSpan ParseDuration(object value)
    {
        if (value is null || value is DBNull) return TimeSpan.Zero;

        var text = S(value).Trim();
        if (string.IsNullOrWhiteSpace(text)) return TimeSpan.Zero;

        // Alleen waarden met een dubbele punt als echte TimeSpan-tekst behandelen.
        // Zo wordt een groot numeriek databasegetal niet per ongeluk als tijdnotatie geïnterpreteerd.
        if (text.Contains(':') &&
            TimeSpan.TryParse(text, System.Globalization.CultureInfo.InvariantCulture, out var parsedText) &&
            parsedText >= TimeSpan.Zero && parsedText <= TimeSpan.FromDays(7))
        {
            return parsedText;
        }

        if (!double.TryParse(text, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var raw) &&
            !double.TryParse(text, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.CurrentCulture, out raw))
        {
            return TimeSpan.Zero;
        }

        if (raw < 0 || double.IsNaN(raw) || double.IsInfinity(raw)) return TimeSpan.Zero;

        // Normale mAirList-waarde: seconden met decimalen.
        const double maxSeconds = 7 * 24 * 60 * 60;
        if (raw <= maxSeconds)
            return SafeFromSeconds(raw);

        // Sommige exports/databaseversies leveren milliseconden.
        const double maxMilliseconds = maxSeconds * 1000d;
        if (raw <= maxMilliseconds)
            return SafeFromSeconds(raw / 1000d);

        // Laatste veilige herkenning: .NET ticks (100 ns).
        var maxTicks = TimeSpan.FromDays(7).Ticks;
        if (raw <= maxTicks)
        {
            try { return TimeSpan.FromTicks(Convert.ToInt64(raw)); }
            catch { return TimeSpan.Zero; }
        }

        // Onrealistische/sentinelwaarde: song behouden, duur op nul zetten.
        return TimeSpan.Zero;
    }

    private static TimeSpan SafeFromSeconds(double seconds)
    {
        if (seconds < 0 || seconds > TimeSpan.MaxValue.TotalSeconds) return TimeSpan.Zero;
        try { return TimeSpan.FromSeconds(seconds); }
        catch (OverflowException) { return TimeSpan.Zero; }
        catch (ArgumentException) { return TimeSpan.Zero; }
    }

    private static bool TableExists(SqliteConnection db, string table) =>
        GetScalarLong(db, "SELECT COUNT(*) FROM sqlite_master WHERE type IN ('table','view') AND lower(name)=lower($n)", ("$n", table)) > 0;

    private static long GetScalarLong(SqliteConnection db, string sql, params (string, object)[] args)
    {
        using var cmd = db.CreateCommand(); cmd.CommandText = sql;
        foreach (var a in args) cmd.Parameters.AddWithValue(a.Item1, a.Item2);
        return Convert.ToInt64(cmd.ExecuteScalar() ?? 0);
    }

    private static List<string> GetColumns(SqliteConnection db, string table)
    {
        var list = new List<string>(); using var cmd = db.CreateCommand(); cmd.CommandText = $"PRAGMA table_info({Q(table)})";
        using var r = cmd.ExecuteReader(); while (r.Read()) list.Add(r.GetString(1)); return list;
    }
    private static string? Pick(IEnumerable<string> cols, params string[] names) => names.Select(n => cols.FirstOrDefault(c => c.Equals(n, StringComparison.OrdinalIgnoreCase))).FirstOrDefault(x => x is not null);
    private static string Sel(string? column, string fallback) => column is null ? fallback : Q(column);
    private static string Q(string s) => "\"" + s.Replace("\"", "\"\"") + "\"";
    private static string S(object? v) => v is null || v is DBNull ? "" : Convert.ToString(v) ?? "";
    private static long L(object? v) => long.TryParse(S(v), out var n) ? n : 0;
    private static string Normalize(string s) => new string(s.Trim().ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using VersuzMusicPlanner.Models;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    // 1.4.69 – dynamische, mAirList-achtige virtuele databasefolders.
    // Deze folders kopiëren geen songs: één Song-object kan tegelijk zichtbaar zijn
    // onder Genre, Jaar, Taal, BPM, een wekelijkse hitlijst, enzovoort.

    const string VirtualFolderPrefix169 = "@vf|";
    const string VirtualGroupPrefix169 = "@vgroup|";
    const string VirtualChartPrefix169 = "@chart|";
    readonly HashSet<long> _databaseVirtualRankedSongIds169 = new();

    sealed record VirtualAttributeDefinition169(string Field, string Label, bool PlannerVisible = true);
    sealed record VirtualDatabaseSelection169(IEnumerable<Song> Songs, string Title);

    static readonly VirtualAttributeDefinition169[] VirtualAttributeDefinitions169 =
    {
        new("genre", "Genre"),
        new("year", "Jaar"),
        new("decade", "Decennium / era"),
        new("language", "Taal"),
        new("energy", "Energie"),
        new("bpm", "BPM"),
        new("key", "Key / Camelot"),
        new("mood", "Mood"),
        new("gender", "Stemtype"),
        new("popularity", "Populariteit"),
        new("itemtype", "Itemtype"),
        new("category", "Categorie"),
        new("source", "Bron"),
        new("active", "Actief / inactief"),
        new("hook", "Hookstatus"),
        new("metadata", "Ontbrekende metadata", false),
        new("artist", "Artiest", false),
        new("album", "Album", false),
        new("label", "Label", false),
        new("country", "Land", false),
        new("soundcode", "Soundcode", false),
        new("tags", "Tags (Last.fm)", false),
        new("style", "Discogs style", false)
    };

    static string EncodeVirtualValue169(string value) => Uri.EscapeDataString(value ?? "");
    static string DecodeVirtualValue169(string value)
    {
        try { return Uri.UnescapeDataString(value ?? ""); }
        catch { return value ?? ""; }
    }

    static string MakeVirtualFolderTag169(string field, string value)
        => $"{VirtualFolderPrefix169}{field}|{EncodeVirtualValue169(value)}";

    static string MakeVirtualGroupTag169(string field)
        => $"{VirtualGroupPrefix169}{field}";

    static string MakeVirtualChartTag169(Guid id)
        => $"{VirtualChartPrefix169}{id:N}";

    static bool TryParseVirtualFolderTag169(string? tag, out string field, out string value)
    {
        field = "";
        value = "";
        if (string.IsNullOrWhiteSpace(tag) || !tag.StartsWith(VirtualFolderPrefix169, StringComparison.OrdinalIgnoreCase)) return false;
        var rest = tag[VirtualFolderPrefix169.Length..];
        var split = rest.IndexOf('|');
        if (split <= 0) return false;
        field = rest[..split];
        value = DecodeVirtualValue169(rest[(split + 1)..]);
        return true;
    }

    static bool TryParseVirtualChartTag169(string? tag, out Guid id)
    {
        id = Guid.Empty;
        if (string.IsNullOrWhiteSpace(tag) || !tag.StartsWith(VirtualChartPrefix169, StringComparison.OrdinalIgnoreCase)) return false;
        return Guid.TryParseExact(tag[VirtualChartPrefix169.Length..], "N", out id)
            || Guid.TryParse(tag[VirtualChartPrefix169.Length..], out id);
    }

    bool IsVirtualDatabaseReference169(string? reference)
        => !string.IsNullOrWhiteSpace(reference)
           && (reference.StartsWith(VirtualFolderPrefix169, StringComparison.OrdinalIgnoreCase)
               || reference.StartsWith(VirtualChartPrefix169, StringComparison.OrdinalIgnoreCase));

    TreeViewItem BuildVirtualAttributesRoot169()
    {
        var root = new TreeViewItem
        {
            Header = "ATTRIBUTEN",
            Tag = "@virtual-root-attributes",
            IsExpanded = false,
            FontWeight = FontWeights.SemiBold
        };

        foreach (var definition in VirtualAttributeDefinitions169)
        {
            var item = new TreeViewItem
            {
                Header = definition.Label,
                Tag = MakeVirtualGroupTag169(definition.Field)
            };
            // Lazy loading: vooral Artiest/Album kunnen duizenden waarden bevatten.
            item.Items.Add(new TreeViewItem { Header = "Laden…", Tag = "@virtual-placeholder" });
            item.Expanded += VirtualAttributeGroup169_Expanded;
            root.Items.Add(item);
        }
        return root;
    }

    TreeViewItem BuildVirtualListsRoot169()
    {
        var root = new TreeViewItem
        {
            Header = $"LIJSTEN ({_rankedLists.Count})",
            Tag = "@virtual-root-lists",
            IsExpanded = false,
            FontWeight = FontWeights.SemiBold
        };

        var weeklyGroups = _rankedLists
            .Where(x => x.IsWeeklyChart)
            .GroupBy(x => string.IsNullOrWhiteSpace(x.ChartName) ? "Hitlijst" : x.ChartName.Trim(), StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (var family in weeklyGroups)
        {
            var editions = family.OrderByDescending(x => x.ChartYear).ThenByDescending(x => x.ChartWeek).ToList();
            var familyNode = new TreeViewItem
            {
                Header = $"{family.Key} ({editions.Count} edities)",
                Tag = $"@chart-family|{EncodeVirtualValue169(family.Key)}"
            };
            foreach (var list in editions)
            {
                var resolvedCount = list.Entries.Count(x => ResolveRankingEntrySong(x, false) is not null);
                familyNode.Items.Add(new TreeViewItem
                {
                    Header = $"week {list.ChartWeek:00}/{list.ChartYear} ({resolvedCount}/{list.Entries.Count})",
                    Tag = MakeVirtualChartTag169(list.Id)
                });
            }
            root.Items.Add(familyNode);
        }

        var otherLists = _rankedLists.Where(x => !x.IsWeeklyChart).OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToList();
        if (otherLists.Count > 0)
        {
            var otherNode = new TreeViewItem { Header = $"Andere lijsten ({otherLists.Count})", Tag = "@chart-family|other" };
            foreach (var list in otherLists)
            {
                var resolvedCount = list.Entries.Count(x => ResolveRankingEntrySong(x, false) is not null);
                otherNode.Items.Add(new TreeViewItem
                {
                    Header = $"{list.Name} ({resolvedCount}/{list.Entries.Count})",
                    Tag = MakeVirtualChartTag169(list.Id)
                });
            }
            root.Items.Add(otherNode);
        }

        if (_rankedLists.Count == 0)
            root.Items.Add(new TreeViewItem { Header = "Nog geen lijsten geïmporteerd", Tag = "@chart-empty", IsEnabled = false });

        return root;
    }

    void VirtualAttributeGroup169_Expanded(object sender, RoutedEventArgs e)
    {
        if (sender is not TreeViewItem group) return;
        var tag = group.Tag?.ToString() ?? "";
        if (!tag.StartsWith(VirtualGroupPrefix169, StringComparison.OrdinalIgnoreCase)) return;
        if (group.Items.Count != 1 || group.Items[0] is not TreeViewItem placeholder || !string.Equals(placeholder.Tag?.ToString(), "@virtual-placeholder", StringComparison.Ordinal)) return;

        var field = tag[VirtualGroupPrefix169.Length..];
        group.Items.Clear();
        foreach (var row in GetVirtualAttributeValues169(field))
        {
            group.Items.Add(new TreeViewItem
            {
                Header = $"{row.Value} ({row.Count})",
                Tag = MakeVirtualFolderTag169(field, row.Value)
            });
        }
        if (group.Items.Count == 0)
            group.Items.Add(new TreeViewItem { Header = "Geen waarden", Tag = "@virtual-empty", IsEnabled = false });

        e.Handled = true;
    }

    List<(string Value, int Count)> GetVirtualAttributeValues169(string field)
    {
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var song in _songs)
        {
            foreach (var value in VirtualValuesForSong169(song, field).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var clean = string.IsNullOrWhiteSpace(value) ? "Onbekend" : value.Trim();
                counts[clean] = counts.TryGetValue(clean, out var count) ? count + 1 : 1;
            }
        }

        IOrderedEnumerable<KeyValuePair<string, int>> ordered = field switch
        {
            "year" => counts.OrderByDescending(x => int.TryParse(x.Key, out var n) ? n : int.MinValue).ThenBy(x => x.Key, StringComparer.OrdinalIgnoreCase),
            "energy" or "bpm" or "popularity" => counts.OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase),
            _ => counts.OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase)
        };
        return ordered.Select(x => (x.Key, x.Value)).ToList();
    }

    IEnumerable<string> VirtualValuesForSong169(Song song, string field)
    {
        switch ((field ?? "").Trim().ToLowerInvariant())
        {
            case "genre":
                return SplitMetadataValues169(song.CombinedGenres);
            case "year":
                return new[] { EffectiveYear169(song) > 0 ? EffectiveYear169(song).ToString(CultureInfo.InvariantCulture) : "Onbekend" };
            case "decade":
                return new[] { EffectiveDecade169(song) };
            case "language":
                return SplitMetadataValues169(song.Language).Select(PrettyLanguage169);
            case "energy":
                return new[] { EnergyBand169(song) };
            case "bpm":
                return new[] { BpmBand169(song) };
            case "key":
            {
                var key = !string.IsNullOrWhiteSpace(song.SpotifyCamelotKey) ? song.SpotifyCamelotKey : song.SpotifyMusicalKey;
                return new[] { string.IsNullOrWhiteSpace(key) ? "Onbekend" : key.Trim() };
            }
            case "mood":
                return SplitMetadataValues169(song.Mood);
            case "gender":
                return new[] { string.IsNullOrWhiteSpace(song.Gender) ? "Onbekend" : song.Gender.Trim() };
            case "popularity":
                return new[] { PopularityBand169(song.PopularityScore) };
            case "itemtype":
                return new[] { string.IsNullOrWhiteSpace(song.ItemType) ? "Onbekend" : song.ItemType.Trim() };
            case "category":
                return new[] { string.IsNullOrWhiteSpace(song.Category) ? "Onbekend" : song.Category.Trim() };
            case "source":
                return new[] { SongSource169(song) };
            case "active":
                return new[] { song.Active ? "Actief" : "Inactief" };
            case "hook":
                return new[] { song.HasHook ? "Hook aanwezig" : "Geen hook" };
            case "metadata":
                return MissingMetadata169(song);
            case "artist":
                return new[] { string.IsNullOrWhiteSpace(song.Artist) ? "Onbekend" : song.Artist.Trim() };
            case "album":
                return new[] { string.IsNullOrWhiteSpace(song.SpotifyAlbum) ? "Onbekend" : song.SpotifyAlbum.Trim() };
            case "label":
                return SplitMetadataValues169(song.DiscogsLabel);
            case "country":
                return SplitMetadataValues169(song.DiscogsCountry);
            case "soundcode":
                return new[] { string.IsNullOrWhiteSpace(song.SoundCode) ? "Onbekend" : song.SoundCode.Trim() };
            case "tags":
                return SplitMetadataValues169(song.LastFmTags);
            case "style":
                return SplitMetadataValues169(song.DiscogsStyles);
            default:
                return Array.Empty<string>();
        }
    }

    static IEnumerable<string> SplitMetadataValues169(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return new[] { "Onbekend" };
        return value.Split(new[] { ',', ';', '|', '/' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(x => !string.IsNullOrWhiteSpace(x));
    }

    static string PrettyLanguage169(string value)
    {
        var normalized = Song.NormalizeLanguageToken(value);
        if (string.IsNullOrWhiteSpace(normalized)) return "Onbekend";
        return CultureInfo.GetCultureInfo("nl-BE").TextInfo.ToTitleCase(normalized);
    }

    static string EnergyBand169(Song song)
    {
        var energy = song.SpotifyEnergy.HasValue
            ? Math.Clamp((int)Math.Round(song.SpotifyEnergy.Value * 5.0), 1, 5)
            : Math.Clamp(song.Energy <= 0 ? 3 : song.Energy, 1, 5);
        return energy switch
        {
            1 => "1 • Zeer laag",
            2 => "2 • Laag",
            3 => "3 • Medium",
            4 => "4 • Hoog",
            _ => "5 • Zeer hoog"
        };
    }


    static int EffectiveYear169(Song song)
    {
        if (song.Year > 0) return song.Year;
        var release = (song.SpotifyReleaseDate ?? "").Trim();
        return release.Length >= 4 && int.TryParse(release[..4], out var year) && year is >= 1900 and <= 2200 ? year : 0;
    }

    static string EffectiveDecade169(Song song)
    {
        if (!string.IsNullOrWhiteSpace(song.Era)) return song.Era.Trim();
        var year = EffectiveYear169(song);
        return year switch
        {
            >= 2020 => "2020s", >= 2010 => "2010s", >= 2000 => "2000s", >= 1990 => "1990s",
            >= 1980 => "1980s", >= 1970 => "1970s", > 0 => "Pre-1970", _ => "Onbekend"
        };
    }

    static int EffectiveBpm169(Song song)
        => song.Bpm > 0 ? song.Bpm : song.SpotifyTempo.HasValue ? (int)Math.Round(song.SpotifyTempo.Value) : 0;

    static string BpmBand169(Song song)
    {
        var bpm = EffectiveBpm169(song);
        return bpm switch
        {
            <= 0 => "Onbekend",
            < 90 => "< 90 BPM",
            < 110 => "90–109 BPM",
            < 120 => "110–119 BPM",
            < 125 => "120–124 BPM",
            < 130 => "125–129 BPM",
            < 140 => "130–139 BPM",
            _ => "140+ BPM"
        };
    }

    static string PopularityBand169(int score) => score switch
    {
        <= 0 => "Onbekend",
        < 20 => "01–19 • Zeer laag",
        < 40 => "20–39 • Laag",
        < 60 => "40–59 • Medium",
        < 80 => "60–79 • Hoog",
        _ => "80–100 • Zeer hoog"
    };

    static string SongSource169(Song song)
    {
        if (song.Id < 0 || !string.IsNullOrWhiteSpace(song.ManualLocalFileName)) return "Rotation One lokaal";
        if (!string.IsNullOrWhiteSpace(song.FileName)) return "mAirList";
        if (!string.IsNullOrWhiteSpace(song.LocalFileName)) return "Lokaal bestand";
        return "Onbekend";
    }

    static IEnumerable<string> MissingMetadata169(Song song)
    {
        var result = new List<string>();
        if (string.IsNullOrWhiteSpace(song.CombinedGenres)) result.Add("Genre ontbreekt");
        if (EffectiveYear169(song) <= 0) result.Add("Jaar ontbreekt");
        if (string.IsNullOrWhiteSpace(song.Language)) result.Add("Taal ontbreekt");
        if (EffectiveBpm169(song) <= 0) result.Add("BPM ontbreekt");
        if (string.IsNullOrWhiteSpace(song.SpotifyCamelotKey) && string.IsNullOrWhiteSpace(song.SpotifyMusicalKey)) result.Add("Key ontbreekt");
        if (!song.LoudnessLufs.HasValue) result.Add("LUFS ontbreekt");
        if (!song.HasHook) result.Add("Hook ontbreekt");
        if (result.Count == 0) result.Add("Metadata compleet");
        return result;
    }

    bool VirtualSongMatches169(Song song, string field, string value)
        => VirtualValuesForSong169(song, field).Any(x => string.Equals(string.IsNullOrWhiteSpace(x) ? "Onbekend" : x.Trim(), value, StringComparison.OrdinalIgnoreCase));

    VirtualDatabaseSelection169? ResolveVirtualDatabaseSelection169(string? tag, bool updateUiRank = true)
    {
        // Positiekolom is alleen relevant voor een concrete lijsteditie. De planner gebruikt
        // deze resolver ook en mag daarbij geen UI-state van 20k+ songs muteren. Wis alleen
        // songs die in de vorige chartweergave effectief een positie kregen.
        if (updateUiRank && _databaseVirtualRankedSongIds169.Count > 0)
        {
            foreach (var songId in _databaseVirtualRankedSongIds169)
                if (_songById.TryGetValue(songId, out var rankedSong)) rankedSong.DatabaseVirtualRank = null;
            _databaseVirtualRankedSongIds169.Clear();
        }

        if (TryParseVirtualFolderTag169(tag, out var field, out var value))
        {
            var definition = VirtualAttributeDefinitions169.FirstOrDefault(x => x.Field.Equals(field, StringComparison.OrdinalIgnoreCase));
            var label = definition?.Label ?? field;
            return new VirtualDatabaseSelection169(_songs.Where(x => VirtualSongMatches169(x, field, value)), $"{label} • {value}");
        }

        if (TryParseVirtualChartTag169(tag, out var id))
        {
            var list = _rankedLists.FirstOrDefault(x => x.Id == id);
            if (list is null) return new VirtualDatabaseSelection169(Array.Empty<Song>(), "Lijst niet gevonden");

            // Databaseweergave: #1 bovenaan. Eén song wordt maar één keer getoond,
            // ook als een foutieve import hem dubbel in dezelfde lijst bevat.
            var songs = new List<Song>();
            var seen = new HashSet<long>();
            foreach (var entry in list.Entries.Where(x => x.Key > 0).OrderBy(x => x.Key))
            {
                var song = ResolveRankingEntrySong(entry, false);
                if (song is null || !seen.Add(song.Id)) continue;
                if (updateUiRank)
                {
                    song.DatabaseVirtualRank = entry.Key;
                    _databaseVirtualRankedSongIds169.Add(song.Id);
                }
                songs.Add(song);
            }
            var title = list.IsWeeklyChart
                ? $"{list.ChartName} • week {list.ChartWeek:00}/{list.ChartYear} • {songs.Count}/{list.Entries.Count} gekoppeld"
                : $"{list.Name} • {songs.Count}/{list.Entries.Count} gekoppeld";
            return new VirtualDatabaseSelection169(songs, title);
        }

        return null;
    }

    // Wordt door RefreshFolderTree aangeroepen na HOOKS en vóór de echte mappen.
    void AddVirtualDatabaseRoots169(ItemCollection items)
    {
        items.Add(BuildVirtualAttributesRoot169());
        items.Add(BuildVirtualListsRoot169());
    }

    // Zoek een geselecteerde virtuele tag na een tree-refresh terug en bouw alleen de
    // benodigde lazy groep uit. Zo blijft de database snel maar verlies je je selectie niet.
    bool RestoreVirtualTreeSelection169(string selectedTag)
    {
        if (string.IsNullOrWhiteSpace(selectedTag)) return false;
        if (!TryParseVirtualFolderTag169(selectedTag, out var field, out _) && !TryParseVirtualChartTag169(selectedTag, out _)) return false;

        foreach (var rootRaw in FolderTree.Items)
        {
            if (rootRaw is not TreeViewItem root) continue;
            if (TryParseVirtualFolderTag169(selectedTag, out field, out _))
            {
                var group = root.Items.OfType<TreeViewItem>().FirstOrDefault(x => string.Equals(x.Tag?.ToString(), MakeVirtualGroupTag169(field), StringComparison.OrdinalIgnoreCase));
                if (group is null) continue;
                group.IsExpanded = true;
                foreach (var child in group.Items.OfType<TreeViewItem>())
                {
                    if (!string.Equals(child.Tag?.ToString(), selectedTag, StringComparison.OrdinalIgnoreCase)) continue;
                    child.IsSelected = true;
                    child.BringIntoView();
                    return true;
                }
            }
            else if (TryParseVirtualChartTag169(selectedTag, out _))
            {
                foreach (var family in root.Items.OfType<TreeViewItem>())
                {
                    var child = family.Items.OfType<TreeViewItem>().FirstOrDefault(x => string.Equals(x.Tag?.ToString(), selectedTag, StringComparison.OrdinalIgnoreCase));
                    if (child is null) continue;
                    family.IsExpanded = true;
                    child.IsSelected = true;
                    child.BringIntoView();
                    return true;
                }
            }
        }
        return false;
    }

    // Planner-integratie: een virtuele databasefolder kan exact zoals een gewone
    // 'Random uit map'-bron gebruikt worden. Het resultaat blijft dynamisch.
    IEnumerable<Song>? ResolveVirtualPlanningSource169(string? reference)
        => ResolveVirtualDatabaseSelection169(reference, updateUiRank: false)?.Songs;

    void AddVirtualPlanningReferenceChoices169()
    {
        // Alleen scheduler-relevante attributen in de uurtemplatekeuze. Grote navigatiegroepen
        // als Artiest/Album/Label blijven wel volledig beschikbaar in Database.
        foreach (var definition in VirtualAttributeDefinitions169.Where(x => x.PlannerVisible))
        {
            foreach (var value in GetVirtualAttributeValues169(definition.Field))
            {
                _templateReferenceChoices.Add(new TemplateReferenceChoice
                {
                    Type = "Random uit map",
                    Value = MakeVirtualFolderTag169(definition.Field, value.Value),
                    Display = $"Virtueel • {definition.Label} = {value.Value} ({value.Count})",
                    SearchText = $"virtueel smart map attribute {definition.Label} {value.Value}"
                });
            }
        }

        foreach (var list in _rankedLists.OrderBy(x => x.IsWeeklyChart ? 0 : 1)
                     .ThenBy(x => x.IsWeeklyChart ? x.ChartName : x.Name, StringComparer.OrdinalIgnoreCase)
                     .ThenByDescending(x => x.ChartYear).ThenByDescending(x => x.ChartWeek))
        {
            var resolved = list.Entries.Count(x => ResolveRankingEntrySong(x, false) is not null);
            var display = list.IsWeeklyChart
                ? $"Virtuele lijst • {list.ChartName} week {list.ChartWeek:00}/{list.ChartYear} ({resolved})"
                : $"Virtuele lijst • {list.Name} ({resolved})";
            _templateReferenceChoices.Add(new TemplateReferenceChoice
            {
                Type = "Random uit map",
                Value = MakeVirtualChartTag169(list.Id),
                Display = display,
                SearchText = $"virtueel lijst hitlijst chart week {list.ChartName} {list.Name} {list.ChartWeek} {list.ChartYear}"
            });
        }
    }

    string VirtualReferenceDisplay169(string reference)
    {
        var resolved = ResolveVirtualDatabaseSelection169(reference);
        if (resolved is null) return reference;
        var count = resolved.Songs.Count();
        return $"{resolved.Title} ({count})";
    }
}

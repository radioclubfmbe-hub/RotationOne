using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using VersuzMusicPlanner.Models;
using WpfMessageBox = System.Windows.MessageBox;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    // 1.4.37 – Nummerjingles voor alle lijstworkflows.
    // De match gebeurt BEWUST alleen op de TITEL van het item in de gekozen map.
    // De artiest wordt nooit gebruikt: "Nummer 39" matcht dus ook wanneer de artiest
    // in mAirList bijvoorbeeld "TOPradio", "Versuz" of leeg is.
    static string NormalizeNumberJingleTitle(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var formD = value.Trim().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(formD.Length);
        foreach (var ch in formD)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsLetterOrDigit(ch)) sb.Append(char.ToLowerInvariant(ch));
        }
        return sb.ToString();
    }

    static string[] NumberJingleTitleKeys(int position)
    {
        var n = Math.Max(1, position).ToString(CultureInfo.InvariantCulture);
        // Exact genormaliseerde titels, in voorkeursvolgorde.
        return new[] { $"nummer{n}", $"number{n}", $"nr{n}", $"position{n}", $"positie{n}", n };
    }

    IEnumerable<Song> SongsInRankingFolder(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder)) return Array.Empty<Song>();
        var wanted = folder.Trim();
        if (_databaseFolderIndex.TryGetValue(wanted, out var indexed)) return indexed;

        // Fallback voor oudere projecten waarin alleen de mapnaam opgeslagen was.
        // Splits op de scheidingstekens die Rotation One/mAirList in AllFolders gebruikt;
        // geen simpele substring-match, zodat bv. TOP niet per ongeluk TOPHIT40 matcht.
        return _songs.Where(song => (song.AllFolders ?? "")
            .Split(new[] { ';', '|', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(path => path.Equals(wanted, StringComparison.OrdinalIgnoreCase)
                      || path.EndsWith("/" + wanted, StringComparison.OrdinalIgnoreCase)
                      || path.EndsWith("\\" + wanted, StringComparison.OrdinalIgnoreCase)));
    }

    Song? FindNumberJingle(RankedList list, int position, out string matchInfo)
    {
        matchInfo = "";
        if (list is null || string.IsNullOrWhiteSpace(list.NumberJingleFolder)) return null;

        var keys = NumberJingleTitleKeys(position);
        var candidates = SongsInRankingFolder(list.NumberJingleFolder)
            .Where(x => x.Active)
            .Select(x => new { Song = x, TitleKey = NormalizeNumberJingleTitle(x.Title) })
            .Where(x => !string.IsNullOrWhiteSpace(x.TitleKey))
            .ToList();

        foreach (var key in keys)
        {
            var matches = candidates.Where(x => x.TitleKey == key)
                .OrderBy(x => x.Song.Title.Length)
                .ThenBy(x => x.Song.Title, StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.Song.Id)
                .ToList();
            if (matches.Count == 0) continue;
            matchInfo = matches.Count == 1
                ? $"titel '{matches[0].Song.Title}'"
                : $"titel '{matches[0].Song.Title}' ({matches.Count} gelijke titels; eerste gebruikt)";
            return matches[0].Song;
        }
        return null;
    }

    PlaylistItem? BuildNumberJingleItem(RankedList list, int position, DateTime start, string station, out string message)
    {
        message = "";
        var jingle = FindNumberJingle(list, position, out var matchInfo);
        if (jingle is null)
        {
            if (!string.IsNullOrWhiteSpace(list.NumberJingleFolder))
                message = $"Geen nummerjingle met titel 'Nummer {position}' gevonden in {list.NumberJingleFolder}.";
            return null;
        }

        var family = list.IsWeeklyChart ? list.ChartName : list.Name;
        message = $"#{position}: {jingle.Title} gevonden via {matchInfo}; artiest genegeerd.";
        return new PlaylistItem
        {
            SongId = jingle.Id,
            Start = start,
            Type = "Jingle",
            Artist = jingle.Artist,
            Title = jingle.Title,
            FileName = ResolveSongAudioPath(jingle),
            Category = jingle.Category,
            Station = station,
            Source = $"Hitlijst nummerjingle – {family} #{position}",
            Notes = $"Nummerjingle uit map {list.NumberJingleFolder} • titelmatch-only • artiest genegeerd",
            Duration = jingle.Duration,
            Locked = false,
            IsListItem = true,
            ListName = family,
            ListKey = position,
            ListOrder = position,
            PlanningContext = "ListNumberJingle"
        };
    }

    RankedList? ResolveListForNumberJingle(string listName, DateTime date)
    {
        var family = (listName ?? "").Trim();
        if (string.IsNullOrWhiteSpace(family)) return null;
        return ResolveListEdition(family, date)
            ?? _rankedLists.FirstOrDefault(x => x.Name.Equals(family, StringComparison.OrdinalIgnoreCase));
    }

    bool TryAddNumberJingleBeforeTemplateListPosition(HourBlock hour, string listName, int position, ref DateTime cursor)
    {
        var edition = ResolveListForNumberJingle(listName, cursor.Date);
        if (edition is null || string.IsNullOrWhiteSpace(edition.NumberJingleFolder)) return false;
        var jingle = BuildNumberJingleItem(edition, position, cursor, hour.Station, out var message);
        if (jingle is null)
        {
            if (!string.IsNullOrWhiteSpace(message)) PlanningLogBox.AppendText($"Nummerjingle: {message}\n");
            return false;
        }
        hour.Items.Add(jingle);
        cursor += jingle.Duration;
        PlanningLogBox.AppendText($"Nummerjingle: {message}\n");
        return true;
    }

    void UseSelectedRankingFolderForNumberJingles_Click(object sender, RoutedEventArgs e)
    {
        if (RankingFolderTree?.SelectedItem is not TreeViewItem selected || selected.Tag?.ToString() is not string folder || folder == "*")
        {
            RankingStatusText.Text = "Selecteer eerst links/rechts in de lijstbibliotheek de map met nummerjingles.";
            return;
        }
        ChartJingleFolderEdit.Text = folder;
        if (_activeRankedList is not null)
        {
            _activeRankedList.NumberJingleFolder = folder;
            RankingStatusText.Text = $"Nummerjingle-map ingesteld op {folder}. De match gebeurt alleen op titel (bv. Nummer 39); artiest wordt genegeerd.";
        }
    }

    void SaveNumberJingleFolderForList_Click(object sender, RoutedEventArgs e)
    {
        if (_activeRankedList is null)
        {
            RankingStatusText.Text = "Selecteer eerst een lijst.";
            return;
        }
        _activeRankedList.NumberJingleFolder = ChartJingleFolderEdit.Text.Trim();
        RankingListsList.Items.Refresh();
        RankingStatusText.Text = string.IsNullOrWhiteSpace(_activeRankedList.NumberJingleFolder)
            ? "Nummerjingle-map voor deze lijst gewist."
            : $"Nummerjingle-map voor {_activeRankedList.EditionLabel} opgeslagen: {_activeRankedList.NumberJingleFolder}.";
    }

    void CheckNumberJingles_Click(object sender, RoutedEventArgs e)
    {
        if (_activeRankedList is null)
        {
            RankingStatusText.Text = "Selecteer eerst een lijst.";
            return;
        }
        // Neem de actuele tekst meteen over zodat controleren geen extra opslaan vereist.
        _activeRankedList.NumberJingleFolder = ChartJingleFolderEdit.Text.Trim();
        if (string.IsNullOrWhiteSpace(_activeRankedList.NumberJingleFolder))
        {
            RankingStatusText.Text = "Kies eerst een map met nummerjingles.";
            return;
        }

        var positions = _activeRankedList.Entries.Select(x => x.Key).Where(x => x > 0).Distinct().OrderBy(x => x).ToList();
        var found = new List<int>();
        var missing = new List<int>();
        foreach (var position in positions)
        {
            if (FindNumberJingle(_activeRankedList, position, out _) is not null) found.Add(position);
            else missing.Add(position);
        }
        var missingText = missing.Count == 0 ? "geen" : string.Join(", ", missing.Take(30)) + (missing.Count > 30 ? " …" : "");
        RankingStatusText.Text = $"Nummerjingles gecontroleerd op TITEL in '{_activeRankedList.NumberJingleFolder}': {found.Count}/{positions.Count} gevonden. Ontbrekend: {missingText}. Artiest is niet gebruikt.";
    }
}

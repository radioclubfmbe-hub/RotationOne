using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using VersuzMusicPlanner.Models;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    static DateTime WeeklyChartMonday(RankedList list)
    {
        var year = list.ChartYear > 0 ? list.ChartYear : DateTime.Today.Year;
        var maxWeek = ISOWeek.GetWeeksInYear(year);
        var week = Math.Clamp(list.ChartWeek > 0 ? list.ChartWeek : 1, 1, maxWeek);
        return ISOWeek.ToDateTime(year, week, DayOfWeek.Monday);
    }

    IEnumerable<string> RankingHistoryKeys(RankedListEntry entry)
    {
        // Gebruik meerdere stabiele aliassen. Zo blijft de hitlijsthistoriek werken
        // wanneer een Excel-regel in een latere week nog niet (of opnieuw) gekoppeld is.
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void Add(string prefix, string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            var key = prefix + value.Trim();
            if (seen.Add(key)) { }
        }

        var resolved = ResolveRankingEntrySong(entry, true);
        if (resolved is not null)
            Add("song:", RankingStableSongIdentity(resolved));

        Add("isrc:", RankingIsrcKey(entry.LinkedIsrc));
        Add("spotify:", (entry.LinkedSpotifyId ?? "").Trim().ToLowerInvariant());
        Add("path:", RankingPathKey(entry.LinkedLocalFileName));
        Add("path:", RankingPathKey(entry.LinkedFileName));

        // Exacte artiest+titel-alias uit de lijst zelf en uit de gekoppelde bibliotheek.
        // RankingArtistTitleKey normaliseert leestekens/accents maar gooit remixnamen niet weg.
        Add("at:", RankingArtistTitleKey(entry.Artist, entry.Title));
        Add("at:", RankingArtistTitleKey(entry.LinkedArtist, entry.LinkedTitle));

        return seen;
    }

    Dictionary<string, RankedListEntry> BuildWeeklyChartHistoryIndex(RankedList list)
    {
        var index = new Dictionary<string, RankedListEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in list.Entries)
        {
            foreach (var key in RankingHistoryKeys(entry))
            {
                // Bij een eventueel dubbel item in een oude lijst houden we de eerste positie.
                // De normale hitlijstcontrole blijft dubbels apart melden.
                if (!index.ContainsKey(key)) index[key] = entry;
            }
        }
        return index;
    }

    RankedListEntry? FindWeeklyChartHistoryMatch(RankedListEntry entry, Dictionary<string, RankedListEntry> index)
    {
        foreach (var key in RankingHistoryKeys(entry))
            if (index.TryGetValue(key, out var found)) return found;
        return null;
    }

    void RecalculateWeeklyChartHistory(RankedList? current, bool updateStatus = false)
    {
        if (current is null || !current.IsWeeklyChart) return;

        // Werk de volledige keten van deze lijstfamilie chronologisch bij. Daardoor
        // zijn Weken/Peak ook correct wanneer een gebruiker meteen week 34 opent
        // terwijl week 32/33 ooit als losse Excel-import zijn aangemaakt.
        var currentMonday = WeeklyChartMonday(current);
        var chain = _rankedLists
            .Where(x => x.IsWeeklyChart
                && x.ChartName.Equals(current.ChartName, StringComparison.OrdinalIgnoreCase)
                && WeeklyChartMonday(x) <= currentMonday)
            .OrderBy(WeeklyChartMonday)
            .ToList();

        foreach (var list in chain)
            RecalculateWeeklyChartHistoryCore(list, updateStatus && list.Id == current.Id);
    }

    void RecalculateWeeklyChartHistoryCore(RankedList current, bool updateStatus)
    {
        var currentMonday = WeeklyChartMonday(current);
        var sameFamilyOlder = _rankedLists
            .Where(x => x.IsWeeklyChart
                && x.Id != current.Id
                && x.ChartName.Equals(current.ChartName, StringComparison.OrdinalIgnoreCase)
                && WeeklyChartMonday(x) < currentMonday)
            .OrderByDescending(WeeklyChartMonday)
            .ToList();

        var previousMonday = currentMonday.AddDays(-7);
        var previous = sameFamilyOlder.FirstOrDefault(x => WeeklyChartMonday(x) == previousMonday);
        current.PreviousEditionId = previous?.Id;

        Dictionary<string, RankedListEntry>? previousIndex = previous is null ? null : BuildWeeklyChartHistoryIndex(previous);
        var olderIndexes = sameFamilyOlder
            .Where(x => previous is null || x.Id != previous.Id)
            .Select(x => new { List = x, Index = BuildWeeklyChartHistoryIndex(x) })
            .ToList();

        var countNew = 0;
        var countRe = 0;
        var countExisting = 0;

        foreach (var entry in current.Entries)
        {
            var previousMatch = previousIndex is null ? null : FindWeeklyChartHistoryMatch(entry, previousIndex);
            if (previousMatch is not null)
            {
                entry.PreviousPosition = previousMatch.Key;
                entry.IsReEntry = false;
                entry.WeeksInChart = Math.Max(1, previousMatch.WeeksInChart) + 1;
                var oldPeak = previousMatch.PeakPosition > 0 ? previousMatch.PeakPosition : previousMatch.Key;
                entry.PeakPosition = Math.Min(entry.Key, oldPeak);
                countExisting++;
                continue;
            }

            RankedListEntry? olderMatch = null;
            foreach (var older in olderIndexes)
            {
                olderMatch = FindWeeklyChartHistoryMatch(entry, older.Index);
                if (olderMatch is not null) break;
            }

            entry.PreviousPosition = null;
            if (olderMatch is not null)
            {
                entry.IsReEntry = true;
                entry.WeeksInChart = Math.Max(1, olderMatch.WeeksInChart) + 1;
                var oldPeak = olderMatch.PeakPosition > 0 ? olderMatch.PeakPosition : olderMatch.Key;
                entry.PeakPosition = Math.Min(entry.Key, oldPeak);
                countRe++;
            }
            else
            {
                entry.IsReEntry = false;
                entry.WeeksInChart = 1;
                entry.PeakPosition = entry.Key > 0 ? entry.Key : 0;
                countNew++;
            }
        }

        if (updateStatus && RankingStatusText is not null)
        {
            var previousLabel = previous is null
                ? "geen editie van de vorige week gevonden"
                : $"vergeleken met week {previous.ChartWeek:00}/{previous.ChartYear}";
            RankingStatusText.Text = $"Hitlijsthistoriek herberekend: {countExisting} gebleven • {countNew} NEW • {countRe} RE • {previousLabel}.";
        }
    }

    void RecalculateAllWeeklyChartHistories()
    {
        foreach (var family in _rankedLists.Where(x => x.IsWeeklyChart)
                     .GroupBy(x => x.ChartName, StringComparer.OrdinalIgnoreCase))
            foreach (var list in family.OrderBy(WeeklyChartMonday).ToList())
                RecalculateWeeklyChartHistoryCore(list, false);
    }

    void RecalculateWeeklyChartHistory_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        if (_activeRankedList is null || !_activeRankedList.IsWeeklyChart)
        {
            RankingStatusText.Text = "Selecteer eerst een wekelijkse hitlijst.";
            return;
        }
        RecalculateWeeklyChartHistory(_activeRankedList, true);
        RefreshRankingView();
        RankingEntriesGrid?.Items.Refresh();
    }
}

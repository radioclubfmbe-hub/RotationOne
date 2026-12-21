using System.Collections.ObjectModel;
using VersuzMusicPlanner.Models;

namespace VersuzMusicPlanner.Services;

public sealed class SchedulingResult
{
    public ObservableCollection<PlaylistItem> Items { get; } = new();
    public List<string> Warnings { get; } = new();
}

public static class SchedulingEngine
{
    private sealed class IndexedSong
    {
        public required Song Song { get; init; }
        public required StationSongProfile Profile { get; init; }
        public required HashSet<string> FolderSet { get; init; }
        public DateTime? LatestHistoryPlay { get; init; }
        public DateTime? LatestAnyPlay { get; init; }

        public bool MatchesCategory(string requestedCategory) =>
            Profile.PrimaryCategory.Equals(requestedCategory, StringComparison.OrdinalIgnoreCase) ||
            Song.Category.Equals(requestedCategory, StringComparison.OrdinalIgnoreCase) ||
            FolderSet.Contains(requestedCategory);
    }

    public static SchedulingResult PlanHour(
        DateTime hourStart,
        IEnumerable<Song> sourceSongs,
        IEnumerable<SchedulerRule> rules,
        IEnumerable<PlaylistItem> fixedItems,
        int boundaryMinute,
        string boundaryCommand,
        string station,
        ClockTemplate? clock = null,
        int? seed = null)
    {
        var rng = seed.HasValue ? new Random(seed.Value) : Random.Shared;
        var result = new SchedulingResult();

        var indexedSongs = BuildIndex(sourceSongs, station);
        var enabledRules = rules.Where(x => x.Enabled).ToList();
        var fixedList = fixedItems
            .Where(x => x.Start >= hourStart && x.Start < hourStart.AddHours(1))
            .OrderBy(x => x.Start)
            .ToList();

        var end = hourStart.AddMinutes(Math.Clamp(boundaryMinute, 45, 59));
        var cursor = hourStart;
        var plannedSongs = new List<Song>();
        var plannedIds = new HashSet<long>();
        var categorySlots = clock?.Slots
            .Where(x => x.SlotType.Equals("Categorie", StringComparison.OrdinalIgnoreCase))
            .OrderBy(x => x.Position)
            .ToList() ?? new List<ClockSlot>();
        var slotIndex = 0;

        foreach (var anchor in fixedList.Append(new PlaylistItem { Start = end, Locked = true, Type = "Boundary" }))
        {
            var segmentStartItemCount = result.Items.Count;
            var backtrackedOnce = false;

            while (cursor < anchor.Start.AddSeconds(-20))
            {
                var available = anchor.Start - cursor;
                var requestedCategory = categorySlots.Count == 0
                    ? null
                    : categorySlots[slotIndex % categorySlots.Count].Value;

                var candidate = SelectBest(
                    indexedSongs,
                    plannedSongs,
                    plannedIds,
                    cursor,
                    available,
                    enabledRules,
                    station,
                    requestedCategory,
                    rng,
                    null);

                if (candidate is null)
                {
                    // Bounded 1-step backtracking: if a substantial gap remains and we placed at least
                    // one track in this segment, try swapping the last placed track for an alternative.
                    // If no alternative exists, restore the last track so we never lose a valid placement.
                    if (!backtrackedOnce &&
                        available > TimeSpan.FromSeconds(45) &&
                        result.Items.Count > segmentStartItemCount &&
                        plannedSongs.Count > 0)
                    {
                        backtrackedOnce = true;
                        var lastItem = result.Items[^1];
                        var lastSong = plannedSongs[^1];
                        var prevCursor = cursor;
                        var prevSlotIndex = slotIndex;

                        result.Items.RemoveAt(result.Items.Count - 1);
                        plannedSongs.RemoveAt(plannedSongs.Count - 1);
                        plannedIds.Remove(lastSong.Id);
                        cursor = lastItem.Start;
                        slotIndex = Math.Max(0, slotIndex - 1);

                        var retryCategory = categorySlots.Count == 0
                            ? null
                            : categorySlots[slotIndex % categorySlots.Count].Value;
                        var alternative = SelectBest(
                            indexedSongs,
                            plannedSongs,
                            plannedIds,
                            cursor,
                            anchor.Start - cursor,
                            enabledRules,
                            station,
                            retryCategory,
                            rng,
                            new HashSet<long> { lastSong.Id });

                        if (alternative is not null)
                        {
                            candidate = alternative;
                        }
                        else
                        {
                            result.Items.Add(lastItem);
                            plannedSongs.Add(lastSong);
                            plannedIds.Add(lastSong.Id);
                            cursor = prevCursor;
                            slotIndex = prevSlotIndex;
                        }
                    }

                    if (candidate is null)
                    {
                        if (indexedSongs.Any(x => x.Song.Duration <= available))
                        {
                            result.Warnings.Add($"Geen song voldoet aan alle harde regels rond {cursor:HH:mm:ss}. Maak een regel zachter of vergroot de bibliotheek.");
                        }
                        break;
                    }
                }

                var item = new PlaylistItem
                {
                    Start = cursor,
                    Type = "Muziek",
                    Artist = candidate.Artist,
                    Title = candidate.Title,
                    Category = candidate.Category,
                    Duration = candidate.Duration,
                    Notes = "Automatisch gepland door score-engine",
                    SongId = candidate.Id,
                    Station = station
                };
                result.Items.Add(item);
                plannedSongs.Add(candidate);
                plannedIds.Add(candidate.Id);
                slotIndex++;
                cursor += candidate.Duration;
            }

            if (anchor.Type != "Boundary")
            {
                result.Items.Add(anchor);
                cursor = anchor.Start + anchor.Duration;
            }
        }

        result.Items.Add(new PlaylistItem
        {
            Start = end,
            Type = "Commando",
            Title = boundaryCommand,
            Category = "Uurovergang",
            Duration = TimeSpan.Zero,
            Locked = true,
            Notes = "Forceert overgang naar het volgende uur",
            Station = station
        });

        return result;
    }

    private static List<IndexedSong> BuildIndex(IEnumerable<Song> sourceSongs, string station)
    {
        var list = new List<IndexedSong>();
        foreach (var song in sourceSongs)
        {
            if (!song.Active || song.Duration <= TimeSpan.Zero) continue;
            var profile = song.GetProfile(station);
            if (!profile.Active) continue;

            var folders = new HashSet<string>(
                song.AllFolders.Split(new[] { " | " }, StringSplitOptions.RemoveEmptyEntries),
                StringComparer.OrdinalIgnoreCase);

            DateTime? latestHistory = null;
            DateTime? latestAny = null;
            foreach (var occ in song.Occurrences)
            {
                if (!latestAny.HasValue || occ.When > latestAny.Value)
                    latestAny = occ.When;
                if (occ.Kind == OccurrenceKind.History && (!latestHistory.HasValue || occ.When > latestHistory.Value))
                    latestHistory = occ.When;
            }

            list.Add(new IndexedSong
            {
                Song = song,
                Profile = profile,
                FolderSet = folders,
                LatestHistoryPlay = latestHistory,
                LatestAnyPlay = latestAny
            });
        }
        return list;
    }

    private static Song? SelectBest(
        List<IndexedSong> songs,
        List<Song> planned,
        HashSet<long> plannedIds,
        DateTime cursor,
        TimeSpan available,
        List<SchedulerRule> rules,
        string station,
        string? requestedCategory,
        Random rng,
        HashSet<long>? excludedIds)
    {
        Song? best = null;
        double bestScore = double.NegativeInfinity;
        var hasCategory = !string.IsNullOrWhiteSpace(requestedCategory);

        foreach (var entry in songs)
        {
            var song = entry.Song;
            if (song.Duration > available) continue;
            if (excludedIds is not null && excludedIds.Contains(song.Id)) continue;
            if (!entry.Profile.IsAllowedAt(cursor.Hour)) continue;

            double score = entry.Profile.Priority + 50;
            if (hasCategory)
            {
                score += entry.MatchesCategory(requestedCategory!) ? 120 : -400;
            }

            var rejected = false;
            foreach (var rule in rules)
            {
                if (!Applies(rule, song, station)) continue;
                if (!EvaluateViolation(rule, entry, planned, plannedIds, cursor)) continue;
                if (rule.HardRule) { rejected = true; break; }
                score -= Math.Max(1, rule.Penalty);
            }

            if (rejected) continue;
            score += RotationNeed(song, cursor, entry.Profile);
            score += rng.NextDouble() * 4;
            if (score > bestScore) { bestScore = score; best = song; }
        }

        return best;
    }

    private static bool Applies(SchedulerRule rule, Song song, string station)
    {
        if (rule.Scope == RuleScope.Global) return true;
        if (rule.Scope == RuleScope.Category) return song.Category.Equals(rule.ScopeValue, StringComparison.OrdinalIgnoreCase);
        if (rule.Scope == RuleScope.Station) return station.Equals(rule.ScopeValue, StringComparison.OrdinalIgnoreCase);
        return true;
    }

    private static bool EvaluateViolation(
        SchedulerRule rule,
        IndexedSong entry,
        List<Song> planned,
        HashSet<long> plannedIds,
        DateTime cursor)
    {
        var song = entry.Song;
        return rule.Kind switch
        {
            RuleKind.MinimumArtistSeparation =>
                (entry.LatestHistoryPlay.HasValue && entry.LatestHistoryPlay.Value >= cursor.AddMinutes(-rule.Value)) ||
                planned.TakeLast(Math.Max(1, rule.Value / 4)).Any(x => SameArtist(x.Artist, song.Artist)),
            RuleKind.MinimumTitleSeparation =>
                (entry.LatestAnyPlay.HasValue && entry.LatestAnyPlay.Value >= cursor.AddMinutes(-rule.Value)) ||
                plannedIds.Contains(song.Id),
            RuleKind.MaximumSameCategoryInRow =>
                planned.TakeLast(Math.Max(1, rule.Value)).Count(x => x.Category == song.Category) >= Math.Max(1, rule.Value),
            RuleKind.AvoidSameGenderInRow => planned.LastOrDefault()?.Gender == song.Gender,
            RuleKind.EnergyTarget => Math.Abs(song.Energy - rule.Value) > 2,
            RuleKind.DaypartRestriction => !song.IsAllowedAt(cursor.Hour),
            _ => false
        };
    }

    private static bool SameArtist(string a, string b)
        => ArtistIdentityService.Overlaps(a, b);

    private static double RotationNeed(Song song, DateTime cursor, StationSongProfile profile)
    {
        var last = song.LastPlayed;
        if (!last.HasValue) return 100;
        return Math.Min(100, Math.Max(0, (cursor - last.Value).TotalMinutes / Math.Max(30, profile.TargetRotationMinutes) * 50));
    }
}

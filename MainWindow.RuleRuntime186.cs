using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using VersuzMusicPlanner.Models;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    // 1.4.86 – runtime-dekking voor de regeltypes die in 1.4.85 wel in de catalogus
    // stonden, maar door de audit nog als "niet geïmplementeerd" konden worden gemeld.
    // De bestaande 1.4.85 evaluator blijft leidend voor zijn reeds ondersteunde regels;
    // deze laag vult uitsluitend de ontbrekende catalogusregels aan.
    static readonly HashSet<RuleKind> PlannerRuntimeRuleKinds186 = new()
    {
        RuleKind.MinimumCategorySeparation,
        RuleKind.CrossStationSeparation,
        RuleKind.CategoryRotationTarget,
        RuleKind.CategoryExposureTarget,
        RuleKind.SongRotationTarget,
        RuleKind.HourRotationBalance,
        RuleKind.DayRotationBalance,
        RuleKind.WeekdayRotationBalance,
        RuleKind.EnergyFlow,
        RuleKind.TempoFlow,
        RuleKind.MoodFlow,
        RuleKind.GenderBalance,
        RuleKind.EraBalance,
        RuleKind.GenreBalance,
        RuleKind.WeekdayRestriction,
        RuleKind.ProtectFixedTime,
        RuleKind.BacktimeToNextAnchor,
        RuleKind.HourBoundary,
        RuleKind.RequireFolder,
        RuleKind.ExcludeFolder,
        RuleKind.PreferTargetTurnover,
        RuleKind.PreventAdjacentVersions,
        RuleKind.PacketSeparation,
        RuleKind.AlternateCategoryFallback,
        RuleKind.MaximumSongRest,
        RuleKind.DayOffsetWindow,
        RuleKind.PlayOffsetWindow,
        RuleKind.ShiftRotation,
        RuleKind.HourPositionKick,
        RuleKind.ArtistKeywordSeparation,
        RuleKind.TitleKeywordSeparation,
        RuleKind.AlbumSeparation,
        RuleKind.SoundCodeSegueProtection,
        RuleKind.QuarterHourExposure,
        RuleKind.ShiftExposure,
        RuleKind.RadialSpread,
        RuleKind.OptimumHourExposure,
        RuleKind.OptimumShiftExposure,
        RuleKind.OptimumQuarterHourExposure,
        RuleKind.OptimumSpinConsistency,
        RuleKind.OptimumRadialSpread,
        RuleKind.OptimumRulePerformance,
        RuleKind.LibraryQueryFilter,
        RuleKind.StartDateRestriction,
        RuleKind.EndDateRestriction,
        RuleKind.RequireAttribute,
        RuleKind.ExcludeAttribute,
        RuleKind.AvoidRecentlySkipped,
        RuleKind.VocalProtection
    };

    static bool PlannerRuntimeSupportsRule186(RuleKind kind) => PlannerRuntimeRuleKinds186.Contains(kind);

    static bool IsRuntimeScoreOnlyRule186(RuleKind kind) => kind is
        RuleKind.CategoryRotationTarget or RuleKind.CategoryExposureTarget or RuleKind.SongRotationTarget or
        RuleKind.HourRotationBalance or RuleKind.DayRotationBalance or RuleKind.WeekdayRotationBalance or
        RuleKind.EnergyFlow or RuleKind.TempoFlow or RuleKind.MoodFlow or RuleKind.GenderBalance or
        RuleKind.EraBalance or RuleKind.GenreBalance or RuleKind.PreferTargetTurnover or RuleKind.MaximumSongRest or
        RuleKind.ShiftRotation or RuleKind.QuarterHourExposure or RuleKind.ShiftExposure or RuleKind.RadialSpread or
        RuleKind.OptimumHourExposure or RuleKind.OptimumShiftExposure or RuleKind.OptimumQuarterHourExposure or
        RuleKind.OptimumSpinConsistency or RuleKind.OptimumRadialSpread or RuleKind.OptimumRulePerformance or
        RuleKind.AlternateCategoryFallback or RuleKind.VocalProtection;

    static string DayToken186(DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => "Ma", DayOfWeek.Tuesday => "Di", DayOfWeek.Wednesday => "Wo",
        DayOfWeek.Thursday => "Do", DayOfWeek.Friday => "Vr", DayOfWeek.Saturday => "Za", _ => "Zo"
    };

    static IEnumerable<string> SplitTokens186(string? value) => (value ?? "")
        .Split(new[] { ',', ';', '|', '/' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Where(x => !string.IsNullOrWhiteSpace(x));

    static bool FolderMatches186(Song song, string? target)
    {
        var wanted = (target ?? "").Trim();
        if (string.IsNullOrWhiteSpace(wanted) || wanted.Equals("Alle", StringComparison.OrdinalIgnoreCase)) return false;
        if (song.Category.Equals(wanted, StringComparison.OrdinalIgnoreCase)) return true;
        if (song.AllFolders.Split(" | ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(x => x.Equals(wanted, StringComparison.OrdinalIgnoreCase))) return true;
        if (long.TryParse(wanted, out var folderId))
            return song.FolderIdsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Any(x => long.TryParse(x, out var id) && id == folderId);
        return false;
    }

    static string FolderTarget186(SchedulerRule rule)
    {
        if (!string.IsNullOrWhiteSpace(rule.Qualifier)) return rule.Qualifier.Trim();
        if (!string.IsNullOrWhiteSpace(rule.ScopeValue) && !rule.ScopeValue.Equals("Alle", StringComparison.OrdinalIgnoreCase)) return rule.ScopeValue.Trim();
        return "";
    }

    static int ShiftIndex186(DateTime when) => when.Hour switch
    {
        < 6 => 0,
        < 12 => 1,
        < 18 => 2,
        _ => 3
    };

    static int QuarterIndex186(DateTime when) => Math.Clamp(when.Minute / 15, 0, 3);

    static double ClockDistanceMinutes186(DateTime a, DateTime b)
    {
        var diff = Math.Abs(a.TimeOfDay.TotalMinutes - b.TimeOfDay.TotalMinutes);
        return Math.Min(diff, 1440 - diff);
    }

    static string NormalizeVersionRoot186(string? title)
    {
        var value = (title ?? "").ToLowerInvariant();
        value = Regex.Replace(value, @"\([^)]*(remix|mix|edit|version|radio|extended|acoustic|live|vip|dub)[^)]*\)", " ", RegexOptions.IgnoreCase);
        value = Regex.Replace(value, @"\[[^\]]*(remix|mix|edit|version|radio|extended|acoustic|live|vip|dub)[^\]]*\]", " ", RegexOptions.IgnoreCase);
        value = Regex.Replace(value, @"\b(remix|radio edit|edit|extended mix|extended|original mix|original|version|acoustic|live|vip mix|dub mix|dub)\b", " ", RegexOptions.IgnoreCase);
        value = Regex.Replace(value, @"[^a-z0-9]+", " ");
        return Regex.Replace(value, @"\s+", " ").Trim();
    }

    static HashSet<string> KeywordTokens186(string? value)
    {
        var stop = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "feat", "featuring", "ft", "and", "the", "with", "vs", "versus", "remix", "mix", "edit", "radio", "original", "extended"
        };
        return Regex.Matches((value ?? "").ToLowerInvariant(), @"[a-z0-9]+")
            .Cast<Match>().Select(x => x.Value).Where(x => x.Length >= 3 && !stop.Contains(x)).ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    static bool KeywordOverlap186(string? a, string? b)
    {
        var aa = KeywordTokens186(a);
        if (aa.Count == 0) return false;
        return KeywordTokens186(b).Overlaps(aa);
    }

    DateTime? LatestSongPlay186(Song song, DateTime when, string stationName, IReadOnlyList<PlaylistItem> previous)
    {
        var planned = previous.Where(x => x.SongId == song.Id && x.Start < when).OrderByDescending(x => x.Start).Select(x => (DateTime?)x.Start).FirstOrDefault();
        var history = song.Occurrences.Where(x => x.Kind == OccurrenceKind.History && x.When < when && (stationName == "Alle zenders" || x.Station == stationName))
            .OrderByDescending(x => x.When).Select(x => (DateTime?)x.When).FirstOrDefault();
        var values = new[] { planned, history }.Where(x => x.HasValue).Select(x => x!.Value).OrderByDescending(x => x).ToList();
        return values.Count == 0 ? null : values[0];
    }

    IEnumerable<DateTime> SongTimelineBefore186(Song song, DateTime when, string stationName, IReadOnlyList<PlaylistItem> previous)
    {
        var history = song.Occurrences.Where(x => x.Kind == OccurrenceKind.History && x.When < when && (stationName == "Alle zenders" || x.Station == stationName)).Select(x => x.When);
        var planned = previous.Where(x => x.SongId == song.Id && x.Start < when).Select(x => x.Start);
        return history.Concat(planned).Distinct().OrderBy(x => x);
    }

    PlaylistItem? PreviousMusicItem186(IReadOnlyList<PlaylistItem> previous, DateTime when) => previous
        .Where(x => x.Start < when && x.SongId.HasValue && (x.Type.Equals("Muziek", StringComparison.OrdinalIgnoreCase) || x.Type.Equals("Song", StringComparison.OrdinalIgnoreCase)))
        .OrderByDescending(x => x.Start).FirstOrDefault();

    PlaylistItem? NextFixedAnchor186(HourBlock? currentHour, DateTime when)
    {
        if (currentHour is null) return null;
        return currentHour.Items.Where(x => x.Start > when && (x.Locked || IsHardClockAnchorItem(x)))
            .OrderBy(x => x.Start).FirstOrDefault();
    }

    bool CrossStationConflict186(Song song, DateTime when, string stationName, int minutes, out DateTime conflictWhen, out string conflictStation)
    {
        conflictWhen = default;
        conflictStation = "";
        if (minutes <= 0 || stationName == "Alle zenders") return false;
        var cutoff = when.AddMinutes(-minutes);
        var hist = song.Occurrences.Where(x => x.When < when && x.When > cutoff && !string.IsNullOrWhiteSpace(x.Station) && !x.Station.Equals(stationName, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(x => x.When).FirstOrDefault();
        if (hist is not null)
        {
            conflictWhen = hist.When;
            conflictStation = hist.Station;
            return true;
        }

        var planned = _hours.Concat(_periodPlans.SelectMany(x => x.Value))
            .Where(h => !h.Station.Equals(stationName, StringComparison.OrdinalIgnoreCase))
            .SelectMany(h => h.Items)
            .Where(x => x.SongId == song.Id && x.Start < when && x.Start > cutoff)
            .OrderByDescending(x => x.Start).FirstOrDefault();
        if (planned is null) return false;
        conflictWhen = planned.Start;
        conflictStation = planned.Station;
        return true;
    }

    bool SoundCodeTransitionBlocked186(SchedulerRule rule, Song song, IReadOnlyList<PlaylistItem> previous, DateTime when, out string transition)
    {
        transition = "";
        var priorItem = PreviousMusicItem186(previous, when);
        var prior = priorItem is null ? null : CachedSong(priorItem.SongId);
        if (prior is null || string.IsNullOrWhiteSpace(prior.SoundCode) || string.IsNullOrWhiteSpace(song.SoundCode)) return false;
        var from = prior.SoundCode.Trim();
        var to = song.SoundCode.Trim();
        var spec = (rule.Qualifier ?? "").Trim();
        if (string.IsNullOrWhiteSpace(spec))
        {
            if (!from.Equals(to, StringComparison.OrdinalIgnoreCase)) return false;
            transition = $"{from} → {to}";
            return true;
        }
        foreach (var token in SplitTokens186(spec))
        {
            var parts = token.Split(new[] { '>', ':' }, 2, StringSplitOptions.TrimEntries);
            if (parts.Length == 2 && parts[0].Equals(from, StringComparison.OrdinalIgnoreCase) && parts[1].Equals(to, StringComparison.OrdinalIgnoreCase))
            {
                transition = $"{from} → {to}";
                return true;
            }
            if (parts.Length == 1 && parts[0].Equals(to, StringComparison.OrdinalIgnoreCase) && from.Equals(to, StringComparison.OrdinalIgnoreCase))
            {
                transition = $"{from} → {to}";
                return true;
            }
        }
        return false;
    }

    static bool TryRuleDate186(string? value, out DateTime date)
    {
        var raw = (value ?? "").Trim();
        return DateTime.TryParse(raw, System.Globalization.CultureInfo.CurrentCulture, System.Globalization.DateTimeStyles.AllowWhiteSpaces, out date)
            || DateTime.TryParseExact(raw, new[] { "dd/MM/yyyy", "d/M/yyyy", "yyyy-MM-dd", "yyyyMMdd" }, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out date);
    }

    bool AttributeMatches186(SchedulerRule rule, Song song)
    {
        var wanted = (rule.Qualifier ?? "").Trim();
        if (string.IsNullOrWhiteSpace(wanted)) return false;
        var field = NormalizeMetadataField(rule.MetadataField);
        if (!string.IsNullOrWhiteSpace(field)) return MetadataTextMatches(song, field, wanted);
        var haystack = string.Join(" ", song.Artist, song.Title, song.Category, song.AllFolders, song.Genre, song.Mood, song.Language, song.EffectiveEra, song.Gender, song.SoundCode, song.SpotifyAlbum, song.LastFmTags, song.DiscogsCountry, song.DiscogsLabel, song.DiscogsStyles);
        return haystack.Contains(wanted, StringComparison.OrdinalIgnoreCase);
    }

    bool RecentlySkipped186(Song song, DateTime when, int minutes, out DateTime skippedAt)
    {
        skippedAt = default;
        var cutoff = when.AddMinutes(-Math.Max(0, minutes));
        var hit = song.Occurrences.Where(x => x.When < when && x.When >= cutoff
                && (x.Source.Contains("skip", StringComparison.OrdinalIgnoreCase) || x.Source.Contains("overgeslagen", StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(x => x.When).FirstOrDefault();
        if (hit is null) return false;
        skippedAt = hit.When;
        return true;
    }

    double VocalProtectionMargin186(Song? song, DateTime when, string stationName, HourBlock? hour)
    {
        if (song is null) return 0;
        var rule = ActiveRules(when, song, stationName, hour).Where(x => x.Kind == RuleKind.VocalProtection).OrderByDescending(x => x.HardRule).ThenByDescending(x => x.Value).FirstOrDefault();
        return rule is null ? 0 : Math.Max(0, rule.Value);
    }

    bool LibraryQueryMatches186(Song song, string? query)
    {
        var raw = (query ?? "").Trim();
        if (string.IsNullOrWhiteSpace(raw)) return true;
        var clauses = raw.Split(new[] { ';', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var clause in clauses)
        {
            var m = Regex.Match(clause, @"^\s*([\w ._-]+?)\s*(>=|<=|!=|=|>|<|~)\s*(.*?)\s*$", RegexOptions.IgnoreCase);
            if (!m.Success)
            {
                var haystack = string.Join(" ", song.Artist, song.Title, song.Category, song.AllFolders, song.Genre, song.Mood, song.Language, song.Era, song.SoundCode, song.SpotifyAlbum, song.LastFmTags, song.DiscogsStyles);
                if (!haystack.Contains(clause, StringComparison.OrdinalIgnoreCase)) return false;
                continue;
            }
            var field = m.Groups[1].Value.Trim().ToLowerInvariant();
            var op = m.Groups[2].Value;
            var expected = m.Groups[3].Value.Trim();
            string text = field switch
            {
                "artist" or "artiest" => song.Artist,
                "title" or "titel" => song.Title,
                "category" or "categorie" => song.Category,
                "folder" or "map" => song.AllFolders,
                "genre" => song.CombinedGenres,
                "mood" => song.Mood,
                "era" => song.EffectiveEra,
                "gender" or "stemtype" => song.Gender,
                "language" or "taal" => song.Language,
                "soundcode" => song.SoundCode,
                "album" => song.SpotifyAlbum,
                "country" or "land" => song.DiscogsCountry,
                "label" => song.DiscogsLabel,
                "style" or "stijl" => song.DiscogsStyles,
                "tag" or "tags" => song.LastFmTags,
                _ => ""
            };
            double? number = field switch
            {
                "year" or "jaar" => song.Year,
                "bpm" or "tempo" => song.Bpm,
                "energy" or "energie" => song.Energy,
                "popularity" or "populariteit" => song.PopularityScore,
                "priority" or "prioriteit" => song.Priority,
                "duration" or "duur" => song.Duration.TotalSeconds,
                _ => null
            };
            if (number.HasValue && double.TryParse(expected, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var wanted))
            {
                var ok = op switch
                {
                    ">=" => number.Value >= wanted,
                    "<=" => number.Value <= wanted,
                    ">" => number.Value > wanted,
                    "<" => number.Value < wanted,
                    "!=" => Math.Abs(number.Value - wanted) > 0.0001,
                    _ => Math.Abs(number.Value - wanted) <= 0.0001
                };
                if (!ok) return false;
            }
            else
            {
                var contains = text.Contains(expected, StringComparison.OrdinalIgnoreCase);
                var equals = text.Equals(expected, StringComparison.OrdinalIgnoreCase);
                var ok = op switch
                {
                    "!=" => !contains,
                    "~" => contains,
                    "=" => equals || contains,
                    _ => false
                };
                if (!ok) return false;
            }
        }
        return true;
    }

    bool RuleRuntimeHardViolation186(SchedulerRule rule, Song song, DateTime when, string stationName, HourBlock? currentHour,
        IReadOnlyList<PlaylistItem> previous, out string reason)
    {
        reason = "";
        if (!PlannerRuntimeSupportsRule186(rule.Kind) || IsRuntimeScoreOnlyRule186(rule.Kind)) return false;

        switch (rule.Kind)
        {
            case RuleKind.MinimumCategorySeparation:
                {
                    var last = previous.Where(x => x.Start < when && x.Category.Equals(song.Category, StringComparison.OrdinalIgnoreCase))
                        .OrderByDescending(x => x.Start).FirstOrDefault();
                    if (last is not null && (when - last.Start).TotalMinutes < rule.Value)
                        reason = $"Categorieafstand: {song.Category} vereist {rule.Value} min, werkelijk {(when - last.Start).TotalMinutes:0} min sinds {last.Start:dd/MM HH:mm}.";
                }
                break;
            case RuleKind.CrossStationSeparation:
                if (CrossStationConflict186(song, when, stationName, rule.Value, out var otherWhen, out var otherStation))
                    reason = $"Cross-stationafstand: dezelfde song speelde {otherWhen:dd/MM HH:mm} op {otherStation}; vereist {rule.Value} min tussen stations.";
                break;
            case RuleKind.WeekdayRestriction:
                {
                    var allowed = SplitTokens186(rule.Qualifier).Select(x => x[..Math.Min(2, x.Length)]).ToHashSet(StringComparer.OrdinalIgnoreCase);
                    if (allowed.Count > 0 && !allowed.Contains(DayToken186(when.DayOfWeek)))
                        reason = $"Weekdagbeperking: {DayToken186(when.DayOfWeek)} is niet toegestaan; toegestaan: {string.Join(", ", allowed)}.";
                }
                break;
            case RuleKind.ProtectFixedTime:
                {
                    var anchor = NextFixedAnchor186(currentHour, when);
                    if (anchor is not null && when + song.Duration + TimeSpan.FromSeconds(Math.Max(0, rule.Value)) > anchor.Start)
                        reason = $"Vast tijdstip beschermen: song eindigt om {(when + song.Duration):HH:mm:ss} en zou het vaste item '{anchor.Title}' om {anchor.Start:HH:mm:ss} raken (marge {rule.Value} sec).";
                }
                break;
            case RuleKind.BacktimeToNextAnchor:
                {
                    var anchor = NextFixedAnchor186(currentHour, when);
                    if (anchor is not null)
                    {
                        var gap = (anchor.Start - (when + song.Duration)).TotalSeconds;
                        if (gap < 0 || (rule.Value > 0 && gap > rule.Value))
                            reason = gap < 0
                                ? $"Backtime: song loopt {-gap:0} sec over het volgende anker '{anchor.Title}' ({anchor.Start:HH:mm:ss})."
                                : $"Backtime: na deze song blijft {gap:0} sec over tot '{anchor.Title}', meer dan de ingestelde tolerantie van {rule.Value} sec.";
                    }
                }
                break;
            case RuleKind.HourBoundary:
                {
                    var minute = rule.Value is > 0 and <= 120 ? rule.Value : (currentHour is not null && currentHour.BoundaryMinute > 0 ? currentHour.BoundaryMinute : 60);
                    var boundary = (currentHour?.HourStart ?? when.Date.AddHours(when.Hour)).AddMinutes(minute);
                    if (when + song.Duration > boundary)
                        reason = $"Uurgrens: song zou eindigen om {(when + song.Duration):HH:mm:ss}, na de ingestelde grens {boundary:HH:mm:ss}.";
                }
                break;
            case RuleKind.RequireFolder:
                {
                    var target = FolderTarget186(rule);
                    if (!string.IsNullOrWhiteSpace(target) && !FolderMatches186(song, target))
                        reason = $"Verplichte map: song zit niet in '{target}'.";
                }
                break;
            case RuleKind.ExcludeFolder:
                {
                    var target = FolderTarget186(rule);
                    if (!string.IsNullOrWhiteSpace(target) && FolderMatches186(song, target))
                        reason = $"Uitgesloten map: song zit in '{target}'.";
                }
                break;
            case RuleKind.PreventAdjacentVersions:
                {
                    var priorItem = PreviousMusicItem186(previous, when);
                    var prior = priorItem is null ? null : CachedSong(priorItem.SongId);
                    var root = NormalizeVersionRoot186(song.Title);
                    if (prior is not null && root.Length > 2 && root.Equals(NormalizeVersionRoot186(prior.Title), StringComparison.OrdinalIgnoreCase))
                        reason = $"Geen versies naast elkaar: '{prior.Title}' en '{song.Title}' horen bij dezelfde titel/versiegroep.";
                }
                break;
            case RuleKind.PacketSeparation:
                {
                    var packet = string.IsNullOrWhiteSpace(rule.Qualifier) ? (!string.IsNullOrWhiteSpace(song.ArtistGroup) ? song.ArtistGroup : song.Category) : rule.Qualifier.Trim();
                    bool InPacket(Song s) => s.ArtistGroup.Equals(packet, StringComparison.OrdinalIgnoreCase) || s.Category.Equals(packet, StringComparison.OrdinalIgnoreCase) || FolderMatches186(s, packet);
                    if (InPacket(song))
                    {
                        var last = previous.Where(x => x.Start < when && x.SongId.HasValue).OrderByDescending(x => x.Start)
                            .Select(x => new { Item = x, Song = CachedSong(x.SongId) }).FirstOrDefault(x => x.Song is not null && InPacket(x.Song));
                        if (last is not null && (when - last.Item.Start).TotalMinutes < rule.Value)
                            reason = $"Songpacket-spreiding: packet '{packet}' vereist {rule.Value} min, werkelijk {(when - last.Item.Start).TotalMinutes:0} min.";
                    }
                }
                break;
            case RuleKind.DayOffsetWindow:
                {
                    var prior = SongTimelineBefore186(song, when, stationName, previous).Where(x => x.Date < when.Date).OrderByDescending(x => x).FirstOrDefault();
                    if (prior != default && ClockDistanceMinutes186(prior, when) < Math.Max(0, rule.Value) * 60.0)
                        reason = $"Dag-offsetvenster: vorige dag/tijd {prior:dd/MM HH:mm}; minimaal {rule.Value} uur klokverschuiving vereist (nu {ClockDistanceMinutes186(prior, when) / 60.0:0.0} u).";
                }
                break;
            case RuleKind.PlayOffsetWindow:
                {
                    var last = LatestSongPlay186(song, when, stationName, previous);
                    if (last.HasValue && (when - last.Value).TotalMinutes < rule.Value)
                        reason = $"Play-offsetvenster: slechts {(when - last.Value).TotalMinutes:0} min sinds vorige play; venster is {rule.Value} min.";
                }
                break;
            case RuleKind.HourPositionKick:
                {
                    var tolerance = Math.Max(0, rule.Value);
                    var conflict = SongTimelineBefore186(song, when, stationName, previous).Where(x => x.Date < when.Date)
                        .OrderByDescending(x => x).FirstOrDefault(x => Math.Abs(x.Minute - when.Minute) <= tolerance || Math.Abs(Math.Abs(x.Minute - when.Minute) - 60) <= tolerance);
                    if (conflict != default)
                        reason = $"Uurpositieverschuiving: vorige play stond om xx:{conflict:mm}; nieuwe positie xx:{when:mm} ligt binnen {tolerance} min.";
                }
                break;
            case RuleKind.ArtistKeywordSeparation:
                {
                    var cutoff = when.AddMinutes(-Math.Max(0, rule.Value));
                    var prior = previous.Where(x => x.Start >= cutoff && x.Start < when && KeywordOverlap186(x.Artist, song.Artist)).OrderByDescending(x => x.Start).FirstOrDefault();
                    if (prior is not null) reason = $"Artiest-keyword separation: '{song.Artist}' deelt een artiest/alias-keyword met '{prior.Artist}' binnen {rule.Value} min.";
                }
                break;
            case RuleKind.TitleKeywordSeparation:
                {
                    var cutoff = when.AddMinutes(-Math.Max(0, rule.Value));
                    var prior = previous.Where(x => x.Start >= cutoff && x.Start < when && KeywordOverlap186(x.Title, song.Title)).OrderByDescending(x => x.Start).FirstOrDefault();
                    if (prior is not null) reason = $"Titel-keyword separation: '{song.Title}' deelt een betekenisvol titelwoord met '{prior.Title}' binnen {rule.Value} min.";
                }
                break;
            case RuleKind.AlbumSeparation:
                if (!string.IsNullOrWhiteSpace(song.SpotifyAlbum))
                {
                    var cutoff = when.AddMinutes(-Math.Max(0, rule.Value));
                    var prior = previous.Where(x => x.Start >= cutoff && x.Start < when && x.SongId.HasValue)
                        .Select(x => new { Item = x, Song = CachedSong(x.SongId) })
                        .FirstOrDefault(x => x.Song is not null && !string.IsNullOrWhiteSpace(x.Song.SpotifyAlbum) && x.Song.SpotifyAlbum.Equals(song.SpotifyAlbum, StringComparison.OrdinalIgnoreCase));
                    if (prior is not null) reason = $"Albumseparation: album '{song.SpotifyAlbum}' kwam binnen {rule.Value} min al voor.";
                }
                break;
            case RuleKind.SoundCodeSegueProtection:
                if (SoundCodeTransitionBlocked186(rule, song, previous, when, out var transition))
                    reason = $"Soundcode segue protection: overgang {transition} is uitgesloten.";
                break;
            case RuleKind.StartDateRestriction:
                if (TryRuleDate186(rule.Qualifier, out var startDate) && when.Date < startDate.Date)
                    reason = $"Geldig vanaf datum: pas vanaf {startDate:dd/MM/yyyy}; testmoment is {when:dd/MM/yyyy}.";
                break;
            case RuleKind.EndDateRestriction:
                if (TryRuleDate186(rule.Qualifier, out var endDate) && when.Date > endDate.Date)
                    reason = $"Geldig tot datum: laatste toegestane dag is {endDate:dd/MM/yyyy}; testmoment is {when:dd/MM/yyyy}.";
                break;
            case RuleKind.RequireAttribute:
                if (!AttributeMatches186(rule, song))
                    reason = $"Kenmerk verplicht: '{rule.MetadataField}={rule.Qualifier}' ontbreekt of matcht niet.";
                break;
            case RuleKind.ExcludeAttribute:
                if (AttributeMatches186(rule, song))
                    reason = $"Kenmerk uitsluiten: '{rule.MetadataField}={rule.Qualifier}' is aanwezig.";
                break;
            case RuleKind.AvoidRecentlySkipped:
                if (RecentlySkipped186(song, when, rule.Value, out var skippedAt))
                    reason = $"Recent overgeslagen: song werd {skippedAt:dd/MM HH:mm} als skipped/overgeslagen gemarkeerd; wachttijd {rule.Value} min.";
                break;
            case RuleKind.LibraryQueryFilter:
                if (!LibraryQueryMatches186(song, rule.Qualifier))
                    reason = $"Bibliotheekquery: song voldoet niet aan filter '{rule.Qualifier}'.";
                break;
        }
        return !string.IsNullOrWhiteSpace(reason);
    }

    double RuleRuntimeScoreAdjustment186(SchedulerRule rule, Song song, DateTime when, string stationName, HourBlock? currentHour,
        IReadOnlyList<PlaylistItem> previous)
    {
        if (!PlannerRuntimeSupportsRule186(rule.Kind)) return 0;
        var penalty = Math.Max(1, rule.Penalty);

        // Breekbare varianten van de runtime-harde regels krijgen dezelfde concrete evaluator,
        // maar als strafscore in plaats van een blokkering.
        if (!rule.HardRule && !IsRuntimeScoreOnlyRule186(rule.Kind) && RuleRuntimeHardViolation186(rule, song, when, stationName, currentHour, previous, out _))
            return -penalty;
        if (!IsRuntimeScoreOnlyRule186(rule.Kind)) return 0;

        var lastPlay = LatestSongPlay186(song, when, stationName, previous);
        var rest = lastPlay.HasValue ? Math.Max(0, (when - lastPlay.Value).TotalMinutes) : double.PositiveInfinity;
        var ownTimeline = SongTimelineBefore186(song, when, stationName, previous).ToList();
        var priorMusicItem = PreviousMusicItem186(previous, when);
        var priorSong = priorMusicItem is null ? null : CachedSong(priorMusicItem.SongId);

        double TargetRestScore(double targetMinutes, double weight)
        {
            if (!lastPlay.HasValue) return weight;
            targetMinutes = Math.Max(1, targetMinutes);
            var error = Math.Abs(rest - targetMinutes) / targetMinutes;
            return Math.Clamp((1.0 - error) * weight, -weight, weight);
        }
        double OwnBucketScore(Func<DateTime, int> bucket, int currentBucket, double weight)
        {
            if (ownTimeline.Count == 0) return weight * 0.35;
            var counts = ownTimeline.GroupBy(bucket).ToDictionary(g => g.Key, g => g.Count());
            var current = counts.TryGetValue(currentBucket, out var count) ? count : 0;
            var min = counts.Count == 0 ? 0 : counts.Values.Min();
            return Math.Clamp((min - current + 0.5) * weight * 0.35, -weight, weight);
        }
        double BalanceProjectedShare(Func<Song, string> selector, int targetPercent)
        {
            var value = selector(song)?.Trim() ?? "";
            if (string.IsNullOrWhiteSpace(value)) return -penalty * 0.25;
            var hourStart = when.Date.AddHours(when.Hour);
            var pairs = previous.Where(x => x.Start >= hourStart && x.Start < hourStart.AddHours(1) && x.SongId.HasValue)
                .Select(x => CachedSong(x.SongId)).Where(x => x is not null).Cast<Song>().ToList();
            var beforeTotal = Math.Max(1, pairs.Count);
            var beforeCount = pairs.Count(x => selector(x).Equals(value, StringComparison.OrdinalIgnoreCase));
            var beforeShare = beforeCount * 100.0 / beforeTotal;
            var afterShare = (beforeCount + 1) * 100.0 / (pairs.Count + 1.0);
            var target = targetPercent is > 0 and <= 100 ? targetPercent : 25;
            return Math.Clamp((Math.Abs(beforeShare - target) - Math.Abs(afterShare - target)) / 100.0 * penalty * 4.0, -penalty, penalty);
        }

        switch (rule.Kind)
        {
            case RuleKind.CategoryRotationTarget:
                {
                    var last = previous.Where(x => x.Start < when && x.Category.Equals(song.Category, StringComparison.OrdinalIgnoreCase)).OrderByDescending(x => x.Start).FirstOrDefault();
                    if (last is null) return penalty * 0.6;
                    var categoryRest = (when - last.Start).TotalMinutes;
                    var target = Math.Max(1, rule.Value);
                    return Math.Clamp((1.0 - Math.Abs(categoryRest - target) / target) * penalty, -penalty, penalty);
                }
            case RuleKind.CategoryExposureTarget:
                {
                    var hourStart = when.Date.AddHours(when.Hour);
                    var music = previous.Where(x => x.Start >= hourStart && x.Start < hourStart.AddHours(1) && x.SongId.HasValue).ToList();
                    var same = music.Count(x => x.Category.Equals(song.Category, StringComparison.OrdinalIgnoreCase));
                    var target = rule.Value is > 0 and <= 100 ? rule.Value : 25;
                    var before = music.Count == 0 ? 0 : same * 100.0 / music.Count;
                    var after = (same + 1) * 100.0 / (music.Count + 1.0);
                    return Math.Clamp((Math.Abs(before - target) - Math.Abs(after - target)) / 100.0 * penalty * 4.0, -penalty, penalty);
                }
            case RuleKind.SongRotationTarget:
                return TargetRestScore(Math.Max(1, rule.Value), penalty);
            case RuleKind.HourRotationBalance:
            case RuleKind.OptimumHourExposure:
                return OwnBucketScore(x => x.Hour, when.Hour, Math.Max(penalty, Math.Max(1, rule.Value)));
            case RuleKind.DayRotationBalance:
            case RuleKind.ShiftRotation:
            case RuleKind.ShiftExposure:
            case RuleKind.OptimumShiftExposure:
                return OwnBucketScore(ShiftIndex186, ShiftIndex186(when), Math.Max(penalty, Math.Max(1, rule.Value)));
            case RuleKind.WeekdayRotationBalance:
                return OwnBucketScore(x => (int)x.DayOfWeek, (int)when.DayOfWeek, Math.Max(penalty, Math.Max(1, rule.Value)));
            case RuleKind.QuarterHourExposure:
            case RuleKind.OptimumQuarterHourExposure:
                return OwnBucketScore(QuarterIndex186, QuarterIndex186(when), Math.Max(penalty, Math.Max(1, rule.Value)));
            case RuleKind.EnergyFlow:
                if (priorSong is null) return 0;
                return Math.Clamp((2.0 - Math.Abs(priorSong.Energy - song.Energy)) / 2.0 * penalty, -penalty, penalty);
            case RuleKind.TempoFlow:
                if (priorSong is null || priorSong.Bpm <= 0 || song.Bpm <= 0) return 0;
                return Math.Clamp((1.0 - Math.Abs(priorSong.Bpm - song.Bpm) / 40.0) * penalty, -penalty, penalty);
            case RuleKind.MoodFlow:
                if (priorSong is null || string.IsNullOrWhiteSpace(priorSong.Mood) || string.IsNullOrWhiteSpace(song.Mood)) return 0;
                return priorSong.Mood.Equals(song.Mood, StringComparison.OrdinalIgnoreCase) ? -penalty * 0.35 : penalty * 0.25;
            case RuleKind.GenderBalance:
                return BalanceProjectedShare(x => x.Gender ?? "", rule.Value);
            case RuleKind.EraBalance:
                return BalanceProjectedShare(x => x.EffectiveEra, rule.Value);
            case RuleKind.GenreBalance:
                return BalanceProjectedShare(x => x.Genre ?? "", rule.Value);
            case RuleKind.PreferTargetTurnover:
                {
                    var profile = song.GetProfile(stationName);
                    var target = profile.TargetRotationMinutes > 0 ? profile.TargetRotationMinutes : Math.Max(1, song.TargetRotationMinutes);
                    return TargetRestScore(target, Math.Max(1, rule.Value == 0 ? penalty : rule.Value));
                }
            case RuleKind.MaximumSongRest:
                if (!lastPlay.HasValue) return penalty;
                if (rule.Value <= 0) return 0;
                return rest <= rule.Value ? 0 : Math.Min(penalty * 2.0, (rest - rule.Value) / Math.Max(1, rule.Value) * penalty + penalty * 0.5);
            case RuleKind.RadialSpread:
            case RuleKind.OptimumRadialSpread:
                {
                    if (ownTimeline.Count == 0) return penalty * 0.5;
                    var closest = ownTimeline.Min(x => ClockDistanceMinutes186(x, when));
                    return Math.Clamp((closest / 360.0 - 0.5) * Math.Max(penalty, Math.Max(1, rule.Value)), -penalty, penalty);
                }
            case RuleKind.OptimumSpinConsistency:
                {
                    if (ownTimeline.Count < 2 || !lastPlay.HasValue) return penalty * 0.2;
                    var intervals = ownTimeline.Zip(ownTimeline.Skip(1), (a, b) => (b - a).TotalMinutes).Where(x => x > 0).OrderBy(x => x).ToList();
                    if (intervals.Count == 0) return 0;
                    var median = intervals[intervals.Count / 2];
                    var current = rest;
                    var error = Math.Abs(current - median) / Math.Max(1, median);
                    return Math.Clamp((1.0 - error) * Math.Max(penalty, Math.Max(1, rule.Value)), -penalty, penalty);
                }
            case RuleKind.OptimumRulePerformance:
                {
                    var profile = song.GetProfile(stationName);
                    var target = profile.TargetRotationMinutes > 0 ? profile.TargetRotationMinutes : Math.Max(1, song.TargetRotationMinutes);
                    var rotationFit = lastPlay.HasValue ? 1.0 - Math.Min(1.0, Math.Abs(rest - target) / target) : 1.0;
                    var metadataCompleteness = new[] { song.Genre, song.Mood, song.Language, song.EffectiveEra, song.SoundCode }.Count(x => !string.IsNullOrWhiteSpace(x)) / 5.0;
                    return (rotationFit * 0.7 + metadataCompleteness * 0.3) * Math.Max(1, rule.Value == 0 ? penalty : rule.Value);
                }
            case RuleKind.AlternateCategoryFallback:
                return 0; // Structureel uitgevoerd in BuildCandidatePool186Fallback.
            default:
                return 0;
        }
    }

    IEnumerable<(SchedulerRule Rule, List<Song> Songs)> AlternateCategoryCandidateGroups186(MusicBlockPosition position, DateTime when, string stationName, HourBlock? currentHour)
    {
        var rules = _ruleGroups.SelectMany(g => FlattenRuleGroupWithDepth(g, 0)).Select(x => x.Rule)
            .Where(r => r.Enabled && r.Kind == RuleKind.AlternateCategoryFallback && RuleStationLinkMatches170(r, stationName) && r.AppliesAt(when))
            .OrderByDescending(r => r.Value).ThenBy(r => r.Name).ToList();
        foreach (var rule in rules)
        {
            var target = FolderTarget186(rule);
            if (string.IsNullOrWhiteSpace(target)) continue;
            var songs = CandidateItemsInExactFolder(target)
                .Where(song => string.IsNullOrWhiteSpace(song.ItemType) || song.ItemType.Equals("Muziek", StringComparison.OrdinalIgnoreCase))
                .Where(song => song.Energy >= position.MinEnergy && song.Energy <= position.MaxEnergy)
                .Where(song => song.Duration.TotalSeconds > 0 && song.Duration.TotalSeconds <= position.MaxDurationSeconds)
                .DistinctBy(song => song.Id).ToList();
            if (songs.Count > 0) yield return (rule, songs);
        }
    }
}

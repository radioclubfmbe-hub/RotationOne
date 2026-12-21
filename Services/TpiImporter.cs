using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NAudio.Wave;
using VersuzMusicPlanner.Models;

namespace VersuzMusicPlanner.Services;

public static class TpiImporter
{
    private sealed record RawEntry(
        TimeSpan Time,
        string Kind,
        string Value,
        string Title,
        string Artist,
        string ItemType,
        string Notes);

    // Commercials komen vaak tientallen keren terug in een dag-TPI. De lengte één keer
    // uitlezen is voldoende en voorkomt dat synchroniseren onnodig traag wordt.
    private static readonly ConcurrentDictionary<string, TimeSpan> DurationCache =
        new(StringComparer.OrdinalIgnoreCase);

    public static List<PlaylistItem> Import(string path, DateTime date, List<string>? warnings = null, Func<string, string>? localPathResolver = null)
    {
        var rawEntries = new List<RawEntry>();
        foreach (var raw in File.ReadLines(path))
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            var p = raw.Split('\t');
            if (p.Length < 3 || !TryParseTime(p[0], out var time)) continue;

            var kind = p[2].Trim();
            var value = p.ElementAtOrDefault(3)?.Trim() ?? "";
            var title = p.ElementAtOrDefault(4)?.Trim() ?? "";
            var artist = p.ElementAtOrDefault(5)?.Trim() ?? "";
            var itemType = p.ElementAtOrDefault(6)?.Trim() ?? "";
            var notes = string.Join(" • ", p.Skip(4).Where(x => !string.IsNullOrWhiteSpace(x)));
            rawEntries.Add(new RawEntry(time, kind, value, title, artist, itemType, notes));
        }

        var result = new List<PlaylistItem>();
        DateTime? currentBlockStart = null;
        DateTime currentCursor = date.Date;
        var currentBlockNumber = 0;

        // De volgorde in het TPI-bestand is leidend. Binnen een reclameblok hebben alle F-regels
        // meestal hetzelfde kloktijdstip; de echte spotduur bepaalt dan de sequentiële starttijd.
        foreach (var entry in rawEntries)
        {
            var absolute = date.Date + entry.Time;
            if (entry.Kind.Equals("B", StringComparison.OrdinalIgnoreCase))
            {
                if (!int.TryParse(entry.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out currentBlockNumber)
                    || currentBlockNumber <= 0)
                {
                    currentBlockNumber = Math.Max(1, currentBlockNumber + 1);
                }

                currentBlockStart = absolute;
                currentCursor = absolute;
                continue;
            }

            if (!entry.Kind.Equals("F", StringComparison.OrdinalIgnoreCase)) continue;

            var start = currentBlockStart.HasValue && absolute <= currentCursor.AddSeconds(2)
                ? currentCursor
                : absolute;

            var originalPath = ResolveFilePath(path, entry.Value);
            var durationPath = originalPath;
            if (localPathResolver is not null)
            {
                try
                {
                    durationPath = localPathResolver(originalPath);
                }
                catch (Exception ex)
                {
                    // 1.5.32: one unreachable server audio file may never abort an entire
                    // advertising period import. Keep the canonical TPI path on the item,
                    // record a warning and use the existing safe 30-second duration fallback.
                    warnings?.Add($"TPI audio kon niet via de server worden gecontroleerd: {originalPath} ({ex.GetBaseException().Message}). Origineel pad behouden; tijdelijk 30 sec gebruikt.");
                    durationPath = "";
                }
            }
            var duration = ReadAudioDuration(durationPath, warnings);
            if (duration <= TimeSpan.Zero || duration > TimeSpan.FromMinutes(30))
                duration = TimeSpan.FromSeconds(30);

            var title = NormalizeMetadata(entry.Title);
            // Veel traffic-systemen zetten in de titel alleen "Pub 09u20" of "09u40".
            // Voor Rotation One is de echte spotnaam uit de filename veel bruikbaarder.
            if (string.IsNullOrWhiteSpace(title)
                || Regex.IsMatch(title, @"^(?:Pub\s*)?\d{1,2}u\d{2}$", RegexOptions.IgnoreCase))
                title = string.IsNullOrWhiteSpace(entry.Value)
                    ? $"Commercial {Math.Max(1, currentBlockNumber)}"
                    : Path.GetFileNameWithoutExtension(entry.Value);

            var artist = NormalizeMetadata(entry.Artist);

            result.Add(new PlaylistItem
            {
                Start = start,
                Type = string.IsNullOrWhiteSpace(entry.ItemType) || entry.ItemType == "0"
                    ? "Commercial"
                    : entry.ItemType,
                Artist = artist,
                Title = title,
                Category = "Traffic",
                FileName = originalPath,
                TrafficBlockNumber = Math.Max(1, currentBlockNumber),
                TrafficBlockStart = currentBlockStart ?? absolute,
                TrafficSourceFile = path,
                Duration = duration,
                Locked = true,
                Notes = BuildNotes(entry.Notes, Math.Max(1, currentBlockNumber), currentBlockStart ?? absolute)
            });

            currentCursor = start + duration;
        }

        return result.OrderBy(x => x.Start).ToList();
    }

    private static string BuildNotes(string notes, int block, DateTime slot)
    {
        var prefix = $"TPI blok {block} • TPI slot {slot:HH:mm:ss}";
        return string.IsNullOrWhiteSpace(notes) ? prefix : $"{notes} • {prefix}";
    }

    private static string NormalizeMetadata(string value)
        => string.Equals(value?.Trim(), "0", StringComparison.OrdinalIgnoreCase) ? "" : value?.Trim() ?? "";

    private static string ResolveFilePath(string tpiPath, string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        try
        {
            if (Path.IsPathRooted(value)) return Path.GetFullPath(value);
            var folder = Path.GetDirectoryName(tpiPath) ?? "";
            return Path.GetFullPath(Path.Combine(folder, value));
        }
        catch
        {
            return value;
        }
    }

    private static TimeSpan ReadAudioDuration(string path, List<string>? warnings)
    {
        if (string.IsNullOrWhiteSpace(path)) return TimeSpan.Zero;
        if (DurationCache.TryGetValue(path, out var cached)) return cached;

        if (!File.Exists(path))
        {
            warnings?.Add($"Audiobestand uit TPI niet gevonden: {path}. Tijdelijk 30 sec gebruikt.");
            return TimeSpan.Zero;
        }

        try
        {
            TimeSpan duration;
            var ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext == ".mp3")
            {
                using var reader = new Mp3FileReader(path);
                duration = reader.TotalTime;
            }
            else if (ext == ".wav")
            {
                using var reader = new WaveFileReader(path);
                duration = reader.TotalTime;
            }
            else
            {
                using var reader = new AudioFileReader(path);
                duration = reader.TotalTime;
            }

            if (duration > TimeSpan.Zero && duration < TimeSpan.FromMinutes(30))
            {
                DurationCache[path] = duration;
                return duration;
            }
        }
        catch (Exception ex)
        {
            warnings?.Add($"Duur kon niet gelezen worden voor {Path.GetFileName(path)}: {ex.Message}. Tijdelijk 30 sec gebruikt.");
        }

        return TimeSpan.Zero;
    }

    private static bool TryParseTime(string value, out TimeSpan time)
    {
        value = value.Trim();
        return TimeSpan.TryParse(value, CultureInfo.InvariantCulture, out time)
            || TimeSpan.TryParseExact(value, new[] { @"hh\:mm", @"hh\:mm\:ss", @"h\:mm", @"h\:mm\:ss" }, CultureInfo.InvariantCulture, out time);
    }
}

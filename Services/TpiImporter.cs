using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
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

    private readonly record struct DurationCacheKey(string Path, long LastWriteUtcTicks, long Length);

    private static readonly Regex ClockTitleRegex = new(
        @"^(?:Pub\s*)?\d{1,2}u\d{2}$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // Commercials komen vaak tientallen keren terug in een dag-TPI. De lengte één keer
    // per bestandsversie (pad + tijdstip + grootte) uitlezen voorkomt trage syncs én verouderde cache.
    private static readonly ConcurrentDictionary<DurationCacheKey, TimeSpan> DurationCache = new();

    public static List<PlaylistItem> Import(string path, DateTime date, List<string>? warnings = null, Func<string, string>? localPathResolver = null)
    {
        var rawEntries = new List<RawEntry>();
        foreach (var raw in ReadLinesWithEncodingFallback(path))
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
            string? fallbackReason = null;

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
                    fallbackReason = $"TPI-audio niet bereikbaar via server ({ex.GetBaseException().Message}); tijdelijk 30 sec gebruikt.";
                    warnings?.Add($"TPI audio kon niet via de server worden gecontroleerd: {originalPath} ({ex.GetBaseException().Message}). Origineel pad behouden; tijdelijk 30 sec gebruikt.");
                    durationPath = "";
                }
            }

            var duration = ReadAudioDuration(durationPath, warnings, out var audioReadError);
            if (duration <= TimeSpan.Zero || duration > TimeSpan.FromMinutes(30))
            {
                duration = TimeSpan.FromSeconds(30);
                fallbackReason ??= audioReadError ?? "Audiobestand ontbreekt of duur onleesbaar; tijdelijk 30 sec gebruikt.";
            }

            var title = NormalizeMetadata(entry.Title);
            // Veel traffic-systemen zetten in de titel alleen "Pub 09u20" of "09u40".
            // Voor Rotation One is de echte spotnaam uit de filename veel bruikbaarder.
            if (string.IsNullOrWhiteSpace(title) || ClockTitleRegex.IsMatch(title))
            {
                title = string.IsNullOrWhiteSpace(entry.Value)
                    ? $"Commercial {Math.Max(1, currentBlockNumber)}"
                    : Path.GetFileNameWithoutExtension(entry.Value);
            }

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
                ErrorReason = fallbackReason ?? "",
                Notes = BuildNotes(entry.Notes, Math.Max(1, currentBlockNumber), currentBlockStart ?? absolute)
            });

            currentCursor = start + duration;
        }

        return result.OrderBy(x => x.Start).ToList();
    }

    private static IEnumerable<string> ReadLinesWithEncodingFallback(string path)
    {
        var bytes = File.ReadAllBytes(path);
        string text;
        try
        {
            var utf8Strict = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
            text = utf8Strict.GetString(bytes);
            if (text.Length > 0 && text[0] == '\uFEFF')
                text = text[1..];
        }
        catch (DecoderFallbackException)
        {
            // Oudere Windows traffic-systemen exporteren TPI vaak als ANSI/Latin-1.
            text = Encoding.Latin1.GetString(bytes);
        }

        using var reader = new StringReader(text);
        string? line;
        while ((line = reader.ReadLine()) is not null)
            yield return line;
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
        catch (Exception)
        {
            return value;
        }
    }

    private static TimeSpan ReadAudioDuration(string path, List<string>? warnings, out string? error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(path)) return TimeSpan.Zero;

        var info = new FileInfo(path);
        if (!info.Exists)
        {
            error = $"Audiobestand uit TPI niet gevonden: {Path.GetFileName(path)} (30 sec fallback).";
            warnings?.Add($"Audiobestand uit TPI niet gevonden: {path}. Tijdelijk 30 sec gebruikt.");
            return TimeSpan.Zero;
        }

        var key = new DurationCacheKey(path, info.LastWriteTimeUtc.Ticks, info.Length);
        if (DurationCache.TryGetValue(key, out var cached)) return cached;

        try
        {
            TimeSpan duration;
            var ext = info.Extension.ToLowerInvariant();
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
                DurationCache[key] = duration;
                return duration;
            }
        }
        catch (Exception ex)
        {
            error = $"Duur onleesbaar voor {info.Name}: {ex.Message} (30 sec fallback).";
            warnings?.Add($"Duur kon niet gelezen worden voor {info.Name}: {ex.Message}. Tijdelijk 30 sec gebruikt.");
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

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using VersuzMusicPlanner.Models;

namespace VersuzMusicPlanner.Services;

public sealed class TrafficSyncResult
{
    public List<PlaylistItem> Items { get; } = new();
    public List<string> Files { get; } = new();
    public List<string> Warnings { get; } = new();
}

public static class TrafficSyncService
{
    private static readonly Regex[] DatePatterns =
    {
        new(@"(?<!\d)(?<y>20\d{2})(?<m>0[1-9]|1[0-2])(?<d>0[1-9]|[12]\d|3[01])(?!\d)", RegexOptions.Compiled),
        new(@"(?<!\d)(?<y>20\d{2})[-_.](?<m>0[1-9]|1[0-2])[-_.](?<d>0[1-9]|[12]\d|3[01])(?!\d)", RegexOptions.Compiled),
        new(@"(?<!\d)(?<d>0[1-9]|[12]\d|3[01])[-_.](?<m>0[1-9]|1[0-2])[-_.](?<y>20\d{2})(?!\d)", RegexOptions.Compiled),
        new(@"(?<!\d)(?<d>0[1-9]|[12]\d|3[01])(?<m>0[1-9]|1[0-2])(?<y>20\d{2})(?!\d)", RegexOptions.Compiled)
    };

    public static TrafficSyncResult Sync(DateTime date, string advertFolder, string regionalFolder)
        => SyncPeriod(date.Date, date.Date, advertFolder, regionalFolder);

    public static TrafficSyncResult SyncPeriod(DateTime startDate, DateTime endDate, string advertFolder, string regionalFolder)
    {
        if (endDate < startDate) (startDate, endDate) = (endDate, startDate);
        var result = new TrafficSyncResult();
        ImportFolder(advertFolder, startDate.Date, endDate.Date, "Advert", "", result, null);
        ImportFolder(regionalFolder, startDate.Date, endDate.Date, "Regional playout", "", result, null);
        return result;
    }

    public static TrafficSyncResult SyncAdvertisingPeriod(DateTime startDate, DateTime endDate, string advertFolder, string station, Func<string, string>? localPathResolver = null)
    {
        if (endDate < startDate) (startDate, endDate) = (endDate, startDate);
        var result = new TrafficSyncResult();
        ImportFolder(advertFolder, startDate.Date, endDate.Date, "Advert", station, result, localPathResolver);
        return result;
    }

    public static TrafficSyncResult SyncRegionalPeriod(DateTime startDate, DateTime endDate, string regionalFolder, string station, Func<string, string>? localPathResolver = null)
    {
        if (endDate < startDate) (startDate, endDate) = (endDate, startDate);
        var result = new TrafficSyncResult();
        ImportFolder(regionalFolder, startDate.Date, endDate.Date, "Regional playout", station, result, localPathResolver);
        return result;
    }

    private static void ImportFolder(string folder, DateTime startDate, DateTime endDate, string source, string station, TrafficSyncResult result, Func<string, string>? localPathResolver)
    {
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
        {
            if (!string.IsNullOrWhiteSpace(folder)) result.Warnings.Add($"{source}-TPI-map bestaat niet: {folder}");
            return;
        }

        var datedFiles = Directory.EnumerateFiles(folder, "*.tpi", SearchOption.AllDirectories)
            .Select(f => (File: f, Date: TryGetDateFromFileName(Path.GetFileNameWithoutExtension(f)), ModifiedUtc: File.GetLastWriteTimeUtc(f)))
            .OrderByDescending(x => x.ModifiedUtc)
            .ToList();

        for (var date = startDate; date <= endDate; date = date.AddDays(1))
        {
            var matches = datedFiles
                .Where(x => x.Date?.Date == date.Date)
                .Select(x => x.File)
                .ToList();

            // Een dag-TPI zonder datum in de naam blijft bruikbaar wanneer exact één dag
            // gesynchroniseerd wordt. Voor een periode zijn gedateerde bestanden verplicht.
            if (matches.Count == 0 && startDate == endDate)
                matches = datedFiles.Where(x => x.Date is null).Select(x => x.File).Take(20).ToList();

            if (matches.Count == 0)
            {
                result.Warnings.Add($"Geen {source}-TPI gevonden voor {date:dd/MM/yyyy}.");
                continue;
            }

            // Deduplicatie op (bloknummer, starttijd, bestandsnaam/titel): als er voor dezelfde dag
            // meerdere TPI-exports staan (bijv. v1 en een nieuwere v2), wint de nieuwste zonder dubbels.
            var seenSpots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var file in matches)
            {
                result.Files.Add(file);
                foreach (var item in TpiImporter.Import(file, date, result.Warnings, localPathResolver))
                {
                    var dedupeKey = $"{item.TrafficBlockNumber}|{item.Start:yyyyMMddHHmmss}|{(string.IsNullOrWhiteSpace(item.FileName) ? item.Title : Path.GetFileName(item.FileName))}";
                    if (!seenSpots.Add(dedupeKey))
                        continue;

                    item.Source = source;
                    item.Station = station;
                    item.TrafficSourceFile = file;
                    if (source.StartsWith("Advert", StringComparison.OrdinalIgnoreCase))
                    {
                        item.Type = "Advertising";
                        item.Category = "Advertising";
                    }
                    else
                    {
                        item.Type = "Regional";
                        item.Category = "Regional";
                    }

                    item.Notes = string.IsNullOrWhiteSpace(item.Notes) ? source : item.Notes + " • " + source;
                    result.Items.Add(item);
                }
            }
        }
    }

    private static DateTime? TryGetDateFromFileName(string name)
    {
        foreach (var regex in DatePatterns)
        {
            var match = regex.Match(name);
            if (!match.Success) continue;
            if (int.TryParse(match.Groups["y"].Value, out var y)
                && int.TryParse(match.Groups["m"].Value, out var m)
                && int.TryParse(match.Groups["d"].Value, out var d))
            {
                try { return new DateTime(y, m, d); } catch (ArgumentOutOfRangeException) { }
            }
        }
        return null;
    }
}

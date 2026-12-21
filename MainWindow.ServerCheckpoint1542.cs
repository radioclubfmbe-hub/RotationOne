using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using VersuzMusicPlanner.Models;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    sealed class PlanningCheckpointMeta1542
    {
        public string Format { get; set; } = "RotationOne.PlanningCheckpoint.1";
        public string SnapshotRevision { get; set; } = "";
        public string JobId { get; set; } = "";
        public string Kind { get; set; } = "";
        public int PlaylistVersions { get; set; }
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;
    }

    sealed class BestDayCheckpoint1542
    {
        public string SnapshotRevision { get; set; } = "";
        public string Station { get; set; } = "";
        public DateTime Date { get; set; }
        public int BestVariant { get; set; }
        public double BestScore { get; set; }
        public int HourCount { get; set; }
        public DateTime SavedUtc { get; set; } = DateTime.UtcNow;
    }

    sealed record CheckpointDayResult1542(double BestScore, int BestVariant, int NewlySavedHours, int ResumedHours, bool ReusedCompletedDay);

    static string CheckpointRoot1542(string jobPath) => jobPath + ".checkpoints";

    static string CheckpointStationKey1542(string station)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes((station ?? "").Trim().ToUpperInvariant()));
        return Convert.ToHexString(bytes)[..16];
    }

    static string VariantDayFolder1542(string jobPath, string station, DateTime date, int variant)
        => Path.Combine(CheckpointRoot1542(jobPath), "work", CheckpointStationKey1542(station), date.ToString("yyyyMMdd"), $"v{variant:00}");

    static string BestDayFolder1542(string jobPath, string station, DateTime date)
        => Path.Combine(CheckpointRoot1542(jobPath), "best", CheckpointStationKey1542(station), date.ToString("yyyyMMdd"));

    static string HourCheckpointPath1542(string folder, int hour)
        => Path.Combine(folder, $"{Math.Clamp(hour, 0, 23):00}.hour.json");

    static void PrepareCheckpointRoot1542(string jobPath, ServerPlanningJob1516 job, int variants)
    {
        var root = CheckpointRoot1542(jobPath);
        var metaPath = Path.Combine(root, "meta.json");
        var keep = false;
        try
        {
            if (File.Exists(metaPath))
            {
                var old = JsonSerializer.Deserialize<PlanningCheckpointMeta1542>(File.ReadAllText(metaPath), Json1516());
                keep = old is not null
                    && old.Format == "RotationOne.PlanningCheckpoint.1"
                    && string.Equals(old.SnapshotRevision, job.SnapshotRevision, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(old.JobId, job.Id, StringComparison.OrdinalIgnoreCase)
                    && old.PlaylistVersions == variants;
            }
        }
        catch { keep = false; }

        if (!keep)
        {
            try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch { }
        }
        Directory.CreateDirectory(root);
        var meta = new PlanningCheckpointMeta1542
        {
            SnapshotRevision = job.SnapshotRevision ?? "",
            JobId = job.Id ?? "",
            Kind = job.Kind ?? "",
            PlaylistVersions = variants,
            CreatedUtc = keep ? TryReadCheckpointCreatedUtc1542(metaPath) : DateTime.UtcNow,
            UpdatedUtc = DateTime.UtcNow
        };
        AtomicWriteJson1542(metaPath, meta);
    }

    static DateTime TryReadCheckpointCreatedUtc1542(string metaPath)
    {
        try
        {
            var old = JsonSerializer.Deserialize<PlanningCheckpointMeta1542>(File.ReadAllText(metaPath), Json1516());
            return old?.CreatedUtc ?? DateTime.UtcNow;
        }
        catch { return DateTime.UtcNow; }
    }

    static void AtomicWriteJson1542<T>(string path, T value)
    {
        var folder = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(folder)) Directory.CreateDirectory(folder);
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(value, Json1516()));
        File.Move(temp, path, true);
    }

    void SaveHourCheckpoint1542(string folder, HourBlock hour)
    {
        AtomicWriteJson1542(HourCheckpointPath1542(folder, hour.HourStart.Hour), SavePlannedHour(hour));
    }

    bool TryLoadHourCheckpoint1542(string folder, HourBlock target)
    {
        var path = HourCheckpointPath1542(folder, target.HourStart.Hour);
        if (!File.Exists(path)) return false;
        try
        {
            var saved = JsonSerializer.Deserialize<HourPlanningSave>(File.ReadAllText(path), Json1516());
            if (saved is null || saved.HourStart.Date != target.HourStart.Date || saved.HourStart.Hour != target.HourStart.Hour)
                return false;
            if (!StationNamesEqual(saved.Station, target.Station)) return false;
            var restored = LoadPlannedHour(saved);
            target.Items.Clear();
            foreach (var item in restored.Items) target.Items.Add(Clone(item));
            return true;
        }
        catch { return false; }
    }

    void AppendCheckpointHourToRollingHistory1542(string station, HourBlock hour)
    {
        if (!_periodHistoryByStation.TryGetValue(station, out var list))
            _periodHistoryByStation[station] = list = new List<PlaylistItem>();
        foreach (var item in hour.Items)
            list.Add(Clone(item));
    }

    bool TryRestoreCompletedBestDay1542(string jobPath, ServerPlanningJob1516 job, string station, DateTime date,
        IReadOnlyList<HourBlock> targetHours, out double score, out int variant)
    {
        score = double.PositiveInfinity;
        variant = 0;
        var folder = BestDayFolder1542(jobPath, station, date);
        var metaPath = Path.Combine(folder, "day.json");
        if (!File.Exists(metaPath)) return false;
        try
        {
            var meta = JsonSerializer.Deserialize<BestDayCheckpoint1542>(File.ReadAllText(metaPath), Json1516());
            if (meta is null
                || !string.Equals(meta.SnapshotRevision, job.SnapshotRevision, StringComparison.OrdinalIgnoreCase)
                || !StationNamesEqual(meta.Station, station)
                || meta.Date.Date != date.Date
                || meta.HourCount != targetHours.Count)
                return false;
            foreach (var hour in targetHours)
                if (!TryLoadHourCheckpoint1542(folder, hour)) return false;
            score = meta.BestScore;
            variant = meta.BestVariant;
            return true;
        }
        catch { return false; }
    }

    void SaveCompletedBestDay1542(string jobPath, ServerPlanningJob1516 job, string station, DateTime date,
        IReadOnlyList<HourBlock> targetHours, int bestVariant, double bestScore)
    {
        var folder = BestDayFolder1542(jobPath, station, date);
        Directory.CreateDirectory(folder);
        foreach (var hour in targetHours) SaveHourCheckpoint1542(folder, hour);
        AtomicWriteJson1542(Path.Combine(folder, "day.json"), new BestDayCheckpoint1542
        {
            SnapshotRevision = job.SnapshotRevision ?? "",
            Station = station,
            Date = date.Date,
            BestVariant = bestVariant,
            BestScore = bestScore,
            HourCount = targetHours.Count,
            SavedUtc = DateTime.UtcNow
        });
    }

    void SaveBestHourSet1542(string jobPath, ServerPlanningJob1516 job, string station, DateTime date,
        IReadOnlyList<HourBlock> targetHours, int bestVariant, double bestScore)
        => SaveCompletedBestDay1542(jobPath, job, station, date, targetHours, bestVariant, bestScore);

    static string PlannerMemory1542()
    {
        try
        {
            using var process = Process.GetCurrentProcess();
            var managed = GC.GetTotalMemory(false) / 1024d / 1024d;
            var privateMb = process.PrivateMemorySize64 / 1024d / 1024d;
            var workingMb = process.WorkingSet64 / 1024d / 1024d;
            return $"managed={managed:0} MB • private={privateMb:0} MB • working={workingMb:0} MB";
        }
        catch { return "memory=n/a"; }
    }

    static void AppendCheckpointLog1542(string jobPath, string text)
    {
        try
        {
            var path = jobPath + ".checkpoint.log";
            File.AppendAllText(path, $"[{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss.fff zzz}] {text}{Environment.NewLine}");
        }
        catch { }
    }

    async Task<CheckpointDayResult1542> PlanServerCheckpointedTargetSet1542Async(
        string jobPath,
        ServerPlanningJob1516 job,
        string station,
        DateTime date,
        IReadOnlyList<HourBlock> targetHours,
        int variants,
        int dayUnitBefore,
        int totalDayUnits,
        CancellationToken token)
    {
        var ordered = targetHours.OrderBy(x => x.HourStart).ToList();
        if (ordered.Count == 0) return new(double.PositiveInfinity, 0, 0, 0, false);

        if (TryRestoreCompletedBestDay1542(jobPath, job, station, date, ordered, out var restoredScore, out var restoredVariant))
        {
            AppendCheckpointLog1542(jobPath, $"RESUME BEST DAY station={station} date={date:yyyy-MM-dd} variant={restoredVariant} score={restoredScore:0.00} hours={ordered.Count} • {PlannerMemory1542()}");
            await WriteWorkerProgress1516(jobPath,
                5 + (int)Math.Round(88.0 * (dayUnitBefore + 1.0) / Math.Max(1, totalDayUnits)),
                $"{station} • {date:dd/MM/yyyy} • volledige dag/range hervat uit {ordered.Count} veilige uurcheckpoints",
                ordered.Count, ordered.Count, 1, 1, ordered.Count, $"{station} {date:dd/MM} {ordered[^1].HourStart:HH}:00");
            return new(restoredScore, restoredVariant, 0, ordered.Count, true);
        }

        var bestScore = double.PositiveInfinity;
        var bestVariant = 1;
        var newlySaved = 0;
        var resumed = 0;
        var totalSteps = Math.Max(1, variants * ordered.Count);
        var completedSteps = 0;
        // 1.5.47: Coming Up-hookaudio beïnvloedt de kandidaatkeuze niet; de placeholder
        // reserveert de timing al. Bij meerdere varianten renderen we die dure audio daarom
        // alleen voor de winnende variant. Uurcheckpoints van werkvarianten blijven veilig
        // hervatbaar en de BEST-map wordt pas na finale hook-render geschreven.
        var deferComingUpHooks1547 = _settings.TurboPlanning && variants > 1;

        for (var variant = 1; variant <= variants; variant++)
        {
            token.ThrowIfCancellationRequested();

            // Heel belangrijk: elke variant start met exact dezelfde historie van eerdere
            // kalenderdagen. De reeds gecheckpointte uren van DEZE variant worden daarna
            // één voor één aan die rolling history toegevoegd. Daardoor blijven songrest,
            // artiestseparatie, SameHourOfDayProtection, SlidingDayOffsetWindow, exposure,
            // positionering en alle andere regels over uur- en daggrenzen heen intact.
            PreparePeriodHistoryCache(date);
            foreach (var hour in ordered) hour.Items.Clear();

            var variantFolder = VariantDayFolder1542(jobPath, station, date, variant);
            Directory.CreateDirectory(variantFolder);

            foreach (var hour in ordered)
            {
                token.ThrowIfCancellationRequested();
                var restored = TryLoadHourCheckpoint1542(variantFolder, hour);
                if (restored)
                {
                    resumed++;
                }
                else
                {
                    PlanHour(hour, false);
                    // 1.5.47: bij één variant blijft de klassieke volledig-zelfstandige
                    // uurcheckpointflow behouden. Bij meerdere Turbo-varianten bewaren we
                    // de placeholderversie en renderen we Coming Up pas één keer op de winnaar.
                    if (!deferComingUpHooks1547)
                    {
                        await PrepareComingUpHooksForPlannedHoursAsync(new[] { hour }, token,
                            $"SERVER {station} {date:dd/MM} • variant {variant}/{variants} • {hour.HourText} • checkpoint");
                        FinalizeComingUpHooksInHour171(hour);
                    }
                    AutoRepairPlanningErrorsInHour190(hour, rebuildImaging: true);
                    SaveHourCheckpoint1542(variantFolder, hour);
                    newlySaved++;
                }

                AppendCheckpointHourToRollingHistory1542(station, hour);
                completedSteps++;
                var dayFraction = completedSteps / (double)totalSteps;
                var overall = 5 + (int)Math.Round(88.0 * (dayUnitBefore + dayFraction) / Math.Max(1, totalDayUnits));
                var last = $"{station} {date:dd/MM} {hour.HourStart:HH}:00 V{variant}";
                // 1.5.47: checkpoint ZELF blijft ieder uur atomic op disk; alleen het
                // aparte progress.json hoeft niet 24× per variant herschreven te worden.
                // Minder kleine file-I/O helpt vooral bij een week op HDD/netwerkvolume.
                if (completedSteps == totalSteps || completedSteps % 4 == 0 || hour == ordered[^1])
                {
                    await WriteWorkerProgress1516(jobPath, overall,
                        $"{station} • {date:dd/MM/yyyy} • variant {variant}/{variants} • {hour.HourText} veilig gecheckpoint • {PlannerMemory1542()}",
                        completedSteps, totalSteps, dayUnitBefore, totalDayUnits, resumed, last);
                }
                AppendCheckpointLog1542(jobPath, $"HOUR {(restored ? "RESUME" : "SAVE")} station={station} date={date:yyyy-MM-dd} hour={hour.HourStart:HH} variant={variant}/{variants} items={hour.Items.Count} • {PlannerMemory1542()}");

                // Alleen de compacte rolling history blijft in RAM. Het zware uur zelf mag
                // uit de zichtbare dag verdwijnen tot we de variant scoren.
                hour.Items.Clear();
                if (completedSteps % 4 == 0) await Dispatcher.Yield(DispatcherPriority.Background);
            }

            // Voor de dagscore laden we uitsluitend de 24 (of gekozen range) kleine
            // uurfragmenten van deze variant terug. Geen tweede volledig .vmp-project.
            PreparePeriodHistoryCache(date);
            foreach (var hour in ordered)
            {
                if (!TryLoadHourCheckpoint1542(variantFolder, hour))
                    throw new InvalidDataException($"Checkpoint ontbreekt voor {station} {date:dd/MM/yyyy} {hour.HourStart:HH}:00 variant {variant}.");
            }
            var score = ScorePlannedDay();
            if (score < bestScore)
            {
                bestScore = score;
                bestVariant = variant;
            }
            AppendCheckpointLog1542(jobPath, $"VARIANT SCORE station={station} date={date:yyyy-MM-dd} variant={variant} score={score:0.00} best={bestScore:0.00} • {PlannerMemory1542()}");
            foreach (var hour in ordered) hour.Items.Clear();
            await Dispatcher.Yield(DispatcherPriority.Background);
        }

        // Alleen de winnende variant komt terug in het dagmodel en in de BEST-map.
        // De volgende kalenderdag gebruikt precies deze uren als planninghistorie.
        PreparePeriodHistoryCache(date);
        var bestFolder = VariantDayFolder1542(jobPath, station, date, bestVariant);
        foreach (var hour in ordered)
        {
            if (!TryLoadHourCheckpoint1542(bestFolder, hour))
                throw new InvalidDataException($"Beste checkpoint ontbreekt voor {station} {date:dd/MM/yyyy} {hour.HourStart:HH}:00.");
        }
        if (deferComingUpHooks1547)
        {
            token.ThrowIfCancellationRequested();
            await WriteWorkerProgress1516(jobPath,
                5 + (int)Math.Round(88.0 * (dayUnitBefore + 0.98) / Math.Max(1, totalDayUnits)),
                $"{station} • {date:dd/MM/yyyy} • beste variant {bestVariant} gekozen • Coming Up-hooks éénmalig finaliseren",
                totalSteps, totalSteps, dayUnitBefore, totalDayUnits, resumed, $"{station} {date:dd/MM} finale hooks");
            await PrepareComingUpHooksForPlannedHoursAsync(ordered, token,
                $"SERVER {station} {date:dd/MM} • beste variant {bestVariant}/{variants} • definitieve coming up");
            foreach (var hour in ordered) FinalizeComingUpHooksInHour171(hour);
            foreach (var hour in ordered) AutoRepairPlanningErrorsInHour190(hour, rebuildImaging: true);
        }
        SaveCompletedBestDay1542(jobPath, job, station, date, ordered, bestVariant, bestScore);
        AppendCheckpointLog1542(jobPath, $"BEST DAY station={station} date={date:yyyy-MM-dd} variant={bestVariant} score={bestScore:0.00} hours={ordered.Count} • {PlannerMemory1542()}");
        return new(bestScore, bestVariant, newlySaved, resumed, false);
    }

    static int CountBestCheckpointHours1542(string jobPath)
    {
        try
        {
            var root = Path.Combine(CheckpointRoot1542(jobPath), "best");
            return Directory.Exists(root) ? Directory.EnumerateFiles(root, "*.hour.json", SearchOption.AllDirectories).Count() : 0;
        }
        catch { return 0; }
    }

    static bool BestCheckpointCoverageComplete1542(string jobPath, int expectedHours)
        => CountBestCheckpointHours1542(jobPath) >= Math.Max(0, expectedHours);
}

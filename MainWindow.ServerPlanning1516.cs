using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using VersuzMusicPlanner.Models;
using VersuzMusicPlanner.Services;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    bool _planningWorkerShutdown1516;
    string _planningHostProjectPath1519 = "";
    DateTime _planningHostProjectWriteUtc1519 = DateTime.MinValue;
    long _planningHostProjectLength1519 = -1;

    internal void PreparePlanningWorkerShutdown1516()
    {
        _planningWorkerShutdown1516 = true;
        PrepareWindowShutdown1530();
        _suppressRemoteRelease1505 = true;
        try { _settings.AutoSaveProjectOnClose = false; } catch { }
    }

    internal async Task<ServerPlanningWorkerResult1516> ExecuteServerPlanningWorker1516Async(string jobPath, bool reuseLoadedProject1519 = false)
    {
        var result = new ServerPlanningWorkerResult1516();
        if (string.IsNullOrWhiteSpace(jobPath) || !File.Exists(jobPath))
            return await WriteWorkerResult1516(jobPath, new ServerPlanningWorkerResult1516 { Success = false, Message = "Planning-jobbestand ontbreekt." });

        ServerPlanningJob1516? job;
        try
        {
            job = JsonSerializer.Deserialize<ServerPlanningJob1516>(await File.ReadAllTextAsync(jobPath), Json1516());
        }
        catch (Exception ex)
        {
            return await WriteWorkerResult1516(jobPath, new ServerPlanningWorkerResult1516 { Success = false, Message = "Planning-job kon niet worden gelezen: " + ex.Message });
        }
        if (job is null) return await WriteWorkerResult1516(jobPath, new ServerPlanningWorkerResult1516 { Success = false, Message = "Lege planning-job." });
        if (string.IsNullOrWhiteSpace(job.ProjectPath) || !File.Exists(job.ProjectPath))
            return await WriteWorkerResult1516(jobPath, new ServerPlanningWorkerResult1516 { Success = false, Message = "Centraal project ontbreekt: " + job.ProjectPath });

        try
        {
            // 1.5.34: de server heeft voor deze job al één immutable projectsnapshot
            // vastgelegd. Ook in de warme host laden we DIE snapshot altijd opnieuw.
            // Daardoor zijn templates/rooster/regels intern consistent zonder dat een
            // wijziging door een andere gebruiker de lopende job opnieuw moet starten.
            var snap = ShortRevision1534(job.SnapshotRevision);
            await WriteWorkerProgress1516(jobPath, 3, $"Planningsnapshot {snap} volledig laden…");
            await LoadProjectFromPath(job.ProjectPath, fastCachedReopen1515: false);
            RememberPlanningHostProject1519(job.ProjectPath);
            // 1.5.35: de online job kan zijn eigen aantal playlistversies kiezen.
            // 0 betekent bewust: gebruik de waarde die in de projectsnapshot staat.
            if (job.PlaylistVersions > 0)
                _settings.PlanningVariants = Math.Clamp(job.PlaylistVersions, 1, 50);
            // 1.5.47: wanneer de server meerdere stations in geïsoleerde processen tegelijk plant,
            // krijgt iedere shard slechts zijn eerlijke deel van de CPU-kernen. Zo gebruiken twee
            // stations niet elk opnieuw alle cores en blijft kandidaat/rule-evaluatie echt sneller.
            if (job.PlannerCpuCoresOverride1547 > 0)
            {
                // 1.5.47: de shard-cap is een MAXIMUM, geen override omhoog. Als het project
                // bewust minder CPU-kernen gebruikt, respecteren parallelle stationworkers dat.
                var projectCpuCap1547 = Math.Clamp(_settings.MaxCpuCores, 1, Math.Max(1, Environment.ProcessorCount));
                var shardCpuCap1547 = Math.Clamp(job.PlannerCpuCoresOverride1547, 1, Math.Max(1, Environment.ProcessorCount));
                _settings.MaxCpuCores = Math.Min(projectCpuCap1547, shardCpuCap1547);
            }
            var jobVariants1535 = Math.Clamp(_settings.PlanningVariants, 1, 50);
            // 1.5.42: uurcheckpoints horen bij exact deze immutable snapshot. Bij een
            // automatische retry met dezelfde snapshot worden reeds voltooide uren hergebruikt;
            // zodra het project/snapshot wijzigt, wordt de oude checkpointset veilig gewist.
            PrepareCheckpointRoot1542(jobPath, job, jobVariants1535);
            await WriteWorkerProgress1516(jobPath, 5, $"Snapshot {snap} actief • {_songs.Count:N0} items • {_hourTemplates.Count:N0} uurtemplates • {_musicBlocks.Count:N0} muziekblokken • {jobVariants1535} playlistversie(s) • uurcheckpointing actief");
            _suppressRemoteRelease1505 = true;
            PrepareTemplateEditorsForPlanning();

            var stations = job.Kind.Equals("MultiStation", StringComparison.OrdinalIgnoreCase) && job.Stations.Count > 0
                ? job.Stations
                : new List<string> { string.IsNullOrWhiteSpace(job.Station) ? CurrentStation : job.Station };
            var plannedHours = 0;
            var plannedDays = 0;
            var totalDays = Math.Max(1, (job.EndDate.Date - job.StartDate.Date).Days + 1);
            var totalUnits = Math.Max(1, stations.Count * totalDays);
            var hoursPerUnit1542 = job.Kind.Equals("Hour", StringComparison.OrdinalIgnoreCase) ? 1
                : job.Kind.Equals("Range", StringComparison.OrdinalIgnoreCase)
                    ? Math.Max(1, Math.Clamp(job.EndHour, 0, 23) - Math.Clamp(job.StartHour, 0, 23) + 1)
                    : 24;
            var expectedCheckpointHours1542 = Math.Max(1, totalUnits * hoursPerUnit1542);
            var unit = 0;

            BeginHighPerformancePlanning193();
            _buildingPeriod = !job.Kind.Equals("Hour", StringComparison.OrdinalIgnoreCase);
            BeginBulkPlanningLog();
            BeginPlanningProgress($"SERVER • {job.Kind} • {job.StartDate:dd/MM/yyyy}");
            try
            {
                foreach (var station in stations)
                {
                    SelectPlanningStation1516(station);
                    for (var date = job.StartDate.Date; date <= job.EndDate.Date; date = date.AddDays(1))
                    {
                        var firstHour = job.Kind.Equals("Hour", StringComparison.OrdinalIgnoreCase) || job.Kind.Equals("Range", StringComparison.OrdinalIgnoreCase)
                            ? Math.Clamp(job.StartHour, 0, 23) : 0;
                        var lastHour = job.Kind.Equals("Hour", StringComparison.OrdinalIgnoreCase)
                            ? firstHour
                            : job.Kind.Equals("Range", StringComparison.OrdinalIgnoreCase) ? Math.Clamp(job.EndHour, firstHour, 23) : 23;

                        PlanningDatePicker.SelectedDate = date;
                        // Uur/range mag NOOIT de 23 andere uren van een reeds geplande dag wissen.
                        // Bouw de actuele uurcontainers (zodat recente template-/roosterwijzigingen gelden)
                        // en neem bestaande items uit de centrale stationcache over. Alleen de geselecteerde
                        // targeturen worden hieronder door PlanHour vervangen.
                        var preserveOutsideTarget = job.Kind.Equals("Hour", StringComparison.OrdinalIgnoreCase)
                                                    || job.Kind.Equals("Range", StringComparison.OrdinalIgnoreCase);
                        LoadWorkerDay1516(date, preserveOutsideTarget);
                        PreparePeriodHistoryCache(date);
                        var targetHours = _hours.Where(x => x.HourStart.Hour >= firstHour && x.HourStart.Hour <= lastHour).OrderBy(x => x.HourStart).ToList();
                        if (preserveOutsideTarget) RefreshSelectedHourAssignments192(targetHours);
                        await PrepareHookCacheForHoursAsync(targetHours, CancellationToken.None, $"SERVER {station} {date:dd/MM}");

                        // 1.5.42: een los uur is klein genoeg om de bestaande variantvergelijking
                        // in RAM te houden. Range/dag/periode/multistation gaat via de nieuwe
                        // uurcheckpoint-engine: ieder afgewerkt uur staat direct veilig op disk,
                        // terwijl de rolling history alle planningregels over uur- en daggrenzen bewaart.
                        if (job.Kind.Equals("Hour", StringComparison.OrdinalIgnoreCase))
                        {
                            List<List<PlaylistItem>>? best = null;
                            var bestScore = double.PositiveInfinity;
                            var bestVariant1542 = 1;
                            var deferHooks = _settings.TurboPlanning && jobVariants1535 > 1;
                            for (var variant = 1; variant <= jobVariants1535; variant++)
                            {
                                foreach (var hour in targetHours) hour.Items.Clear();
                                foreach (var hour in targetHours)
                                {
                                    PlanHour(hour, false);
                                    if (!deferHooks)
                                    {
                                        await PrepareComingUpHooksForPlannedHoursAsync(new[] { hour }, CancellationToken.None, $"SERVER {hour.HourText} • variant {variant}/{jobVariants1535} • coming up");
                                        FinalizeComingUpHooksInHour171(hour);
                                        AutoRepairPlanningErrorsInHour190(hour, rebuildImaging: true);
                                    }
                                }
                                var score = ScorePlannedDay();
                                if (score < bestScore)
                                {
                                    bestScore = score;
                                    bestVariant1542 = variant;
                                    best = SnapshotHourItems192(targetHours);
                                }
                                await Dispatcher.Yield(DispatcherPriority.Background);
                            }
                            if (best is not null) RestoreHourItems192(targetHours, best);
                            if (deferHooks)
                            {
                                await PrepareComingUpHooksForPlannedHoursAsync(targetHours, CancellationToken.None, $"SERVER {station} {date:dd/MM} • definitieve coming up");
                                foreach (var hour in targetHours) FinalizeComingUpHooksInHour171(hour);
                            }
                            foreach (var hour in targetHours) AutoRepairPlanningErrorsInHour190(hour, rebuildImaging: true);
                            SaveBestHourSet1542(jobPath, job, station, date, targetHours, bestVariant1542, bestScore);
                            plannedHours += targetHours.Count;
                            await WriteWorkerProgress1516(jobPath,
                                5 + (int)Math.Round(88.0 * (unit + 1.0) / totalUnits),
                                $"{station} • {date:dd/MM/yyyy} • {targetHours.Count} uur veilig gecheckpoint • beste variant {bestVariant1542}",
                                targetHours.Count, targetHours.Count, unit, totalUnits, 0, $"{station} {date:dd/MM} {targetHours[^1].HourStart:HH}:00");
                        }
                        else
                        {
                            var checkpointResult1542 = await PlanServerCheckpointedTargetSet1542Async(
                                jobPath, job, station, date, targetHours, jobVariants1535, unit, totalUnits, CancellationToken.None);
                            plannedHours += targetHours.Count;
                        }

                        _periodPlans[date] = _hours.Select(CloneHour).ToList();
                        plannedDays++;
                        unit++;
                        var percent = 5 + (int)Math.Round(88.0 * unit / totalUnits);
                        var bestSaved1542 = CountBestCheckpointHours1542(jobPath);
                        await WriteWorkerProgress1516(jobPath, percent,
                            $"{station} • {date:dd/MM/yyyy} • {plannedHours} uur gepland • {bestSaved1542}/{expectedCheckpointHours1542} BEST-checkpoints veilig",
                            bestSaved1542, expectedCheckpointHours1542, unit, totalUnits, 0, $"{station} {date:dd/MM} klaar");
                        await Dispatcher.Yield(DispatcherPriority.Background);
                    }
                    SaveActiveStationPlanningContext();
                }

                // 1.5.42: NIET langer het volledige (vaak honderden MB grote) .vmp-project
                // opnieuw serialiseren op 95–97%. Alle gekozen playlisturen staan als kleine
                // zelfstandige BEST-fragmenten naast de job. RotationOne.Server merge-t alleen
                // die fragmenten in het actuele project. Dit vermijdt de dubbele full-project
                // DOM die de eerdere System.OutOfMemoryException rond 97% kon veroorzaken.
                var checkpointHours1542 = CountBestCheckpointHours1542(jobPath);
                if (!BestCheckpointCoverageComplete1542(jobPath, expectedCheckpointHours1542))
                    throw new InvalidDataException($"Uurcheckpointset is onvolledig: {checkpointHours1542}/{expectedCheckpointHours1542} gekozen uren beschikbaar.");
                await WriteWorkerProgress1516(jobPath, 95,
                    $"Alle {plannedHours} gekozen playlisturen veilig gecheckpoint • server kan fragmentgewijs publiceren",
                    checkpointHours1542, expectedCheckpointHours1542, plannedDays, totalUnits, 0, "BEST checkpointset compleet");
                result = new ServerPlanningWorkerResult1516
                {
                    Success = true,
                    Message = $"Serverplanning klaar • {plannedHours} uur • {plannedDays} dagcontext(en) • {jobVariants1535} playlistversie(s) • uurcheckpoints compleet.",
                    PlannedHours = plannedHours,
                    PlannedDays = plannedDays,
                    CheckpointHours = checkpointHours1542
                };
            }
            finally
            {
                _buildingPeriod = false;
                ClearPeriodHistoryCache();
                try { EndHighPerformancePlanning193(); } catch { }
                try { EndPlanningProgress(); } catch { }
                try { EndBulkPlanningLog(); } catch { }
            }
        }
        catch (Exception ex)
        {
            result = new ServerPlanningWorkerResult1516 { Success = false, Message = ex.Message };
        }

        await WriteWorkerProgress1516(jobPath, result.Success ? 100 : 99, result.Message);
        return await WriteWorkerResult1516(jobPath, result);
    }

    static string ShortRevision1534(string? revision)
    {
        var value = (revision ?? "").Trim();
        return value.Length <= 12 ? value : value[..12];
    }

    internal Task PreparePlanningHost1519Async(string projectPath)
    {
        // 1.5.34: alleen het WPF/plannerproces wordt warm gehouden. Geen live projectdata
        // preloaden: iedere job krijgt zijn eigen immutable snapshot van de server-API.
        _suppressRemoteRelease1505 = true;
        _planningHostProjectPath1519 = "";
        _planningHostProjectWriteUtc1519 = DateTime.MinValue;
        _planningHostProjectLength1519 = -1;
        return Task.CompletedTask;
    }

    bool PlanningHostProjectChanged1519(string projectPath)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(_planningHostProjectPath1519)) return true;
            if (!string.Equals(Path.GetFullPath(_planningHostProjectPath1519), Path.GetFullPath(projectPath), StringComparison.OrdinalIgnoreCase)) return true;
            if (!File.Exists(projectPath)) return true;
            var info = new FileInfo(projectPath);
            return info.Length != _planningHostProjectLength1519 || info.LastWriteTimeUtc != _planningHostProjectWriteUtc1519;
        }
        catch { return true; }
    }

    void RememberPlanningHostProject1519(string projectPath)
    {
        try
        {
            var info = new FileInfo(projectPath);
            _planningHostProjectPath1519 = info.FullName;
            _planningHostProjectLength1519 = info.Exists ? info.Length : -1;
            _planningHostProjectWriteUtc1519 = info.Exists ? info.LastWriteTimeUtc : DateTime.MinValue;
        }
        catch
        {
            _planningHostProjectPath1519 = projectPath ?? "";
            _planningHostProjectLength1519 = -1;
            _planningHostProjectWriteUtc1519 = DateTime.MinValue;
        }
    }

    void LoadWorkerDay1516(DateTime date, bool preserveExistingItems)
    {
        var fresh = BuildHoursForDate(date);
        Dictionary<int, HourBlock> existing = new();
        if (preserveExistingItems && _periodPlans.TryGetValue(date.Date, out var saved))
        {
            existing = saved
                .Where(h => StationNamesEqual(h.Station, CurrentStation))
                .GroupBy(h => h.HourStart.Hour)
                .ToDictionary(g => g.Key, g => g.First());
        }

        _hours.Clear();
        foreach (var hour in fresh)
        {
            if (existing.TryGetValue(hour.HourStart.Hour, out var previous))
                foreach (var item in previous.Items) hour.Items.Add(Clone(item));
            _hours.Add(hour);
        }
    }

    void SelectPlanningStation1516(string station)
    {
        if (string.IsNullOrWhiteSpace(station) || IsGlobalStationName(station)) return;
        var match = StationBox.Items.Cast<object>().FirstOrDefault(x => StationNamesEqual(x?.ToString(), station));
        if (match is not null) StationBox.SelectedItem = match;
    }

    static async Task WriteWorkerProgress1516(string jobPath, int percent, string detail,
        int checkpointHoursSaved = 0, int checkpointHoursTotal = 0, int checkpointDaysCompleted = 0,
        int checkpointDaysTotal = 0, int resumedCheckpointHours = 0, string lastCheckpoint = "")
    {
        try
        {
            var path = jobPath + ".progress.json";
            var temp = path + ".tmp";
            await File.WriteAllTextAsync(temp, JsonSerializer.Serialize(new
            {
                progressPercent = Math.Clamp(percent, 0, 100), detail, utc = DateTime.UtcNow,
                checkpointHoursSaved, checkpointHoursTotal, checkpointDaysCompleted, checkpointDaysTotal,
                resumedCheckpointHours, lastCheckpoint
            }, Json1516()));
            File.Move(temp, path, true);
        }
        catch { }
    }

    static async Task<ServerPlanningWorkerResult1516> WriteWorkerResult1516(string jobPath, ServerPlanningWorkerResult1516 result)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(jobPath))
                await File.WriteAllTextAsync(jobPath + ".result.json", JsonSerializer.Serialize(result, Json1516()));
        }
        catch { }
        return result;
    }

    static JsonSerializerOptions Json1516() => new() { PropertyNameCaseInsensitive = true, WriteIndented = true };
}

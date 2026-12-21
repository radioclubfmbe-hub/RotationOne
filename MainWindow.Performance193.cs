using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime;
using System.Threading;
using VersuzMusicPlanner.Models;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    // 1.4.93 – high-throughput planning session.
    // Uren blijven bewust sequentieel omdat rotatie-/separationregels afhankelijk zijn
    // van eerder geplande uren. Het zware werk BINNEN iedere positie (kandidaten en
    // rule filtering) blijft parallel en krijgt nu herbruikbare caches over varianten heen.
    readonly ConcurrentDictionary<string, IReadOnlyList<Song>> _planningCandidateSourceCache193 = new(StringComparer.OrdinalIgnoreCase);
    readonly ConcurrentDictionary<string, SchedulerRule[]> _planningActiveRuleCache193 = new(StringComparer.OrdinalIgnoreCase);
    readonly ConcurrentDictionary<string, IReadOnlyList<Song>> _planningRandomFolderSourceCache193 = new(StringComparer.OrdinalIgnoreCase);
    List<(SchedulerRule Rule, int Depth)>? _planningFlattenedRulesCache193;
    int _planningPerformanceSessionDepth193;
    bool _planningFastCacheEnabled193;
    GCLatencyMode? _planningPreviousGcMode193;
    ProcessPriorityClass? _planningPreviousPriority193;
    long _planningRuleCacheHits193;
    long _planningRuleCacheMisses193;
    long _planningSourceCacheHits193;
    long _planningSourceCacheMisses193;

    void BeginHighPerformancePlanning193()
    {
        _planningPerformanceSessionDepth193++;
        if (_planningPerformanceSessionDepth193 > 1) return;

        _planningFastCacheEnabled193 = _settings.TurboPlanning;
        _planningCandidateSourceCache193.Clear();
        _planningActiveRuleCache193.Clear();
        _planningRandomFolderSourceCache193.Clear();
        _planningFlattenedRulesCache193 = null;
        Interlocked.Exchange(ref _planningRuleCacheHits193, 0);
        Interlocked.Exchange(ref _planningRuleCacheMisses193, 0);
        Interlocked.Exchange(ref _planningSourceCacheHits193, 0);
        Interlocked.Exchange(ref _planningSourceCacheMisses193, 0);

        if (!_planningFastCacheEnabled193) return;

        // Build the immutable rule tree once. Every candidate evaluation can reuse it.
        _planningFlattenedRulesCache193 = _ruleGroups
            .SelectMany(g => FlattenRuleGroupWithDepth(g, 0))
            .ToList();

        // 1.5.41: planning krijgt voorrang, maar High priority + een agressief groeiende
        // ThreadPool kan Windows onder geheugen-/stackdruk brengen. AboveNormal geeft de
        // planner duidelijke voorrang zonder Kestrel/OS-service threads uit te hongeren.
        try
        {
            _planningPreviousGcMode193 = GCSettings.LatencyMode;
            GCSettings.LatencyMode = GCLatencyMode.Batch;
        }
        catch { }

        try
        {
            using var process = Process.GetCurrentProcess();
            _planningPreviousPriority193 = process.PriorityClass;
            process.PriorityClass = ProcessPriorityClass.AboveNormal;
        }
        catch { }

        try
        {
            var cores = Math.Max(1, Math.Min(_settings.MaxCpuCores, Environment.ProcessorCount));
            ThreadPool.GetMinThreads(out var worker, out var io);
            // Voldoende parallelisme voor candidate/rule filtering, maar geen honderden
            // vooraf gereserveerde thread-stacks op grote servers.
            var desiredWorkers = Math.Min(64, Math.Max(8, cores * 2));
            var desiredIo = Math.Min(32, Math.Max(4, cores));
            ThreadPool.SetMinThreads(Math.Max(worker, desiredWorkers), Math.Max(io, desiredIo));
        }
        catch { }
    }

    string EndHighPerformancePlanning193()
    {
        if (_planningPerformanceSessionDepth193 <= 0) return "";
        _planningPerformanceSessionDepth193--;
        if (_planningPerformanceSessionDepth193 > 0) return "";

        if (_planningFastCacheEnabled193)
        {
            try
            {
                if (_planningPreviousGcMode193.HasValue)
                    GCSettings.LatencyMode = _planningPreviousGcMode193.Value;
            }
            catch { }

            try
            {
                if (_planningPreviousPriority193.HasValue)
                {
                    using var process = Process.GetCurrentProcess();
                    process.PriorityClass = _planningPreviousPriority193.Value;
                }
            }
            catch { }
        }

        var ruleHits = Interlocked.Read(ref _planningRuleCacheHits193);
        var ruleMisses = Interlocked.Read(ref _planningRuleCacheMisses193);
        var sourceHits = Interlocked.Read(ref _planningSourceCacheHits193);
        var sourceMisses = Interlocked.Read(ref _planningSourceCacheMisses193);
        var summary = _planningFastCacheEnabled193
            ? $"Turbo-cache: rules {ruleHits:N0} hits/{ruleMisses:N0} nieuw • bronnen {sourceHits:N0} hits/{sourceMisses:N0} nieuw"
            : "";

        _planningCandidateSourceCache193.Clear();
        _planningActiveRuleCache193.Clear();
        _planningRandomFolderSourceCache193.Clear();
        _planningFlattenedRulesCache193 = null;
        _planningFastCacheEnabled193 = false;
        _planningPreviousGcMode193 = null;
        _planningPreviousPriority193 = null;
        return summary;
    }

    IReadOnlyList<(SchedulerRule Rule, int Depth)> PlanningFlattenedRules193()
    {
        if (!_planningFastCacheEnabled193)
            return _ruleGroups.SelectMany(g => FlattenRuleGroupWithDepth(g, 0)).ToList();
        return _planningFlattenedRulesCache193 ??= _ruleGroups.SelectMany(g => FlattenRuleGroupWithDepth(g, 0)).ToList();
    }

    SchedulerRule[] PlanningActiveRules193(
        DateTime when,
        Song song,
        string stationName,
        HourBlock? currentHour,
        IReadOnlyList<(SchedulerRule Rule, int Depth)> flattenedRules)
    {
        if (!_planningFastCacheEnabled193)
            return ActiveRules(when, song, stationName, currentHour, flattenedRules).ToArray();

        // SchedulerRule.AppliesAt is hour based. Scope matching depends on station,
        // program/music block and song metadata; none of these changes during a run.
        var key = string.Join("|",
            stationName ?? "",
            currentHour?.TemplateName ?? "",
            currentHour?.MusicTemplateName ?? "",
            (int)when.DayOfWeek,
            when.Hour,
            song.Id);

        if (_planningActiveRuleCache193.TryGetValue(key, out var cached))
        {
            Interlocked.Increment(ref _planningRuleCacheHits193);
            return cached;
        }

        var built = ActiveRules(when, song, stationName, currentHour, flattenedRules).ToArray();
        _planningActiveRuleCache193[key] = built;
        Interlocked.Increment(ref _planningRuleCacheMisses193);
        return built;
    }

    IReadOnlyList<Song> PlanningCandidateSongs193(MusicBlockPosition position, DateTime when)
    {
        if (!_planningFastCacheEnabled193)
            return CandidateSongs(position, when).ToList();

        var key = string.Join("|",
            position.FolderId?.ToString() ?? "",
            position.IncludeFolders?.Trim() ?? "",
            position.MinEnergy,
            position.MaxEnergy,
            position.MaxDurationSeconds);

        if (_planningCandidateSourceCache193.TryGetValue(key, out var cached))
        {
            Interlocked.Increment(ref _planningSourceCacheHits193);
            return cached;
        }

        var built = CandidateSongs(position, when).ToList();
        _planningCandidateSourceCache193[key] = built;
        Interlocked.Increment(ref _planningSourceCacheMisses193);
        return built;
    }

    IReadOnlyList<Song> PlanningRandomFolderSongs193(string folderPath)
    {
        if (!_planningFastCacheEnabled193)
            return CandidateItemsInExactFolder(folderPath).ToList();

        var key = (folderPath ?? "").Trim();
        if (_planningRandomFolderSourceCache193.TryGetValue(key, out var cached))
        {
            Interlocked.Increment(ref _planningSourceCacheHits193);
            return cached;
        }

        var built = CandidateItemsInExactFolder(folderPath).ToList();
        _planningRandomFolderSourceCache193[key] = built;
        Interlocked.Increment(ref _planningSourceCacheMisses193);
        return built;
    }

    static string FormatPlanningElapsed193(TimeSpan elapsed)
    {
        if (elapsed.TotalHours >= 1)
            return $"{(int)elapsed.TotalHours:00}:{elapsed.Minutes:00}:{elapsed.Seconds:00}";
        return $"{(int)elapsed.TotalMinutes:00}:{elapsed.Seconds:00}";
    }

    int PlanningUiYieldInterval193()
    {
        if (!_settings.TurboPlanning) return 1;
        var cores = Math.Max(1, Math.Min(_settings.MaxCpuCores, Environment.ProcessorCount));
        // Fewer Dispatcher context switches while still repainting every few hours.
        return Math.Clamp(cores / 2, 2, 6);
    }
}

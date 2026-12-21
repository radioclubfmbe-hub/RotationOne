using System;
using System.Collections.Generic;
using System.Linq;
using VersuzMusicPlanner.Models;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    // 1.4.89 – één laatste, exhaustieve veiligheidslaag. De normale BuildCandidatePool
    // blijft de snelle hoofdroute. Als die onverwacht geen kandidaat oplevert, scannen we
    // de echte bron + ingestelde fallbackbronnen opnieuw met exact dezelfde hard-rule
    // evaluator. Een lege positie mag pas ontstaan als werkelijk geen geldige song bestaat.
    List<Song> ExhaustiveValidCandidates189(MusicBlockPosition position, DateTime when, string stationName, HourBlock hour, DateTime? endLimit = null)
    {
        var previous = PlannedItemsBefore(when, stationName, hour).ToList();
        var previousMusic = PreviousMusicSongs(previous);
        var fastSnapshot = BuildPlanningFastSnapshot(previous, previousMusic, when);
        var flattenedRules = PlanningFlattenedRules193();
        var planningContext = NextMusicPlanningContext(hour);

        List<Song> EvaluateSource189(IEnumerable<Song> source)
        {
            var valid = new List<(Song Song, double Score)>();
            foreach (var song in source.DistinctBy(x => x.Id))
            {
                if (endLimit.HasValue && when + song.Duration > endLimit.Value) continue;
                var activeRules = PlanningActiveRules193(when, song, stationName, hour, flattenedRules);
                if (!PassesHardRules(song, when, stationName, hour, previous, previousMusic, fastSnapshot, activeRules)) continue;
                valid.Add((song, ScoreSong(song, when, stationName, hour, previous, position, planningContext, previousMusic, fastSnapshot, activeRules)));
            }
            return valid.OrderByDescending(x => x.Score).Select(x => x.Song).ToList();
        }

        // De primaire templatebron blijft altijd voorrang houden. Een fallbackcategorie
        // komt pas aan bod als de primaire bron werkelijk geen geldige song heeft.
        var primary = EvaluateSource189(PlanningCandidateSongs193(position, when));
        if (primary.Count > 0) return primary;

        foreach (var fallback in AlternateCategoryCandidateGroups186(position, when, stationName, hour))
        {
            var validFallback = EvaluateSource189(fallback.Songs);
            if (validFallback.Count == 0) continue;
            AppendPlanningLog($"AUTO-RESCUE FALLBACK: {when:dd/MM HH:mm:ss} • {stationName} • positie {position.Order} • alternatief '{FolderTarget186(fallback.Rule)}'.\n");
            return validFallback;
        }

        return new List<Song>();
    }

    Song? SelectValidatedCandidate189(IReadOnlyList<Song> candidates, DateTime when, string stationName, HourBlock hour, DateTime? endLimit = null)
    {
        if (candidates.Count == 0) return null;

        // Respecteer de bestaande variantkeuze als voorkeurskandidaat, maar probeer daarna
        // automatisch alle andere kandidaten. Zo kan één late blokkering nooit een lege
        // positie veroorzaken terwijl kandidaat 2/3/4 wel geldig is.
        var preferred = SelectBestCandidate(candidates, when, stationName, hour);
        var ordered = new List<Song>();
        if (preferred is not null) ordered.Add(preferred);
        ordered.AddRange(candidates.Where(x => preferred is null || x.Id != preferred.Id));

        foreach (var song in ordered)
        {
            if (endLimit.HasValue && when + song.Duration > endLimit.Value) continue;
            if (!PassesHardRules(song, when, stationName, hour))
            {
                AppendPlanningLog($"KANDIDAAT OVERGESLAGEN: {when:dd/MM HH:mm:ss} • {stationName} • {song.Artist} – {song.Title} faalde bij finale revalidatie; volgende kandidaat wordt geprobeerd.\n");
                continue;
            }
            return song;
        }
        return null;
    }

    Song? FindBestCandidateWithRescue189(MusicBlockPosition position, DateTime when, string stationName, HourBlock hour, DateTime? endLimit = null)
    {
        // 1.4.91: BuildCandidatePool bevat uitsluitend finale hard-rule-geldige kandidaten.
        // Zodra die pool niet leeg is, MOET er dus een song geplaatst worden. Score (ook negatief)
        // bepaalt alleen de rangorde en is nooit een afwijsgrens.
        var normal = BuildCandidatePool(position, when, stationName, hour)
            .Where(song => !endLimit.HasValue || when + song.Duration <= endLimit.Value)
            .ToList();
        if (normal.Count > 0) return SelectBestCandidate(normal, when, stationName, hour) ?? normal[0];

        var rescue = ExhaustiveValidCandidates189(position, when, stationName, hour, endLimit);
        if (rescue.Count == 0) return null;

        var rescued = SelectBestCandidate(rescue, when, stationName, hour) ?? rescue[0];
        AppendPlanningLog($"AUTO-RESCUE: {when:dd/MM HH:mm:ss} • {stationName} • positie {position.Order} • normale selectie leverde niets op, maar geldige kandidaat '{rescued.Artist} – {rescued.Title}' werd alsnog geplaatst.\n");
        return rescued;
    }
}

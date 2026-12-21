using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using VersuzMusicPlanner.Models;
using VersuzMusicPlanner.Services;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    const string ComingUpDefaultTarget171 = "Eerste song na volgende reclame";

    static bool IsComingUpHookPlaceholder171(PlaylistItem item)
        => item.PlanningContext.Equals("ComingUpHookPlaceholder", StringComparison.OrdinalIgnoreCase)
           || item.Source.StartsWith("Coming up hook – wacht op doel", StringComparison.OrdinalIgnoreCase);

    static string NormalizeComingUpTarget171(string? value)
    {
        var text = (value ?? "").Trim();
        if (text.Contains("3e", StringComparison.OrdinalIgnoreCase) || text.Contains("3de", StringComparison.OrdinalIgnoreCase))
            return "3e muzieksong vooruit";
        if (text.Contains("2e", StringComparison.OrdinalIgnoreCase) || text.Contains("2de", StringComparison.OrdinalIgnoreCase))
            return "2e muzieksong vooruit";
        if (text.Contains("volgende muzieksong", StringComparison.OrdinalIgnoreCase)
            && !text.Contains("reclame", StringComparison.OrdinalIgnoreCase)
            && !text.Contains("pub", StringComparison.OrdinalIgnoreCase))
            return "Volgende muzieksong";
        if (text.Contains("reclame", StringComparison.OrdinalIgnoreCase)
            || text.Contains("pub", StringComparison.OrdinalIgnoreCase)
            || text.Contains("advert", StringComparison.OrdinalIgnoreCase))
            return ComingUpDefaultTarget171;
        return string.IsNullOrWhiteSpace(text) ? ComingUpDefaultTarget171 : text;
    }

    void AddComingUpHookTemplateElement(HourBlock hour, HourTemplateElement element, ref DateTime cursor)
    {
        var target = NormalizeComingUpTarget171(string.IsNullOrWhiteSpace(element.ComingUpTarget) ? element.Reference : element.ComingUpTarget);
        var maxSeconds = Math.Clamp(element.ComingUpMaxSeconds <= 0 ? 8 : element.ComingUpMaxSeconds, 1, 10);
        element.ComingUpTarget = target;
        element.Reference = target;
        element.ComingUpMaxSeconds = maxSeconds;

        // Reserveer de volledige maximale hookduur. Daardoor kan de rest van het uur al veilig
        // worden gepland voordat bekend is welke toekomstige song uiteindelijk wordt geteased.
        hour.Items.Add(new PlaylistItem
        {
            Start = cursor,
            Type = "Coming up hook",
            Artist = "Rotation One",
            Title = $"Coming up • {target}",
            Category = "Coming up hook",
            Station = hour.Station,
            Source = "Coming up hook – wacht op doel",
            Duration = TimeSpan.FromSeconds(maxSeconds),
            Locked = true,
            PlanningContext = "ComingUpHookPlaceholder",
            Notes = $"ComingUpTarget={target} • ComingUpMax={maxSeconds}"
        });
        cursor = cursor.AddSeconds(maxSeconds);
    }

    static bool IsComingUpMusicItem171(PlaylistItem item)
        => !item.IsPlanningError
           && item.SongId.HasValue
           && (item.Type.Equals("Muziek", StringComparison.OrdinalIgnoreCase)
               || item.Type.Equals("Music", StringComparison.OrdinalIgnoreCase));

    PlaylistItem? ResolveComingUpTargetItem171(HourBlock hour, PlaylistItem placeholder)
    {
        var ordered = hour.Items.OrderBy(x => x.Start).ThenBy(x => hour.Items.IndexOf(x)).ToList();
        var index = ordered.IndexOf(placeholder);
        if (index < 0) return null;

        var targetMode = NormalizeComingUpTarget171(ReadComingUpTargetFromPlaceholder171(placeholder));
        var startIndex = index + 1;
        var wantedMusicIndex = 1;

        if (targetMode.Equals(ComingUpDefaultTarget171, StringComparison.OrdinalIgnoreCase))
        {
            var advertisingIndex = -1;
            for (var i = startIndex; i < ordered.Count; i++)
            {
                if (IsAdvertisingPositionItem(ordered[i]))
                {
                    advertisingIndex = i;
                    break;
                }
            }
            if (advertisingIndex < 0) return null;
            startIndex = advertisingIndex + 1;
        }
        else if (targetMode.StartsWith("2e", StringComparison.OrdinalIgnoreCase)) wantedMusicIndex = 2;
        else if (targetMode.StartsWith("3e", StringComparison.OrdinalIgnoreCase)) wantedMusicIndex = 3;

        var seen = 0;
        for (var i = startIndex; i < ordered.Count; i++)
        {
            var candidate = ordered[i];
            if (!IsComingUpMusicItem171(candidate)) continue;
            seen++;
            if (seen == wantedMusicIndex) return candidate;
        }
        return null;
    }

    static string ReadComingUpTargetFromPlaceholder171(PlaylistItem placeholder)
    {
        const string token = "ComingUpTarget=";
        var notes = placeholder.Notes ?? "";
        var start = notes.IndexOf(token, StringComparison.OrdinalIgnoreCase);
        if (start >= 0)
        {
            start += token.Length;
            var end = notes.IndexOf('•', start);
            return (end >= 0 ? notes[start..end] : notes[start..]).Trim();
        }
        return placeholder.Title.Replace("Coming up •", "", StringComparison.OrdinalIgnoreCase).Trim();
    }

    static double ReadComingUpMaxSeconds171(PlaylistItem placeholder)
    {
        const string token = "ComingUpMax=";
        var notes = placeholder.Notes ?? "";
        var start = notes.IndexOf(token, StringComparison.OrdinalIgnoreCase);
        if (start >= 0)
        {
            start += token.Length;
            var end = notes.IndexOf('•', start);
            var raw = (end >= 0 ? notes[start..end] : notes[start..]).Trim();
            if (double.TryParse(raw.Replace(',', '.'), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var value))
                return Math.Clamp(value, 1, 10);
        }
        return Math.Clamp(placeholder.Duration.TotalSeconds > 0 ? placeholder.Duration.TotalSeconds : 8, 1, 10);
    }

    Song? ResolveComingUpSong171(HourBlock hour, PlaylistItem placeholder)
    {
        var targetItem = ResolveComingUpTargetItem171(hour, placeholder);
        if (targetItem?.SongId is not long songId) return null;
        return _songs.FirstOrDefault(x => x.Id == songId);
    }

    async Task<int> PrepareComingUpHooksForPlannedHoursAsync(IEnumerable<HourBlock> hours, CancellationToken cancellationToken, string label)
    {
        var requirements = new List<(Song Song, double MaxSeconds, string Context)>();
        foreach (var hour in hours)
        {
            foreach (var placeholder in hour.Items.Where(IsComingUpHookPlaceholder171).ToList())
            {
                var song = ResolveComingUpSong171(hour, placeholder);
                if (song is null) continue;
                var max = ReadComingUpMaxSeconds171(placeholder);
                requirements.Add((song, max, $"{hour.HourStart:dd/MM HH:mm} • Coming up • {ReadComingUpTargetFromPlaceholder171(placeholder)}"));
            }
        }
        if (requirements.Count == 0) return 0;
        return await PrepareHookCacheAsync(requirements
            .GroupBy(x => $"{x.Song.Id}|{x.MaxSeconds:0.###}", StringComparer.OrdinalIgnoreCase)
            .Select(x => x.First()), cancellationToken, label);
    }

    void FinalizeComingUpHooksInHour171(HourBlock hour)
    {
        var placeholders = hour.Items.Where(IsComingUpHookPlaceholder171).OrderBy(x => x.Start).ToList();
        foreach (var placeholder in placeholders)
        {
            var targetItem = ResolveComingUpTargetItem171(hour, placeholder);
            var song = targetItem?.SongId is long songId ? _songs.FirstOrDefault(x => x.Id == songId) : null;
            if (song is null)
            {
                placeholder.Type = "FOUT";
                placeholder.Title = $"Coming up hook: geen doel voor '{ReadComingUpTargetFromPlaceholder171(placeholder)}'";
                placeholder.Category = "Coming up hook";
                placeholder.Source = "Coming up hook – doel ontbreekt";
                placeholder.IsPlanningError = true;
                placeholder.ErrorReason = "In de definitieve playlist is geen passende toekomstige muzieksong gevonden.";
                placeholder.ErrorLocation = $"{hour.HourStart:dd/MM/yyyy HH:00} • {ReadComingUpTargetFromPlaceholder171(placeholder)}";
                placeholder.Duration = TimeSpan.Zero;
                continue;
            }

            var maxSeconds = ReadComingUpMaxSeconds171(placeholder);
            try
            {
                var file = GetPreparedHookMp3OrThrow(song, maxSeconds);
                var range = HookAudioService.ReadHookRange(song, maxSeconds)
                    ?? throw new InvalidOperationException("Hook In/Hook Out ontbreken na hookvoorbereiding.");
                var duration = Math.Clamp(range.Out - range.In, 0.25, 10);
                var fadeStart = Math.Clamp(HookAudioService.ResolveFadeStartSeconds(song, range.In, range.Out), 0, duration);
                var startNext = Math.Clamp(HookAudioService.ResolveStartNextSeconds(song, range.In, range.Out), 0, fadeStart);
                var reserved = Math.Max(0, placeholder.Duration.TotalSeconds);
                var delta = duration - reserved;
                var oldStart = placeholder.Start;

                placeholder.Type = "Hook";
                placeholder.Artist = song.Artist;
                placeholder.Title = $"Coming up • {song.Title}";
                placeholder.Category = "Coming up hook";
                placeholder.Source = $"Coming up hook – {ReadComingUpTargetFromPlaceholder171(placeholder)}";
                placeholder.FileName = file;
                // Bewust geen SongId: TPI moet deze korte hook als F-bestand exporteren en mag
                // niet via de positieve mAirList database-ID de volledige bronsong laden.
                placeholder.SongId = null;
                placeholder.Duration = TimeSpan.FromSeconds(duration);
                placeholder.StartNextOffsetSeconds = startNext;
                // MMD-publicatie krijgt ook Fade Out als fallback; de MP3 zelf heeft dezelfde korte fade fysiek.
                placeholder.FadeOutSeconds = Math.Max(0, duration - fadeStart);
                placeholder.GainDb = song.LoudnessNormalizationGainDb ?? song.GainDb;
                placeholder.PlanningContext = "ComingUpHookClip";
                placeholder.IsPlanningError = false;
                placeholder.ErrorReason = "";
                placeholder.ErrorLocation = "";
                placeholder.Notes = $"ComingUp=true • TargetSongId={song.Id} • Target={ReadComingUpTargetFromPlaceholder171(placeholder)} • HookMax={maxSeconds:0.##} • StartNext={startNext:0.###} • HookFade={fadeStart:0.###}";

                // De placeholder reserveerde maxSeconds. Auto-hooks zijn normaal exact zo lang;
                // bij een handmatig kortere Hook Out schuiven alleen sequentiële items vóór het
                // eerstvolgende harde klokanker mee. Een TOTH/News/fixed anchor blijft exact staan.
                if (Math.Abs(delta) > 0.001)
                {
                    var nextHard = hour.Items
                        .Where(x => !ReferenceEquals(x, placeholder) && x.Start > oldStart && IsHardClockAnchorItem(x))
                        .OrderBy(x => x.Start)
                        .FirstOrDefault();
                    foreach (var item in hour.Items.Where(x => !ReferenceEquals(x, placeholder)
                                                               && x.Start > oldStart
                                                               && (nextHard is null || x.Start < nextHard.Start)).ToList())
                        item.Start = item.Start.AddSeconds(delta);
                }
            }
            catch (Exception ex)
            {
                placeholder.Type = "FOUT";
                placeholder.Title = $"Coming up hook kon niet worden gemaakt • {song.Artist} – {song.Title}";
                placeholder.Source = "Coming up hook – hookcachefout";
                placeholder.IsPlanningError = true;
                placeholder.ErrorReason = ex.Message;
                placeholder.ErrorLocation = $"{hour.HourStart:dd/MM/yyyy HH:00} • {ReadComingUpTargetFromPlaceholder171(placeholder)}";
                placeholder.Duration = TimeSpan.Zero;
            }
        }
        SortHour(hour);
    }
}

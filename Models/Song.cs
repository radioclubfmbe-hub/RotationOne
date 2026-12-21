using System.Collections.ObjectModel;
namespace VersuzMusicPlanner.Models;
public sealed class Song
{
    public long Id { get; set; }
    public string Artist { get; set; } = "";
    public string Title { get; set; } = "";
    public string ItemType { get; set; } = "Muziek";
    public string Category { get; set; } = "Onbekend";
    public string AllFolders { get; set; } = "";
    public string FolderIdsCsv { get; set; } = "";
    public string FileName { get; set; } = "";
    public string LocalFileName { get; set; } = "";
    // Handmatig gekozen audiobestand binnen Rotation One. Dit is bewust apart van
    // FileName (mAirList-bronpad) en LocalFileName (automatische padvertaling), zodat
    // een handmatige lokalisatie niet verloren gaat bij een database-refresh.
    public string ManualLocalFileName { get; set; } = "";
    // 1.5.06 – apart canoniek pad op RotationOne.Server. Zo blijft het originele
    // mAirList-pad én een eventueel lokaal clientpad behouden bij een servermigratie.
    public string ServerFileName { get; set; } = "";
    public string ServerPathResolutionInfo { get; set; } = "";
    public string PathResolutionInfo { get; set; } = "";
    public string RawDurationValue { get; set; } = "";
    public string DurationSource { get; set; } = "mAirList";
    public TimeSpan Duration { get; set; }
    public int Energy { get; set; } = 3;
    public string Gender { get; set; } = "Mix";
    public int Priority { get; set; } = 50;
    public int TargetRotationMinutes { get; set; } = 240;
    public int StartHour { get; set; } = 0;
    public int EndHour { get; set; } = 24;
    public string Era { get; set; } = "";
    public string Mood { get; set; } = "";
    public string Genre { get; set; } = "";
    // Lyrics-/spraaktaal. Meerdere talen mogen komma- of puntkomma-gescheiden zijn.
    public string Language { get; set; } = "";
    public string LanguageSource { get; set; } = "";
    public int Year { get; set; }
    public int Bpm { get; set; }
    public string SoundCode { get; set; } = "";
    public string ArtistGroup { get; set; } = "";
    public string TitleGroup { get; set; } = "";
    public double GainDb { get; set; }
    // 1.4.55 – lokale EBU R128-analyse. Dit is de gemeten integrated loudness
    // van het audiobestand en staat los van Spotify's legacy loudnessveld.
    public double? LoudnessLufs { get; set; }
    public double? AudioPeakLinear { get; set; }
    public DateTime? LoudnessAnalyzedUtc { get; set; }
    public string LoudnessSource { get; set; } = "";
    // 1.4.56 – de daadwerkelijke gain die mAirList via Amplification mag toepassen.
    // Negatief = zachter, positief = luider. Deze waarde wordt na LUFS-analyse
    // berekend op basis van het projectdoel en begrensd door de gemeten peak.
    public double? LoudnessNormalizationGainDb { get; set; }
    public double? LoudnessNormalizationTargetLufs { get; set; }
    public bool LoudnessNormalizationPeakLimited { get; set; }
    // 1.4.61 – fysiek gerenderde hookclip voor hitlijst-overzichten.
    // De clip wordt ongeldig gemaakt zodra Hook In/Out wijzigt en bij de volgende export opnieuw opgebouwd.
    public string HookExportFileName { get; set; } = "";
    public DateTime? HookExportedUtc { get; set; }
    // 1.4.64 – signature van bronbestand + Hook In/Out/Fade + maxduur.
    // Daardoor wordt een hook automatisch opnieuw gerenderd zodra één van die gegevens wijzigt.
    public string HookCacheKey { get; set; } = "";
    // 1.4.67 – analysegegevens blijven bij de song zodat de Hook-bibliotheek
    // ook na opnieuw openen kan tonen hoe/wanneer de hook werd gevonden.
    public string HookAnalysisMethod { get; set; } = "";
    public double HookAnalysisScore { get; set; }
    public DateTime? HookAnalyzedUtc { get; set; }
    public bool HasHook
    {
        get
        {
            var hookIn = CueMarkers.FirstOrDefault(x => CanonicalMarkerName(x.Name) == "hookin")?.Seconds;
            var hookOut = CueMarkers.FirstOrDefault(x => CanonicalMarkerName(x.Name) == "hookout")?.Seconds;
            return hookIn.HasValue && hookOut.HasValue && hookOut.Value > hookIn.Value;
        }
    }
    public string HookIndicator => HasHook ? "HOOK" : "";
    public string HookExportStatus => string.IsNullOrWhiteSpace(HookExportFileName)
        ? "Niet geëxporteerd"
        : !File.Exists(HookExportFileName)
            ? "Hook MP3 ontbreekt"
            : string.IsNullOrWhiteSpace(HookCacheKey) ? "Hook MP3 opnieuw voorbereiden" : "Hook MP3 klaar";
    public string HookInText => CueMarkers.FirstOrDefault(x => CanonicalMarkerName(x.Name) == "hookin") is CueMarker m ? TimeSpan.FromSeconds(Math.Max(0, m.Seconds)).ToString(@"mm\:ss\.fff") : "—";
    public string HookFadeText => CueMarkers.FirstOrDefault(x => CanonicalMarkerName(x.Name) == "hookfade") is CueMarker m ? TimeSpan.FromSeconds(Math.Max(0, m.Seconds)).ToString(@"mm\:ss\.fff") : "—";
    public string HookOutText => CueMarkers.FirstOrDefault(x => CanonicalMarkerName(x.Name) == "hookout") is CueMarker m ? TimeSpan.FromSeconds(Math.Max(0, m.Seconds)).ToString(@"mm\:ss\.fff") : "—";
    public string HookDurationText
    {
        get
        {
            var i = CueMarkers.FirstOrDefault(x => CanonicalMarkerName(x.Name) == "hookin")?.Seconds;
            var o = CueMarkers.FirstOrDefault(x => CanonicalMarkerName(x.Name) == "hookout")?.Seconds;
            return i.HasValue && o.HasValue && o.Value > i.Value ? TimeSpan.FromSeconds(o.Value - i.Value).ToString(@"ss\.fff") + " s" : "—";
        }
    }
    public string HookMmdPath => string.IsNullOrWhiteSpace(HookExportFileName) ? "" : HookExportFileName + ".mmd";
    public string HookMmdStatus => string.IsNullOrWhiteSpace(HookExportFileName) ? "—" : File.Exists(HookMmdPath) ? "MMD klaar" : "MMD ontbreekt";
    public string HookAnalysisText => string.IsNullOrWhiteSpace(HookAnalysisMethod) ? "—" : $"{HookAnalysisMethod} • score {HookAnalysisScore:0.000}";
    static string CanonicalMarkerName(string? value) => new string((value ?? "").Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
    public string LoudnessText => LoudnessLufs.HasValue ? $"{LoudnessLufs.Value:0.00}" : "—";
    public string LoudnessCorrectionText => LoudnessNormalizationGainDb.HasValue
        ? $"{LoudnessNormalizationGainDb.Value:+0.00;-0.00;0.00} dB"
        : "—";
    public double? AudioPeakDbfs => AudioPeakLinear.HasValue && AudioPeakLinear.Value > 0
        ? 20.0 * Math.Log10(AudioPeakLinear.Value)
        : null;
    public double? LoudnessExpectedPeakDbfs => AudioPeakDbfs.HasValue && LoudnessNormalizationGainDb.HasValue
        ? AudioPeakDbfs.Value + LoudnessNormalizationGainDb.Value
        : null;
    public double? LoudnessExpectedLufs => LoudnessLufs.HasValue && LoudnessNormalizationGainDb.HasValue
        ? LoudnessLufs.Value + LoudnessNormalizationGainDb.Value
        : null;
    public string LoudnessResultText => LoudnessExpectedLufs.HasValue
        ? $"{LoudnessExpectedLufs.Value:0.00} LUFS"
        : "—";
    public string SpotifyId { get; set; } = "";
    public string SpotifyUrl { get; set; } = "";
    public string SpotifyAlbum { get; set; } = "";
    public string SpotifyReleaseDate { get; set; } = "";
    public int SpotifyPopularity { get; set; }
    public string SpotifyIsrc { get; set; } = "";
    public bool SpotifyExplicit { get; set; }
    public string SpotifyImageUrl { get; set; } = "";
    public string SpotifyGenres { get; set; } = "";
    public double? SpotifyTempo { get; set; }
    public double? SpotifyEnergy { get; set; }
    public double? SpotifyLoudness { get; set; }
    public string SpotifyMusicalKey { get; set; } = "";
    public string SpotifyCamelotKey { get; set; } = "";
    // Song Intelligence 0.6.91: provider-neutral metadata. Legacy Spotify fields stay for old projects only.
    public string Isrc { get; set; } = "";
    public string MusicBrainzId { get; set; } = "";
    public int DiscogsReleaseId { get; set; }
    public string DiscogsLabel { get; set; } = "";
    public string DiscogsCountry { get; set; } = "";
    public string DiscogsGenres { get; set; } = "";
    public string DiscogsStyles { get; set; } = "";
    public string DiscogsFormat { get; set; } = "";
    public string LastFmUrl { get; set; } = "";
    public string LastFmTags { get; set; } = "";
    public long LastFmListeners { get; set; }
    public long LastFmPlayCount { get; set; }
    public string LastFmMatchStrategy { get; set; } = "";
    public string LastFmLookupStatus { get; set; } = "";
    public string MusicBrainzLookupStatus { get; set; } = "";
    public string DiscogsLookupStatus { get; set; } = "";

    // Provider-onafhankelijke populariteit (0-100). Bestaande Spotify-data krijgt
    // voorrang; anders wordt een conservatieve log-schaal uit Last.fm gebruikt.
    public int PopularityScore
    {
        get
        {
            if (SpotifyPopularity > 0) return Math.Clamp(SpotifyPopularity, 0, 100);
            if (LastFmListeners <= 0 && LastFmPlayCount <= 0) return 0;
            var listenerScore = LastFmListeners <= 0 ? 0 : (Math.Log10(Math.Max(1, LastFmListeners)) - 2.0) * 18.0;
            var playScore = LastFmPlayCount <= 0 ? 0 : (Math.Log10(Math.Max(1, LastFmPlayCount)) - 3.0) * 16.0;
            return Math.Clamp((int)Math.Round(listenerScore * 0.62 + playScore * 0.38), 1, 100);
        }
    }
    public string PopularitySource => SpotifyPopularity > 0 ? "Spotify (legacy)" : LastFmListeners > 0 || LastFmPlayCount > 0 ? "Last.fm" : "Onbekend";
    public string EffectiveEra => !string.IsNullOrWhiteSpace(Era) ? Era : Year switch
    {
        >= 2020 => "2020s", >= 2010 => "2010s", >= 2000 => "2000s", >= 1990 => "1990s", >= 1980 => "1980s", >= 1970 => "1970s", > 0 => "Pre-1970", _ => ""
    };
    public string CombinedGenres => string.Join(", ", new[] { Genre, SpotifyGenres, DiscogsGenres, DiscogsStyles }
        .SelectMany(x => (x ?? "").Split(new[] { ',', ';', '|' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        .Distinct(StringComparer.OrdinalIgnoreCase));
    public ObservableCollection<CueMarker> CueMarkers { get; } = new();
    public bool Active { get; set; } = true;

    // 1.4.28 – universele itemplanning. Deze regels gelden voor alle itemtypes
    // (muziek, jingle, sweeper, promo, imaging, ...), onafhankelijk van de map.
    public bool AutoPlanningEnabled { get; set; } = true;
    public string PlanningStationsCsv { get; set; } = "Alle";
    public string PlanningDaysCsv { get; set; } = "Ma,Di,Wo,Do,Vr,Za,Zo";
    // Meerdere vensters zijn toegestaan, bv. "06:00-10:00;12:00-13:00" of "6-10;12-13".
    // Leeg = de hele dag.
    public string PlanningTimeWindows { get; set; } = "";
    // Komma/;-gescheiden namen van uur- of muziektemplates. "Alle" = geen programmafilter.
    public string PlanningProgramsCsv { get; set; } = "Alle";
    public DateTime? PlanningValidFrom { get; set; }
    public DateTime? PlanningValidTo { get; set; }
    // Gewicht voor gewogen random selectie. 100 = normaal, 200 = ongeveer dubbel gewicht.
    public int PlanningWeight { get; set; } = 100;
    public int PlanningMinimumRestMinutes { get; set; } = 0;
    // 0 = onbeperkt.
    public int PlanningMaxPerHour { get; set; } = 0;
    public string DurationText => Duration.TotalHours >= 1 ? Duration.ToString(@"h\:mm\:ss") : Duration.ToString(@"mm\:ss");
    public string DurationStatus => Duration <= TimeSpan.Zero ? "Ontbreekt" : Duration > TimeSpan.FromMinutes(15) ? "Controleer" : "OK";
    public string ServerPathStatus => !string.IsNullOrWhiteSpace(ServerPathResolutionInfo)
        ? ServerPathResolutionInfo
        : string.IsNullOrWhiteSpace(ServerFileName) ? "Nog niet server-gecontroleerd" : "Serverpad opgeslagen";
    public string LocalPathStatus => !string.IsNullOrWhiteSpace(PathResolutionInfo) ? PathResolutionInfo
        : !string.IsNullOrWhiteSpace(ManualLocalFileName) ? (File.Exists(ManualLocalFileName) ? "Handmatig gevonden" : "Handmatig pad ontbreekt")
        : string.IsNullOrWhiteSpace(LocalFileName) ? "Niet vertaald" : File.Exists(LocalFileName) ? "Gevonden" : "Niet gevonden";
    // 1.4.69 – tijdelijke weergavepositie wanneer Database een virtuele hitlijstweek toont.
    // Wordt niet opgeslagen in het project; het is puur een UI-hint.
    public int? DatabaseVirtualRank { get; set; }
    public string DatabaseVirtualRankText => DatabaseVirtualRank.HasValue ? $"#{DatabaseVirtualRank.Value}" : "";
    public string Display => $"{Artist} – {Title}";
    public ObservableCollection<PlayOccurrence> Occurrences { get; } = new();
    public ObservableCollection<StationSongProfile> StationProfiles { get; } = new();
    public StationSongProfile GetProfile(string station)
    {
        var p = StationProfiles.FirstOrDefault(x => x.StationName.Equals(station, StringComparison.OrdinalIgnoreCase));
        if (p is not null) return p;
        p = new StationSongProfile { SongId = Id, StationName = station, Active = Active, PrimaryCategory = Category, Priority = Priority, TargetRotationMinutes = TargetRotationMinutes, StartHour = StartHour, EndHour = EndHour, Energy = Energy, Mood = Mood };
        StationProfiles.Add(p);
        return p;
    }
    public DateTime? LastPlayed => Occurrences.Where(x => x.Kind == OccurrenceKind.History).OrderByDescending(x => x.When).FirstOrDefault()?.When;
    public DateTime? NextScheduled => Occurrences.Where(x => x.Kind == OccurrenceKind.Future).OrderBy(x => x.When).FirstOrDefault()?.When;
    public string LastPlayedText => LastPlayed?.ToString("dd/MM/yyyy HH:mm") ?? "Nog niet gevonden";
    public string NextScheduledText => NextScheduled?.ToString("dd/MM/yyyy HH:mm") ?? "Nog niet gepland";
    public bool IsAllowedAt(int hour) => StartHour <= EndHour ? hour >= StartHour && hour < EndHour : hour >= StartHour || hour < EndHour;

    public bool IsAllowedByItemPlanning(DateTime when, string station, string? hourTemplate = null, string? musicTemplate = null)
    {
        if (!AutoPlanningEnabled) return false;
        if (PlanningValidFrom.HasValue && when.Date < PlanningValidFrom.Value.Date) return false;
        if (PlanningValidTo.HasValue && when.Date > PlanningValidTo.Value.Date) return false;
        if (!CsvAllows(PlanningStationsCsv, station)) return false;
        if (!CsvAllows(PlanningDaysCsv, DayToken(when.DayOfWeek))) return false;

        var programs = (PlanningProgramsCsv ?? "").Trim();
        if (!string.IsNullOrWhiteSpace(programs) && !CsvContainsAll(programs))
        {
            var hourOk = !string.IsNullOrWhiteSpace(hourTemplate) && CsvAllows(programs, hourTemplate!);
            var musicOk = !string.IsNullOrWhiteSpace(musicTemplate) && CsvAllows(programs, musicTemplate!);
            if (!hourOk && !musicOk) return false;
        }

        return IsInsidePlanningWindows(when.TimeOfDay);
    }

    public bool HasLanguage(string? target)
    {
        var wanted = NormalizeLanguageToken(target);
        if (string.IsNullOrWhiteSpace(wanted)) return false;
        return (Language ?? "").Split(new[] { ',', ';', '|', '/' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(NormalizeLanguageToken).Any(x => x == wanted);
    }

    public static string NormalizeLanguageToken(string? value)
    {
        var raw = (value ?? "").Trim().ToLowerInvariant();
        return raw switch
        {
            "nl" or "nld" or "dut" or "nederlands" or "dutch" => "nederlands",
            "en" or "eng" or "engels" or "english" => "engels",
            "fr" or "fra" or "fre" or "frans" or "french" => "frans",
            "de" or "deu" or "ger" or "duits" or "german" => "duits",
            "es" or "spa" or "spaans" or "spanish" => "spaans",
            "it" or "ita" or "italiaans" or "italian" => "italiaans",
            "pt" or "por" or "portugees" or "portuguese" => "portugees",
            "zxx" or "instrumentaal" or "instrumental" or "geen lyrics" or "no lyrics" => "geen lyrics",
            "mul" or "meertalig" or "multiple languages" => "meertalig",
            _ => raw
        };
    }

    public string PlanningRuleSummary
    {
        get
        {
            var windows = string.IsNullOrWhiteSpace(PlanningTimeWindows) ? "hele dag" : PlanningTimeWindows;
            var dates = PlanningValidFrom.HasValue || PlanningValidTo.HasValue
                ? $" • geldig {PlanningValidFrom?.ToString("dd/MM/yyyy") ?? "…"}–{PlanningValidTo?.ToString("dd/MM/yyyy") ?? "…"}"
                : "";
            return $"{(AutoPlanningEnabled ? "auto" : "niet auto")} • {PlanningStationsCsv} • {PlanningDaysCsv} • {windows} • {PlanningProgramsCsv} • gewicht {PlanningWeight}{dates}";
        }
    }

    public static bool ValidatePlanningTimeWindows(string? value, out string error)
    {
        error = "";
        var raw = (value ?? "").Trim();
        if (string.IsNullOrWhiteSpace(raw) || raw.Equals("Alle", StringComparison.OrdinalIgnoreCase)) return true;
        raw = raw.Replace(" en ", ";", StringComparison.OrdinalIgnoreCase).Replace(" & ", ";", StringComparison.OrdinalIgnoreCase);
        var chunks = raw.Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (chunks.Length == 0) return true;
        foreach (var chunk in chunks)
        {
            var dash = chunk.IndexOf('-');
            if (dash <= 0 || dash >= chunk.Length - 1 || !TryPlanningTime(chunk[..dash], out _) || !TryPlanningTime(chunk[(dash + 1)..], out _))
            {
                error = $"Ongeldig uurvenster '{chunk}'. Gebruik bv. 06:00-10:00;12:00-13:00 of 6-10;12-13.";
                return false;
            }
        }
        return true;
    }

    bool IsInsidePlanningWindows(TimeSpan time)
    {
        var raw = (PlanningTimeWindows ?? "").Trim();
        if (string.IsNullOrWhiteSpace(raw) || raw.Equals("Alle", StringComparison.OrdinalIgnoreCase)) return true;
        raw = raw.Replace(" en ", ";", StringComparison.OrdinalIgnoreCase).Replace(" & ", ";", StringComparison.OrdinalIgnoreCase);
        var chunks = raw.Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var chunk in chunks)
        {
            var dash = chunk.IndexOf('-');
            if (dash <= 0 || dash >= chunk.Length - 1) continue;
            if (!TryPlanningTime(chunk[..dash], out var start) || !TryPlanningTime(chunk[(dash + 1)..], out var end)) continue;
            if (start == end) return true;
            if (start < end)
            {
                if (time >= start && time < end) return true;
            }
            else if (time >= start || time < end) return true;
        }
        return false;
    }

    static bool TryPlanningTime(string value, out TimeSpan result)
    {
        value = value.Trim();
        if (TimeSpan.TryParse(value, out result) && result >= TimeSpan.Zero && result <= TimeSpan.FromHours(24)) return true;
        if (int.TryParse(value, out var hour) && hour >= 0 && hour <= 24)
        {
            result = TimeSpan.FromHours(hour);
            return true;
        }
        result = default;
        return false;
    }

    static string DayToken(DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => "Ma", DayOfWeek.Tuesday => "Di", DayOfWeek.Wednesday => "Wo",
        DayOfWeek.Thursday => "Do", DayOfWeek.Friday => "Vr", DayOfWeek.Saturday => "Za", _ => "Zo"
    };

    static bool CsvContainsAll(string csv) => SplitPlanningCsv(csv).Any(x => x.Equals("Alle", StringComparison.OrdinalIgnoreCase) || x.Equals("All", StringComparison.OrdinalIgnoreCase));

    static bool CsvAllows(string? csv, string value)
    {
        var parts = SplitPlanningCsv(csv);
        if (parts.Count == 0 || parts.Any(x => x.Equals("Alle", StringComparison.OrdinalIgnoreCase) || x.Equals("All", StringComparison.OrdinalIgnoreCase))) return true;
        return parts.Any(x => x.Equals(value, StringComparison.OrdinalIgnoreCase));
    }

    static List<string> SplitPlanningCsv(string? csv) => (csv ?? "")
        .Split(new[] { ',', ';', '|' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
}

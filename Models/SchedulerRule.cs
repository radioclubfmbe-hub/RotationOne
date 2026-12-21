namespace VersuzMusicPlanner.Models;

public enum RuleScope { Global, Station, Daypart, Category, Folder, Program, MusicBlock, Song }
public enum RuleKind
{
    MinimumArtistSeparation = 0,
    MinimumTitleSeparation = 1,
    MinimumTrackSeparationInFolder = 2,
    MinimumArtistGroupSeparation = 3,
    MinimumTitleGroupSeparation = 4,
    MinimumCategorySeparation = 5,
    MinimumSoundCodeSeparation = 6,
    MinimumMoodSeparation = 7,
    MinimumGenreSeparation = 8,
    MinimumEraSeparation = 9,
    CrossStationSeparation = 10,
    MaximumSameCategoryInRow = 11,
    MaximumSameGenderInRow = 12,
    AvoidSameGenderInRow = 13,
    MaximumSameTempoInRow = 14,
    MaximumSameEnergyInRow = 15,
    MaximumSameEraInRow = 16,
    MaximumSameGenreInRow = 17,
    MaximumArtistPlaysPerHour = 18,
    MaximumCategoryPlaysPerHour = 19,
    MaximumSlowSongsPerHour = 20,
    MaximumNewSongsPerHour = 21,
    CategoryRotationTarget = 22,
    CategoryExposureTarget = 23,
    SongRotationTarget = 24,
    HourRotationBalance = 25,
    DayRotationBalance = 26,
    WeekdayRotationBalance = 27,
    EnergyTarget = 28,
    EnergyFlow = 29,
    TempoFlow = 30,
    MoodFlow = 31,
    GenderBalance = 32,
    EraBalance = 33,
    GenreBalance = 34,
    DaypartRestriction = 35,
    WeekdayRestriction = 36,
    StartDateRestriction = 37,
    EndDateRestriction = 38,
    MaximumSongDuration = 39,
    MinimumSongDuration = 40,
    ProtectFixedTime = 41,
    BacktimeToNextAnchor = 42,
    HourBoundary = 43,
    RequireFolder = 44,
    ExcludeFolder = 45,
    RequireAttribute = 46,
    ExcludeAttribute = 47,
    AvoidRecentlySkipped = 48,
    PreferLeastRested = 49,
    PreferHighestPriority = 50,
    PreferTargetTurnover = 51,
    PreventAdjacentVersions = 52,
    PreventDuplicateAudio = 53,
    PacketSeparation = 54,
    AlternateCategoryFallback = 55,
    MinimumSongRest = 56,
    MaximumSongRest = 57,
    MaximumPlaysPerDay = 58,
    DayOffsetWindow = 59,
    SlidingDayOffsetWindow = 60,
    PlayOffsetWindow = 61,
    ShiftRotation = 62,
    HourPositionKick = 63,
    ArtistKeywordSeparation = 64,
    TitleKeywordSeparation = 65,
    AlbumSeparation = 66,
    BpmSegueProtection = 67,
    SoundCodeSegueProtection = 68,
    QuarterHourExposure = 69,
    ShiftExposure = 70,
    RadialSpread = 71,
    OptimumSongRest = 72,
    OptimumHourExposure = 73,
    OptimumShiftExposure = 74,
    OptimumQuarterHourExposure = 75,
    OptimumSpinConsistency = 76,
    OptimumRadialSpread = 77,
    OptimumRulePerformance = 78,
    LibraryQueryFilter = 79,
    SameHourOfDayProtection = 80,
    SongJourney = 81,
    VocalProtection = 82,
    MaximumSameLanguageInRow = 83,
    MaximumLanguagePlaysPerHour = 84,
    MinimumLanguageSeparation = 85,
    MaximumGenrePlaysPerHour = 86,
    MaximumMoodPlaysPerHour = 87,
    MaximumEraPlaysPerHour = 88,
    MaximumGenderPlaysPerHour = 89,
    MaximumEnergyPlaysPerHour = 90,
    MaximumSoundCodePlaysPerHour = 91,
    MaximumSameMoodInRow = 92,
    MaximumSameSoundCodeInRow = 93,
    MinimumBpm = 94,
    MaximumBpm = 95,
    MinimumEnergy = 96,
    MaximumEnergy = 97,
    MinimumYear = 98,
    MaximumYear = 99,
    MinimumPopularity = 100,
    MaximumPopularity = 101,
    MinimumLastFmListeners = 102,
    MaximumLastFmListeners = 103,
    MinimumLastFmPlayCount = 104,
    MaximumLastFmPlayCount = 105,
    MaximumPopularSongsPerHour = 106,
    RequireMetadataValue = 107,
    ExcludeMetadataValue = 108,
    MetadataNumericMinimum = 109,
    MetadataNumericMaximum = 110,
    MaximumMetadataValueInRow = 111,
    MaximumMetadataValuePerHour = 112,
    MinimumMetadataValueSeparation = 113,
    PopularityTarget = 114,
    BpmTarget = 115,
    MaximumDiscogsCountryPlaysPerHour = 116,
    MaximumDiscogsLabelPlaysPerHour = 117,
    MaximumLastFmTagPlaysPerHour = 118,
    MaximumDiscogsStylePlaysPerHour = 119,

}

public sealed class SchedulerRule
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public bool Enabled { get; set; } = true;
    public string Name { get; set; } = "Nieuwe regel";
    public RuleKind Kind { get; set; } = RuleKind.MinimumArtistSeparation;
    public RuleScope Scope { get; set; } = RuleScope.Global;
    public string ScopeValue { get; set; } = "Alle";

    // 1.4.70: stationkoppeling gebeurt op de echte Station.Id en niet alleen op een naam.
    // StationName blijft als leesbare fallback/migratieveld aanwezig.
    public long? StationId { get; set; }
    public string StationName { get; set; } = "";
    public string StationDisplay => StationId.HasValue ? (string.IsNullOrWhiteSpace(StationName) ? $"Station #{StationId}" : StationName) : "Globaal";
    // Extra doelwaarde voor regels die naast hun scope een kenmerk nodig hebben, bv. taal = Nederlands.
    public string Qualifier { get; set; } = "";
    // Voor generieke metadataregels: Taal, Genre, Mood, Era, Gender, Energie, BPM, Jaar, Populariteit, Last.fm listeners/plays/tags, Discogs land/label/stijl, Soundcode.
    public string MetadataField { get; set; } = "";
    public int Value { get; set; } = 120;
    public int SecondaryValue { get; set; }
    public int Penalty { get; set; } = 100;
    public bool HardRule { get; set; } = true;
    public string Mode
    {
        get => HardRule ? "Onbreekbaar" : Penalty >= 75 ? "Breekbaar 1" : Penalty >= 35 ? "Breekbaar 2" : "Optimum doel";
        set
        {
            HardRule = string.Equals(value, "Onbreekbaar", StringComparison.OrdinalIgnoreCase);
            if (!HardRule)
                Penalty = value switch { "Breekbaar 1" => 100, "Breekbaar 2" => 50, "Optimum doel" => 0, _ => Penalty };
        }
    }
    public string Notes { get; set; } = "";
    public int StartHour { get; set; } = 0;
    public int EndHour { get; set; } = 24;
    public string DaysCsv { get; set; } = "Ma,Di,Wo,Do,Vr,Za,Zo";
    public string AppliesToCsv { get; set; } = "Song";
    public bool AppliesToItemType(string itemType)
    {
        var values = (AppliesToCsv ?? "Song").Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (values.Length == 0 || values.Contains("Alle", StringComparer.OrdinalIgnoreCase)) return true;
        var normalized = (itemType ?? "").Trim();
        if (values.Contains(normalized, StringComparer.OrdinalIgnoreCase)) return true;
        if (normalized.Equals("Muziek", StringComparison.OrdinalIgnoreCase) || normalized.Equals("Song", StringComparison.OrdinalIgnoreCase))
            return values.Contains("Song", StringComparer.OrdinalIgnoreCase) || values.Contains("Muziek", StringComparer.OrdinalIgnoreCase);
        if (normalized.Equals("Voice track", StringComparison.OrdinalIgnoreCase) || normalized.Equals("Voicetrack", StringComparison.OrdinalIgnoreCase))
            return values.Contains("Voice track", StringComparer.OrdinalIgnoreCase) || values.Contains("Voicetrack", StringComparer.OrdinalIgnoreCase);
        if (normalized.Equals("Sweeper", StringComparison.OrdinalIgnoreCase) || normalized.Equals("Imaging", StringComparison.OrdinalIgnoreCase))
            return values.Contains("Jingle", StringComparer.OrdinalIgnoreCase) || values.Contains(normalized, StringComparer.OrdinalIgnoreCase);
        return false;
    }
    public bool AppliesAt(DateTime when)
    {
        var day = when.DayOfWeek switch
        {
            DayOfWeek.Monday => "Ma", DayOfWeek.Tuesday => "Di", DayOfWeek.Wednesday => "Wo",
            DayOfWeek.Thursday => "Do", DayOfWeek.Friday => "Vr", DayOfWeek.Saturday => "Za", _ => "Zo"
        };
        var days = (DaysCsv ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (days.Length > 0 && !days.Contains(day, StringComparer.OrdinalIgnoreCase)) return false;
        var start = Math.Clamp(StartHour, 0, 23);
        var end = Math.Clamp(EndHour, 0, 24);
        return start == end || (start < end ? when.Hour >= start && when.Hour < end : when.Hour >= start || when.Hour < end);
    }
    public string ModeText => HardRule ? "Hard blokkeren" : "Schaalbaar / strafpunten";

    // 1.4.85: de Rules-grid toont voortaan een menselijke samenvatting in plaats van
    // de interne Value/SecondaryValue/Qualifier-velden. De planner bewaart intern nog
    // steeds dezelfde waarden voor backwards compatibility.
    public string SettingDisplay => FormatSettingDisplay();
    public string TimeWindowDisplay => $"{StartHour:00}:00–{EndHour:00}:00";
    public string ScopeDisplay => Scope switch
    {
        RuleScope.Global => "Globaal", RuleScope.Station => "Station", RuleScope.Daypart => "Dagdeel",
        RuleScope.Category => "Categorie", RuleScope.Folder => "Map", RuleScope.Program => "Programma",
        RuleScope.MusicBlock => "Muziekblok", RuleScope.Song => "Song", _ => Scope.ToString()
    };
    public string RuleTypeDisplay => Kind switch
    {
        RuleKind.MinimumArtistSeparation => "Minimumafstand artiest",
        RuleKind.MinimumTitleSeparation => "Minimumafstand titel",
        RuleKind.MinimumTrackSeparationInFolder => "Minimumafstand track uit map",
        RuleKind.MinimumArtistGroupSeparation => "Minimumafstand artiestgroep",
        RuleKind.MinimumTitleGroupSeparation => "Minimumafstand titelgroep",
        RuleKind.MinimumSongRest => "Minimum songrust",
        RuleKind.MaximumPlaysPerDay => "Max. plays per dag",
        RuleKind.MaximumArtistPlaysPerHour => "Max. artiest per uur",
        RuleKind.MaximumCategoryPlaysPerHour => "Max. categorie per uur",
        RuleKind.MaximumSameCategoryInRow => "Max. dezelfde categorie na elkaar",
        RuleKind.MinimumLanguageSeparation => "Minimumafstand taal",
        RuleKind.MinimumGenreSeparation => "Minimumafstand genre",
        RuleKind.MinimumMoodSeparation => "Minimumafstand mood",
        RuleKind.MinimumEraSeparation => "Minimumafstand era",
        RuleKind.MinimumSoundCodeSeparation => "Minimumafstand soundcode",
        RuleKind.MaximumSameLanguageInRow => "Max. dezelfde taal na elkaar",
        RuleKind.MaximumLanguagePlaysPerHour => "Max. taal per uur",
        RuleKind.MaximumSongDuration => "Maximale songduur",
        RuleKind.MinimumSongDuration => "Minimale songduur",
        RuleKind.DaypartRestriction => "Dagdeelbeperking",
        RuleKind.PreventDuplicateAudio => "Geen dubbel audiobestand",
        RuleKind.SameHourOfDayProtection => "Bescherming zelfde uur van de dag",
        RuleKind.SlidingDayOffsetWindow => "Glijdend dag-offsetvenster",
        RuleKind.EnergyTarget => "Energiedoel",
        RuleKind.BpmTarget => "BPM-doel",
        RuleKind.BpmSegueProtection => "BPM segue protection",
        RuleKind.PopularityTarget => "Populariteitsdoel",
        RuleKind.RequireMetadataValue => "Metadatawaarde verplicht",
        RuleKind.ExcludeMetadataValue => "Metadatawaarde uitsluiten",
        _ => Kind.ToString()
    };

    string FormatSettingDisplay()
    {
        static string Minutes(int minutes)
        {
            if (minutes <= 0) return "0 min";
            if (minutes % (24 * 60) == 0) return $"{minutes / (24 * 60)} dag(en)";
            if (minutes % 60 == 0) return $"{minutes / 60} uur";
            return $"{minutes} min";
        }
        static string Seconds(int seconds)
        {
            if (seconds <= 0) return "0 sec";
            if (seconds % 60 == 0) return $"{seconds / 60} min";
            return $"{seconds} sec";
        }

        switch (Kind)
        {
            case RuleKind.MinimumArtistSeparation:
            case RuleKind.MinimumTitleSeparation:
            case RuleKind.MinimumTrackSeparationInFolder:
            case RuleKind.MinimumArtistGroupSeparation:
            case RuleKind.MinimumTitleGroupSeparation:
            case RuleKind.MinimumCategorySeparation:
            case RuleKind.MinimumSoundCodeSeparation:
            case RuleKind.MinimumMoodSeparation:
            case RuleKind.MinimumGenreSeparation:
            case RuleKind.MinimumEraSeparation:
            case RuleKind.CrossStationSeparation:
            case RuleKind.CategoryRotationTarget:
            case RuleKind.SongRotationTarget:
            case RuleKind.PacketSeparation:
            case RuleKind.MinimumSongRest:
            case RuleKind.MaximumSongRest:
            case RuleKind.MinimumLanguageSeparation:
            case RuleKind.MinimumMetadataValueSeparation:
                return Minutes(Value);

            case RuleKind.MaximumSongDuration:
            case RuleKind.MinimumSongDuration:
            case RuleKind.ProtectFixedTime:
            case RuleKind.BacktimeToNextAnchor:
                return Seconds(Value);

            case RuleKind.DaypartRestriction:
                return $"{Math.Clamp(Value, 0, 23):00}:00–{Math.Clamp(SecondaryValue, 0, 24):00}:00";

            case RuleKind.SameHourOfDayProtection:
                return $"{Math.Max(1, Value)} dag(en) • ±{Math.Max(0, SecondaryValue == 0 ? 30 : SecondaryValue)} min";
            case RuleKind.SlidingDayOffsetWindow:
                return $"±{Math.Max(0, Value)} uur t.o.v. gisteren";

            case RuleKind.MaximumPopularSongsPerHour:
                return $"max {Value}/uur • populariteit ≥ {(SecondaryValue > 0 ? SecondaryValue : 70)}";
            case RuleKind.MaximumSlowSongsPerHour:
                return $"max {Value}/uur • BPM ≤ {(SecondaryValue > 0 ? SecondaryValue : 105)}";
            case RuleKind.MaximumNewSongsPerHour:
                return $"max {Value}/uur • max {(SecondaryValue == 0 ? 1 : SecondaryValue)} jaar oud";

            case RuleKind.MaximumSameCategoryInRow:
            case RuleKind.MaximumSameGenderInRow:
            case RuleKind.MaximumSameTempoInRow:
            case RuleKind.MaximumSameEnergyInRow:
            case RuleKind.MaximumSameEraInRow:
            case RuleKind.MaximumSameGenreInRow:
            case RuleKind.MaximumArtistPlaysPerHour:
            case RuleKind.MaximumCategoryPlaysPerHour:
            case RuleKind.MaximumPlaysPerDay:
            case RuleKind.MaximumSameLanguageInRow:
            case RuleKind.MaximumLanguagePlaysPerHour:
            case RuleKind.MaximumGenrePlaysPerHour:
            case RuleKind.MaximumMoodPlaysPerHour:
            case RuleKind.MaximumEraPlaysPerHour:
            case RuleKind.MaximumGenderPlaysPerHour:
            case RuleKind.MaximumEnergyPlaysPerHour:
            case RuleKind.MaximumSoundCodePlaysPerHour:
            case RuleKind.MaximumSameMoodInRow:
            case RuleKind.MaximumSameSoundCodeInRow:
            case RuleKind.MaximumMetadataValueInRow:
            case RuleKind.MaximumMetadataValuePerHour:
            case RuleKind.MaximumDiscogsCountryPlaysPerHour:
            case RuleKind.MaximumDiscogsLabelPlaysPerHour:
            case RuleKind.MaximumLastFmTagPlaysPerHour:
            case RuleKind.MaximumDiscogsStylePlaysPerHour:
                return string.IsNullOrWhiteSpace(Qualifier) ? $"max {Value}" : $"{Qualifier} • max {Value}";

            case RuleKind.EnergyTarget: return $"energie {Value}/5";
            case RuleKind.MinimumBpm: return $"BPM ≥ {Value}";
            case RuleKind.MaximumBpm: return $"BPM ≤ {Value}";
            case RuleKind.MinimumEnergy: return $"energie ≥ {Value}";
            case RuleKind.MaximumEnergy: return $"energie ≤ {Value}";
            case RuleKind.MinimumYear: return $"jaar ≥ {Value}";
            case RuleKind.MaximumYear: return $"jaar ≤ {Value}";
            case RuleKind.MinimumPopularity: return $"populariteit ≥ {Value}";
            case RuleKind.MaximumPopularity: return $"populariteit ≤ {Value}";
            case RuleKind.MinimumLastFmListeners: return $"listeners ≥ {Value}";
            case RuleKind.MaximumLastFmListeners: return $"listeners ≤ {Value}";
            case RuleKind.MinimumLastFmPlayCount: return $"plays ≥ {Value}";
            case RuleKind.MaximumLastFmPlayCount: return $"plays ≤ {Value}";

            case RuleKind.RequireMetadataValue:
                return $"{(string.IsNullOrWhiteSpace(MetadataField) ? "metadata" : MetadataField)} = {Qualifier}";
            case RuleKind.ExcludeMetadataValue:
                return $"{(string.IsNullOrWhiteSpace(MetadataField) ? "metadata" : MetadataField)} ≠ {Qualifier}";
            case RuleKind.MetadataNumericMinimum:
                return $"{(string.IsNullOrWhiteSpace(MetadataField) ? "metadata" : MetadataField)} ≥ {Value}";
            case RuleKind.MetadataNumericMaximum:
                return $"{(string.IsNullOrWhiteSpace(MetadataField) ? "metadata" : MetadataField)} ≤ {Value}";

            case RuleKind.PreventAdjacentVersions:
            case RuleKind.PreventDuplicateAudio:
                return "Aan";
            case RuleKind.RequireFolder:
                return string.IsNullOrWhiteSpace(Qualifier) ? $"vereist: {ScopeValue}" : $"vereist: {Qualifier}";
            case RuleKind.ExcludeFolder:
                return string.IsNullOrWhiteSpace(Qualifier) ? $"uitsluiten: {ScopeValue}" : $"uitsluiten: {Qualifier}";
            case RuleKind.WeekdayRestriction:
                return string.IsNullOrWhiteSpace(Qualifier) ? "dagen niet ingesteld" : $"alleen {Qualifier}";
            case RuleKind.StartDateRestriction:
                return string.IsNullOrWhiteSpace(Qualifier) ? "startdatum ontbreekt" : $"vanaf {Qualifier}";
            case RuleKind.EndDateRestriction:
                return string.IsNullOrWhiteSpace(Qualifier) ? "einddatum ontbreekt" : $"tot {Qualifier}";
            case RuleKind.RequireAttribute:
                return $"{(string.IsNullOrWhiteSpace(MetadataField) ? "kenmerk" : MetadataField)} = {Qualifier}";
            case RuleKind.ExcludeAttribute:
                return $"{(string.IsNullOrWhiteSpace(MetadataField) ? "kenmerk" : MetadataField)} ≠ {Qualifier}";
            case RuleKind.VocalProtection:
                return $"eerste vocal beschermen • marge {Value} sec";
            case RuleKind.LibraryQueryFilter:
                return string.IsNullOrWhiteSpace(Qualifier) ? "filter ontbreekt" : Qualifier;
            case RuleKind.SoundCodeSegueProtection:
                return string.IsNullOrWhiteSpace(Qualifier) ? "zelfde soundcode blokkeren" : $"blokkeer {Qualifier}";
            case RuleKind.AlternateCategoryFallback:
                return string.IsNullOrWhiteSpace(Qualifier) ? $"prioriteit {Value}" : $"{Qualifier} • prioriteit {Value}";

            default:
                if (!string.IsNullOrWhiteSpace(Qualifier) && SecondaryValue != 0) return $"{Qualifier} • {Value} • {SecondaryValue}";
                if (!string.IsNullOrWhiteSpace(Qualifier)) return $"{Qualifier} • {Value}";
                if (SecondaryValue != 0) return $"{Value} / {SecondaryValue}";
                return Value.ToString();
        }
    }
}

using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.ComponentModel;
using System.IO;
using System.Text.Json;
using System.Diagnostics;
using System.Threading;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Xml.Linq;
using NAudio.Wave;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using System.Windows.Input;
using System.Windows.Data;
using VersuzMusicPlanner.Models;
using VersuzMusicPlanner.Services;
using WinForms = System.Windows.Forms;
using WpfButton = System.Windows.Controls.Button;
using WpfBrushes = System.Windows.Media.Brushes;
using WpfLine = System.Windows.Shapes.Line;
using WpfMessageBox = System.Windows.MessageBox;
using WpfOpenFileDialog = Microsoft.Win32.OpenFileDialog;
using WpfSaveFileDialog = Microsoft.Win32.SaveFileDialog;
using IOPath = System.IO.Path;

namespace VersuzMusicPlanner;

public partial class MainWindow : Window
{
    const double MixPreviewWindowSeconds = 75;
    const double MixTransitionPreviewSeconds = 50;
    const string WaveformCacheFormatVersion = "V7_WAV_ROBUST_CUE_RANGE_0680";
    readonly ObservableCollection<Song> _songs = new();
    readonly ObservableCollection<FolderInfo> _folders = new();
    readonly ObservableCollection<Station> _stations = new();
    readonly ObservableCollection<HourBlock> _hours = new();
    readonly ObservableCollection<PlaylistItem> _traffic = new();
    readonly ObservableCollection<TemplateDefinition> _templates = new();
    readonly ObservableCollection<VisualTemplateAssignment> _assignments = new();
    ICollectionView? _assignmentView;
    bool _assignmentScheduleDirty;
    bool _hourTemplatesDirty;
    bool _musicBlocksDirty;
    bool _loadingHourTemplateEditor;
    readonly ObservableCollection<MusicBlockTemplate> _musicBlocks = new();
    int _selectedMusicTemplateBlock = 1;
    readonly ObservableCollection<HourTemplateModel> _hourTemplates = new();
    readonly ObservableCollection<RuleTreeItem> _ruleGroups = new();
    readonly ObservableCollection<ReportMetric> _reportRows = new();
    readonly ObservableCollection<PathMapping> _pathMappings = new();
    readonly ObservableCollection<TothProfile> _tothProfiles = new();
    readonly ObservableCollection<TuneOfWeekProfile> _tuneProfiles = new();
    readonly ObservableCollection<JinglePlanningProfile> _jingleProfiles = new();
    readonly ObservableCollection<TemplateReferenceChoice> _jingleSelectedChoices = new();
    readonly ObservableCollection<RankedList> _rankedLists = new();
    readonly ObservableCollection<RankedListEntry> _rankingView = new();
    readonly ObservableCollection<UserAccount> _users = new();
    readonly ObservableCollection<SpotifyTrackInfo> _spotifyResults = new();
    readonly ObservableCollection<RankingMatchCandidate> _rankingCandidates = new();
    readonly ObservableCollection<SpotifyTrackInfo> _rankingSpotifyResults = new();
    List<BulkSongState>? _lastBulkSongStates;
    Point _databaseDragStartPoint;
    bool _databaseDragArmed;
    readonly UserStore _userStore = new();
    readonly SpotifyLookupService _spotifyService = new();
    readonly MusicBrainzLookupService _musicBrainzService = new();
    readonly LastFmLookupService _lastFmService = new();
    readonly DiscogsLookupService _discogsService = new();
    readonly UserAccount _currentUser;
    Window? _detachedMixWindow;
    bool _mixCursorDragging;
    bool _mixPreviewPaused;
    readonly ObservableCollection<Song> _djSongResults = new();
    PlaylistItem? _djSelectedItem;
    RankedList? _activeRankedList;
    readonly Dictionary<DateTime, List<HourBlock>> _periodPlans = new();
    // Elk station bewaart zijn eigen geplande dagen. De bestaande _periodPlans-collectie
    // blijft de actieve werkset, zodat alle bestaande plannerfuncties ongewijzigd kunnen werken.
    readonly Dictionary<string, Dictionary<DateTime, List<HourBlock>>> _periodPlansByStation = new(StringComparer.OrdinalIgnoreCase);
    string _activeStationContext = "Alle zenders";
    bool _switchingStationContext;
    bool _databaseReloadInProgress;
    readonly Dictionary<string, List<Song>> _databaseFolderIndex = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<long, List<Song>> _databaseFolderIdIndex = new();
    readonly Dictionary<long, Song> _songById = new();
    readonly Dictionary<string, List<(DateTime When, string Station)>> _artistHistoryIndex = new(StringComparer.OrdinalIgnoreCase);
    readonly DispatcherTimer _databaseSearchTimer = new() { Interval = TimeSpan.FromMilliseconds(220) };
    readonly DispatcherTimer _databaseSelectionTimer = new() { Interval = TimeSpan.FromMilliseconds(90) };
    readonly DispatcherTimer _databaseGridRefreshTimer = new() { Interval = TimeSpan.FromMilliseconds(350) };
    Song? _pendingDatabaseDetailSong;
    bool _databaseFolderIndexDirty;
    bool _refreshingFolderTree;
    ListCollectionView? _musicBlocksStationView;
    ListCollectionView? _hourTemplatesStationView;
    ListCollectionView? _tothProfilesStationView;
    ListCollectionView? _tuneProfilesStationView;
    ListCollectionView? _jingleProfilesStationView;
    bool _buildingPeriod;
    // 1.4.49: vorige volledige dagen worden tijdens periodeplanning één keer per dag
    // samengevoegd. Zonder deze cache liep iedere playlistpositie opnieuw door alle
    // reeds geplande dagen, waardoor dag 2+ disproportioneel duur werd.
    DateTime? _periodHistoryCacheDate;
    readonly Dictionary<string, List<PlaylistItem>> _periodHistoryByStation = new(StringComparer.OrdinalIgnoreCase);
    PlaylistItem? _mixItemA;
    PlaylistItem? _mixItemB;
    PlaylistItem? _mixSelectedItem;
    readonly ObservableCollection<MixMarkerRow> _mixMarkers = new();
    readonly ObservableCollection<PlaylistItem> _mixScopeItems = new();
    bool _mixSelectionScope;
    bool _openingMixSelection;
    readonly Stack<List<MixSnapshot>> _mixUndo = new();
    readonly Stack<List<MixSnapshot>> _mixRedo = new();
    double _mixPixelsPerSecond = 8;
    double _dbWaveformPixelsPerSecond = 8;
    bool _dbWaveformFitAll = true;
    bool _updatingDbWaveformZoomUi;
    double _mixCursorSeconds;
    int _mixTransitionIndex;
    readonly ObservableCollection<RuleKindChoice> _ruleChoices = new();
    readonly ObservableCollection<TemplateReferenceChoice> _templateReferenceChoices = new();
    readonly string[] _hourElementTypes = { "Muziekblok", "Specifiek item", "Random uit map", "Lijstpositie", "Hookoverzicht", "Coming up hook", "Advertising", "Regional", "Nieuws extern", "Opgenomen show", "Extern audio", "Nieuws", "Commando", "TOTH", "Jingle", "Promo", "Voicetrack", "Subplaylist", "Wachttijd" };
    readonly string[] _libraryItemTypes = { "Muziek", "Jingle", "Sweeper", "Promo", "Imaging", "Commercial", "Nieuws", "Voice track", "Bed", "Overig" };
    readonly string[] _ruleModes = { "Onbreekbaar", "Breekbaar 1", "Breekbaar 2", "Optimum doel" };
    readonly string[] _metadataRuleFields = { "", "Taal", "Genre", "Mood", "Era", "Gender", "Energie", "BPM", "Jaar", "Populariteit", "Soundcode", "Categorie", "Type", "Artiestgroep", "Titelgroep", "ISRC", "Last.fm listeners", "Last.fm plays", "Last.fm tags", "Discogs land", "Discogs label", "Discogs genre", "Discogs stijl", "Duur seconden", "Prioriteit" };
    readonly MediaPlayer _player = new(); // veilige WPF fallback voor database/legacy preview
    readonly BassAudioPlayer197 _bassDatabasePlayer = new();
    bool _databaseUsingBass;
    string _bassAuditionFallbackReason = "";
    readonly MediaPlayer _mixPlayerA = new();
    readonly MediaPlayer _mixPlayerB = new();
    readonly Stopwatch _mixTransitionClock = new();
    readonly MultitrackPreviewEngine _multitrackPreview = new();
    bool _mixDualPreview;
    bool _mixPlayerBStarted;
    double _mixDualAStartSeconds;
    double _mixDualBDelaySeconds;
    double _mixDualPreviewLengthSeconds;
    DateTime _mixDualTimelineStart;
    readonly DispatcherTimer _playheadTimer = new() { Interval = TimeSpan.FromMilliseconds(600) };
    double _playheadSeconds;
    bool _updatingHourElementEditor;
    string _openedAudioPath = "";
    double? _pendingSeekSeconds;
    bool _playWhenMediaOpened;
    sealed class WaveformData
    {
        public required float[] LeftMin { get; init; }
        public required float[] LeftMax { get; init; }
        public required float[] RightMin { get; init; }
        public required float[] RightMax { get; init; }
        public int Channels { get; init; }
        public double DurationSeconds { get; init; }
        public int Length => LeftMin.Length;
    }

    // 1.4.49: één geïndexeerde snapshot per playlistpositie. Alle regels blijven
    // identiek, maar kandidaatcontroles hoeven op dag 2+ niet telkens opnieuw de
    // volledige reeds geplande periode af te lopen. Dit is vooral belangrijk voor
    // artiestcollaboraties, songrust en max-per-uur/dag-regels.
    sealed class PlanningFastSnapshot
    {
        public required IReadOnlyList<PlaylistItem> Previous { get; init; }
        public required IReadOnlyList<(PlaylistItem Item, Song Song)> PreviousMusic { get; init; }
        public IReadOnlyList<(PlaylistItem Item, Song Song)> ThisHourMusic { get; set; } = Array.Empty<(PlaylistItem Item, Song Song)>();
        public required DateTime When { get; init; }
        public Dictionary<long, List<PlaylistItem>> BySong { get; } = new();
        public Dictionary<string, DateTime> LatestArtist { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, HashSet<PlaylistItem>> ArtistItemsThisHour { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, DateTime> LatestArtistGroup { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, DateTime> LatestTitleGroup { get; } = new(StringComparer.OrdinalIgnoreCase);

        public IReadOnlyList<PlaylistItem> ItemsForSong(long songId)
            => BySong.TryGetValue(songId, out var items) ? items : Array.Empty<PlaylistItem>();

        public bool HasSongEver(long songId) => BySong.ContainsKey(songId);

        public bool HasSongWithin(long songId, DateTime when, double minutes)
        {
            if (!BySong.TryGetValue(songId, out var items)) return false;
            for (var i = items.Count - 1; i >= 0; i--)
            {
                var delta = (when - items[i].Start).TotalMinutes;
                if (delta < 0) continue;
                if (delta < minutes) return true;
                break;
            }
            return false;
        }

        public int SongCountThisHour(long songId, DateTime when)
        {
            if (!BySong.TryGetValue(songId, out var items)) return 0;
            var start = when.Date.AddHours(when.Hour);
            var end = start.AddHours(1);
            var count = 0;
            for (var i = items.Count - 1; i >= 0; i--)
            {
                if (items[i].Start < start) break;
                if (items[i].Start < end) count++;
            }
            return count;
        }

        public int SongCountToday(long songId, DateTime when)
        {
            if (!BySong.TryGetValue(songId, out var items)) return 0;
            var day = when.Date;
            var count = 0;
            for (var i = items.Count - 1; i >= 0; i--)
            {
                if (items[i].Start.Date < day) break;
                if (items[i].Start.Date == day) count++;
            }
            return count;
        }

        public bool ArtistWithin(string? artist, DateTime when, double minutes)
        {
            foreach (var participant in ArtistIdentityService.ParticipantKeys(artist))
                if (LatestArtist.TryGetValue(participant, out var last) && (when - last).TotalMinutes < minutes)
                    return true;
            return false;
        }

        public int ArtistCountThisHour(string? artist)
        {
            HashSet<PlaylistItem>? unique = null;
            foreach (var participant in ArtistIdentityService.ParticipantKeys(artist))
            {
                if (!ArtistItemsThisHour.TryGetValue(participant, out var items)) continue;
                unique ??= new HashSet<PlaylistItem>();
                unique.UnionWith(items);
            }
            return unique?.Count ?? 0;
        }

        public bool ArtistGroupWithin(string? group, DateTime when, double minutes)
            => !string.IsNullOrWhiteSpace(group) && LatestArtistGroup.TryGetValue(group, out var last) && (when - last).TotalMinutes < minutes;

        public bool TitleGroupWithin(string? group, DateTime when, double minutes)
            => !string.IsNullOrWhiteSpace(group) && LatestTitleGroup.TryGetValue(group, out var last) && (when - last).TotalMinutes < minutes;
    }

    sealed class CandidateScoreResult
    {
        public required Song Song { get; init; }
        public double Score { get; init; }
    }

    readonly Dictionary<long, WaveformData> _waveformCache = new();
    CancellationTokenSource? _waveformCts;
    CancellationTokenSource? _planningCts;
    DateTime _lastPlanningUiRefreshUtc = DateTime.MinValue;
    System.Diagnostics.ProcessPriorityClass? _previousPlanningPriority;
    DateTime _planningStartedAt;
    readonly StringBuilder _bulkPlanningLogBuffer = new();
    bool _bulkPlanningLogEnabled;
    bool _bulkPlanningLogTruncated;
    PlaylistItem? _mixDragItem;
    Canvas? _mixDragVisual;
    Point _mixDragStartPoint;
    DateTime _mixDragOriginalStart;
    bool _mixDragging;
    readonly Dictionary<PlaylistItem, DateTime> _mixDragFollowerOriginalStarts = new();
    PlaylistItem? _mixPreviewItem;
    bool _mixPreviewActive;
    WpfLine? _mixCursorVisual;
    System.Windows.Shapes.Rectangle? _mixCursorHitVisual;
    TextBlock? _mixCursorLabel;
    DateTime _lastMixCursorRender = DateTime.MinValue;
    DateTime _lastMixCursorUiUpdate = DateTime.MinValue;
    DateTime _lastMixCursorAutoScroll = DateTime.MinValue;
    bool _mixCursorAnimationActive;
    double _mixCursorAnimationEndSeconds;
    Song? _selectedSong;
    bool _loadingSong;
    bool _databaseAudioPlaying;
    int _databasePlayheadTick;
    WpfLine? _databasePlayheadVisual;
    TextBlock? _databasePlayheadTextVisual;
    DateTime PlanningDate => PlanningDatePicker.SelectedDate ?? DateTime.Today;
    string CurrentStation => StationBox.SelectedItem?.ToString() ?? "Alle zenders";
    ProjectSettings _settings = new();

    bool _windowShutdownPrepared1530;

    void MainWindow_Rendering1530(object? sender, EventArgs e)
    {
        if (_windowShutdownPrepared1530 || _planningWorkerShutdown1516) return;
        UpdateDatabaseRealtimePlayhead();
        if (!_mixPreviewActive) return;
        var now = DateTime.UtcNow;
        if ((now - _lastMixCursorRender).TotalMilliseconds < 1000) return;
        _lastMixCursorRender = now;
        if (_multitrackPreview.IsPlaying)
        {
            _mixCursorSeconds = _multitrackPreview.TimelinePositionSeconds;
            if (!_mixCursorAnimationActive) UpdateMixCursorVisual(false);
        }
        else if (_mixDualPreview) UpdateDualMixPreview();
        else if (_player.Source is not null) UpdateMixPlaybackCursor();
    }

    void PrepareWindowShutdown1530()
    {
        if (_windowShutdownPrepared1530) return;
        _windowShutdownPrepared1530 = true;
        // Stop all render/timer callbacks before WPF tears down HwndTarget. This specifically
        // avoids late UpdateWindowSettings/render work after a hidden Server Client is closing.
        try { CompositionTarget.Rendering -= MainWindow_Rendering1530; } catch { }
        try { _playheadTimer.Stop(); } catch { }
        try { _databaseSearchTimer.Stop(); } catch { }
        try { _databaseSelectionTimer.Stop(); } catch { }
        try { _databaseGridRefreshTimer.Stop(); } catch { }
        try { StopMixCursorAnimation(); } catch { }
        try { StopDatabaseRealtimeCursor(false); } catch { }
        try { _multitrackPreview.Stop(); } catch { }
        try { _bassDatabasePlayer.Stop(); } catch { }
        try { _player.Stop(); } catch { }
    }

    public MainWindow(UserAccount currentUser)
    {
        _currentUser = currentUser;
        InitializeComponent();
        Title = $"{AppVersion1544.ProductLabel} – Radio Scheduling";
        InitializeLocalProfile1510();
        InitializeFastSession1515();
        InitializeQualityOfLife();
        ItemTypeEdit.ItemsSource = _libraryItemTypes;
        _databaseSearchTimer.Tick += (_, _) =>
        {
            _databaseSearchTimer.Stop();
            ApplyDatabaseFilter();
        };
        _databaseSelectionTimer.Tick += async (_, _) =>
        {
            _databaseSelectionTimer.Stop();
            var song = _pendingDatabaseDetailSong;
            if (song is null || !ReferenceEquals(song, _selectedSong)) return;
            try
            {
                RefreshSongEditorialPanel(song);
                await LoadWaveformForSelectedSongAsync();
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { AudioStatusText.Text = "Detailweergave kon niet worden geladen: " + ex.Message; }
        };
        _databaseGridRefreshTimer.Tick += (_, _) =>
        {
            _databaseGridRefreshTimer.Stop();
            if (_databaseFolderIndexDirty)
            {
                RebuildDatabaseIndexes();
                _databaseFolderIndexDirty = false;
            }
            try
            {
                CommitDatabaseGridEdit();
                DatabaseSongsGrid.Items.Refresh();
            }
            catch (InvalidOperationException)
            {
                // WPF kan nog één edit-transactie afronden. Probeer rustig opnieuw i.p.v. de UI te blokkeren.
                _databaseGridRefreshTimer.Start();
            }
        };
        EnsureWaveformCacheVersion();
        InitializeAdvancedPlanning();
        InitializeExternalItems1504();
        InitializeMmdSync142();
        InitializeSeasonPlanning182();
        InitializeUi184();
        Loaded += (_, _) => InitializeUniversalPanelWorkspaces175();
        Loaded += (_, _) => RefreshBassRuntimeStatus198(false);
        MainTabs.SelectionChanged += (_, _) => InitializeUniversalPanelWorkspaces175();
        PreviewKeyDown += MainWindow_PreviewKeyDown;
        _multitrackPreview.PlaybackStopped += (_, _) => Dispatcher.BeginInvoke(() =>
        {
            _mixCursorSeconds = _multitrackPreview.TimelinePositionSeconds;
            StopMixCursorAnimation();
            _mixPreviewActive = false;
            UpdateMixCursorVisual(false);
            MixStatusText.Text = $"Multitrack-preview klaar • Engine: {_multitrackPreview.BackendName}"
                + (string.IsNullOrWhiteSpace(_multitrackPreview.LastBassFallbackReason) ? "" : $" • BASS-fout: {_multitrackPreview.LastBassFallbackReason}");
        });
        LoadUsersAndPermissions();
        SpotifyResultsBox.ItemsSource = _spotifyResults;
        RankingCandidatesList.ItemsSource = _rankingCandidates;
        RankingSpotifyResultsList.ItemsSource = _rankingSpotifyResults;
        _playheadTimer.Tick += (_, _) =>
        {
            if (!_databaseAudioPlaying) return;
            if (_databaseUsingBass && !_bassDatabasePlayer.HasStream) return;
            if (!_databaseUsingBass && _player.Source is null) return;
            // De timer is alleen nog een trage audio-klokcorrectie/statusupdate.
            // De zichtbare cursor zelf loopt op CompositionTarget.Rendering en raakt
            // de zware waveformlaag dus nooit aan.
            SyncDatabaseRealtimeCursorFromPlayer();
            _databasePlayheadTick++;
            if (_databasePlayheadTick % 2 == 0) UpdatePlaybackStatus();
        };
        _playheadTimer.Start();
        CompositionTarget.Rendering += MainWindow_Rendering1530;
        Closing += (_, _) => PrepareWindowShutdown1530();
        _bassDatabasePlayer.PlaybackEnded += (_, _) => Dispatcher.BeginInvoke(() =>
        {
            if (!_databaseUsingBass) return;
            _databaseAudioPlaying = false;
            _playheadSeconds = _bassDatabasePlayer.DurationSeconds;
            StopDatabaseRealtimeCursor(false);
            UpdateDatabasePlayheadOverlay(false);
            UpdatePlaybackStatus("Klaar");
        });
        _player.MediaOpened += (_, _) =>
        {
            if (_databaseUsingBass) return;
            if (_selectedSong is not null && _selectedSong.Duration <= TimeSpan.Zero && _player.NaturalDuration.HasTimeSpan)
                _selectedSong.Duration = _player.NaturalDuration.TimeSpan;
            if (_pendingSeekSeconds.HasValue)
            {
                var total = _player.NaturalDuration.HasTimeSpan ? _player.NaturalDuration.TimeSpan.TotalSeconds : Math.Max(0, _selectedSong?.Duration.TotalSeconds ?? 0);
                var safe = total > 0 ? Math.Clamp(_pendingSeekSeconds.Value, 0, total) : Math.Max(0, _pendingSeekSeconds.Value);
                _player.Position = TimeSpan.FromSeconds(safe);
                _playheadSeconds = safe;
                _pendingSeekSeconds = null;
            }
            if (_playWhenMediaOpened)
            {
                _playWhenMediaOpened = false;
                _databaseAudioPlaying = true;
                _player.Play();
            }
            if (_databaseAudioPlaying) StartDatabaseRealtimeCursor(_playheadSeconds);
            DrawWaveformMarkers();
            UpdatePlaybackStatus();
        };
        _player.MediaFailed += (_, args) =>
        {
            if (_databaseUsingBass) return;
            _pendingSeekSeconds = null;
            _playWhenMediaOpened = false;
            _databaseAudioPlaying = false;
            StopDatabaseRealtimeCursor(false);
            AudioStatusText.Text = "Audio kon niet worden geopend: " + (args.ErrorException?.Message ?? "onbekende fout");
        };
        _player.MediaEnded += (_, _) =>
        {
            if (_databaseUsingBass) return;
            _databaseAudioPlaying = false;
            StopDatabaseRealtimeCursor(true);
            if (_mixPreviewActive && MixLoopCheck?.IsChecked == true && _mixPreviewItem is not null)
            {
                PreviewMixItemAt(_mixPreviewItem, 0);
                return;
            }
            _mixPreviewActive = false;
        };
        PlanningDatePicker.SelectedDate = DateTime.Today;
        UpdateWorkDateDisplay();
        StationBox.Items.Add("Alle zenders"); StationBox.SelectedIndex = 0;
        DatabaseSongsGrid.ItemsSource = _songs;
        HoursGrid.ItemsSource = _hours;
        TrafficGrid.ItemsSource = _traffic;
        _musicBlocksStationView = new ListCollectionView(_musicBlocks);
        _musicBlocksStationView.Filter = item => item is MusicBlockTemplate; // 1.4.6: templates are a shared library; station isolation is enforced by assignments/playlists.
        MusicBlocksList.ItemsSource = _musicBlocksStationView;
        _hourTemplatesStationView = new ListCollectionView(_hourTemplates);
        _hourTemplatesStationView.Filter = item => item is HourTemplateModel; // 1.4.6: templates are reusable across stations.
        HourTemplatesList.ItemsSource = _hourTemplatesStationView;
        _assignmentView = CollectionViewSource.GetDefaultView(_assignments);
        _assignmentView.Filter = AssignmentMatchesSelectedStation;
        AssignmentsGrid.ItemsSource = _assignmentView;
        ReportsGrid.ItemsSource = _reportRows;
        StationsList.ItemsSource = _stations;
        InitializePlaylistCoverage196();
        BuildRuleChoices();
        RuleKindColumn.ItemsSource = _ruleChoices;
        RuleScopeColumn.ItemsSource = Enum.GetValues(typeof(RuleScope));
        RuleModeColumn.ItemsSource = _ruleModes;
        RuleMetadataFieldColumn.ItemsSource = _metadataRuleFields;
        RuleAppliesToColumn.ItemsSource = new[] { "Song", "Jingle", "Sweeper", "Imaging", "Promo", "Voicetrack", "Nieuws", "Commercial", "Commando", "Alle" };
        InitializeRuleStations170();
        HourElementTypeBox.ItemsSource = _hourElementTypes;
        HourMusicBlockNumberBox.ItemsSource = Enumerable.Range(1, 20).ToList();
        HourTimingColumn.ItemsSource = new[] { "Vrij", "Volgorde", "Soft", "Hard", "Backtime" };
        RuleCatalogCategoryBox.SelectedIndex = 0;
        RuleCatalogList.ItemsSource = _ruleChoices;
        PathMappingsGrid.ItemsSource = _pathMappings;
        _tothProfilesStationView = new ListCollectionView(_tothProfiles);
        _tothProfilesStationView.Filter = item => item is TothProfile profile && ProfileMatchesStation(profile.Station, CurrentStation);
        TothProfilesList.ItemsSource = _tothProfilesStationView;
        _tuneProfilesStationView = new ListCollectionView(_tuneProfiles);
        _tuneProfilesStationView.Filter = item => item is TuneOfWeekProfile profile && ProfileMatchesStation(profile.Station, CurrentStation);
        TuneProfilesList.ItemsSource = _tuneProfilesStationView;
        _jingleProfilesStationView = new ListCollectionView(_jingleProfiles);
        _jingleProfilesStationView.Filter = item => item is JinglePlanningProfile profile && JingleProfileMatchesStationView(profile, CurrentStation);
        JingleProfilesList.ItemsSource = _jingleProfilesStationView;
        RankingListsList.ItemsSource = _rankedLists;
        RankingEntriesGrid.ItemsSource = _rankingView;
        DjSongResults.ItemsSource = _djSongResults;
        DjHourBox.ItemsSource = _hours;
        PeriodStartPicker.SelectedDate = DateTime.Today;
        PeriodEndPicker.SelectedDate = DateTime.Today.AddDays(6);
        TrafficStartPicker.SelectedDate = DateTime.Today;
        TrafficEndPicker.SelectedDate = DateTime.Today.AddDays(6);
        RankingPeriodStartPicker.SelectedDate = DateTime.Today;
        RankingPeriodEndPicker.SelectedDate = DateTime.Today.AddDays(4);
        ChartBroadcastDatePicker.SelectedDate = DateTime.Today;
        ChartBroadcastEndDatePicker.SelectedDate = DateTime.Today.AddDays(4);
        UpdateChartWeekPeriodText(DateTime.Today, DateTime.Today.AddDays(4));
        RankingSortBox.SelectedIndex = 0;
        MixHourBox.ItemsSource = _hours;
        MixMarkersGrid.ItemsSource = _mixMarkers;
        MixCurveBox.SelectedIndex = 0;
        TothTypeBox.SelectedIndex = 0;
        TothEnabledCheck.IsChecked = true;
        TothLockedCheck.IsChecked = true;
        JingleModeBox.SelectedIndex = 0;
        BuildDefaults();
        RefreshExternalItemsUi1504();
        InitializePerformanceControls();
        SpotifyClientIdEdit.Text = _settings.SpotifyClientId;
        SpotifyClientSecretEdit.Password = _settings.SpotifyClientSecret;
        MusicBrainzContactEdit.Text = _settings.MusicBrainzContact;
        DiscogsTokenEdit.Password = _settings.DiscogsToken;
        LastFmApiKeyEdit.Text = _settings.LastFmApiKey;
        LastFmSharedSecretEdit.Password = _settings.LastFmSharedSecret;
        AutoOpenLastProjectCheck.IsChecked = _settings.AutoOpenLastProject;
        AutoSaveProjectOnCloseCheck.IsChecked = _settings.AutoSaveProjectOnClose;
        BackupProjectOnCloseCheck.IsChecked = _settings.BackupProjectOnClose;
        ExportPeriodStartPicker.SelectedDate = _settings.MairListExportPeriodStart ?? DateTime.Today;
        ExportPeriodEndPicker.SelectedDate = _settings.MairListExportPeriodEnd ?? _settings.MairListExportPeriodStart ?? DateTime.Today.AddDays(6);
        ApprovalPeriodStartPicker.SelectedDate = PeriodStartPicker.SelectedDate ?? DateTime.Today;
        ApprovalPeriodEndPicker.SelectedDate = PeriodEndPicker.SelectedDate ?? DateTime.Today.AddDays(6);
        ExportApprovedOnlyCheck.IsChecked = _settings.MairListExportApprovedOnly;
        if (!string.IsNullOrWhiteSpace(_settings.AutomaticBackupFolder)) BackupFolderEdit.Text = _settings.AutomaticBackupFolder;
        InitializeStorageSettings1503();
        TransitionTypeBox.SelectedIndex = 0;
        RefreshTemplateChoices();
        RebuildDatabaseIndexes();
        RefreshFolderTree();
        InitializeRankingLibraryV1433();
        InitializeJingleFolderBrowserV1458();
        BuildDay();
        InitializeRemoteClient1505();
    }

    void BuildRuleChoices()
    {
        _ruleChoices.Clear();
        void Add(RuleKind kind, string label, string unit, string explanation) => _ruleChoices.Add(new RuleKindChoice(kind, label, unit, explanation));
        Add(RuleKind.MinimumArtistSeparation, "Minimumafstand artiest", "minuten", "Hoe lang dezelfde artiest niet opnieuw mag spelen.");
        Add(RuleKind.MinimumTitleSeparation, "Minimumafstand titel", "minuten", "Hoe lang exact dezelfde titel niet opnieuw mag spelen.");
        Add(RuleKind.MinimumTrackSeparationInFolder, "Minimumafstand individuele track uit map", "minuten", "Geeft elke afzonderlijke track binnen de gekozen map zijn eigen rusttijd. Voorbeeld: scope Map = HIT en waarde 240 betekent dat dezelfde hit maximaal één keer per vier uur terugkomt.");
        Add(RuleKind.MinimumArtistGroupSeparation, "Minimumafstand artiestgroep", "minuten", "Spreiding voor samenhorende artiestnamen of aliassen.");
        Add(RuleKind.MinimumTitleGroupSeparation, "Minimumafstand titelgroep", "minuten", "Spreiding voor remixes en alternatieve versies van dezelfde song.");
        Add(RuleKind.MinimumCategorySeparation, "Minimumafstand categorie", "minuten", "Voorkomt dat dezelfde categorie te snel terugkomt.");
        Add(RuleKind.MinimumSoundCodeSeparation, "Minimumafstand soundcode", "minuten", "Spreiding tussen songs met dezelfde soundcode.");
        Add(RuleKind.MinimumMoodSeparation, "Minimumafstand mood", "minuten", "Spreiding tussen dezelfde moods.");
        Add(RuleKind.MinimumGenreSeparation, "Minimumafstand genre", "minuten", "Spreiding tussen hetzelfde genre.");
        Add(RuleKind.MinimumEraSeparation, "Minimumafstand era", "minuten", "Spreiding tussen hetzelfde tijdperk.");
        Add(RuleKind.CrossStationSeparation, "Cross-stationafstand", "minuten", "Voorkomt dezelfde song te kort na elkaar op twee stations.");
        Add(RuleKind.MaximumSameCategoryInRow, "Maximaal dezelfde categorie na elkaar", "aantal", "Beperkt opeenvolgende songs uit dezelfde categorie.");
        Add(RuleKind.MaximumSameGenderInRow, "Maximaal hetzelfde stemtype na elkaar", "aantal", "Afwisseling man, vrouw, groep of instrumentaal.");
        Add(RuleKind.AvoidSameGenderInRow, "Vermijd hetzelfde stemtype na elkaar", "aan/uit", "Strenge één-op-één afwisseling: blokkeert een kandidaat met hetzelfde stemtype als de vorige song.");
        Add(RuleKind.MaximumSameTempoInRow, "Maximaal hetzelfde tempo na elkaar", "aantal", "Voorkomt een te vlakke tempospreiding.");
        Add(RuleKind.MaximumSameEnergyInRow, "Maximaal dezelfde energie na elkaar", "aantal", "Voorkomt te veel songs met hetzelfde energieniveau.");
        Add(RuleKind.MaximumSameEraInRow, "Maximaal hetzelfde era na elkaar", "aantal", "Beperkt opeenvolgende songs uit hetzelfde tijdperk.");
        Add(RuleKind.MaximumSameGenreInRow, "Maximaal hetzelfde genre na elkaar", "aantal", "Beperkt opeenvolgende songs uit hetzelfde genre.");
        Add(RuleKind.MaximumArtistPlaysPerHour, "Maximaal plays artiest per uur", "aantal", "Maximum aantal songs van dezelfde artiest binnen één uur.");
        Add(RuleKind.MaximumCategoryPlaysPerHour, "Maximaal plays categorie per uur", "aantal", "Maximum aantal posities van dezelfde categorie binnen één uur.");
        Add(RuleKind.MaximumSlowSongsPerHour, "Maximaal trage songs per uur", "aantal", "Beperkt het aantal trage songs.");
        Add(RuleKind.MaximumNewSongsPerHour, "Maximaal nieuwe songs per uur", "aantal", "Beperkt het aantal zeer nieuwe tracks.");
        Add(RuleKind.CategoryRotationTarget, "Doelrotatie categorie", "minuten", "Gewenste gemiddelde terugkeertijd van een categorie.");
        Add(RuleKind.CategoryExposureTarget, "Categorie-exposure", "percentage", "Gewenst aandeel van een categorie in de planning.");
        Add(RuleKind.SongRotationTarget, "Doelrotatie song", "minuten", "Gewenste terugkeertijd van individuele songs.");
        Add(RuleKind.HourRotationBalance, "Uurspreiding", "score", "Verdeelt een song over verschillende uren van de dag.");
        Add(RuleKind.DayRotationBalance, "Dagspreiding", "score", "Verdeelt een song over verschillende dagdelen.");
        Add(RuleKind.WeekdayRotationBalance, "Weekdagspreiding", "score", "Verdeelt een song over verschillende weekdagen.");
        Add(RuleKind.EnergyTarget, "Energiedoel", "1-5", "Gewenst energieniveau op deze positie of in dit dagdeel.");
        Add(RuleKind.EnergyFlow, "Energieverloop", "score", "Beloont vloeiende energieovergangen.");
        Add(RuleKind.TempoFlow, "Tempoverloop", "score", "Beloont vloeiende tempo-overgangen.");
        Add(RuleKind.MoodFlow, "Moodverloop", "score", "Beloont gewenste moodafwisseling.");
        Add(RuleKind.GenderBalance, "Stemtypebalans", "percentage", "Gewenste verhouding man, vrouw, groep en instrumentaal.");
        Add(RuleKind.EraBalance, "Era-balans", "percentage", "Gewenste verhouding tussen tijdperken.");
        Add(RuleKind.GenreBalance, "Genrebalans", "percentage", "Gewenste verhouding tussen genres.");
        Add(RuleKind.DaypartRestriction, "Dagdeelbeperking", "uur", "Staat songs of categorieën alleen in bepaalde uren toe.");
        Add(RuleKind.WeekdayRestriction, "Weekdagbeperking", "dag", "Staat songs of categorieën alleen op bepaalde dagen toe.");
        Add(RuleKind.StartDateRestriction, "Geldig vanaf datum", "datum", "Song/categorie mag pas vanaf de ingestelde kalenderdatum worden gepland.");
        Add(RuleKind.EndDateRestriction, "Geldig tot datum", "datum", "Song/categorie mag na de ingestelde kalenderdatum niet meer automatisch worden gepland.");
        Add(RuleKind.MaximumSongDuration, "Maximale songduur", "seconden", "Weert songs die langer zijn dan de ingestelde duur.");
        Add(RuleKind.MinimumSongDuration, "Minimale songduur", "seconden", "Weert songs die korter zijn dan de ingestelde duur.");
        Add(RuleKind.ProtectFixedTime, "Vast tijdstip beschermen", "seconden", "Beschermt nieuws, reclame en andere hard-timed items.");
        Add(RuleKind.BacktimeToNextAnchor, "Backtime naar volgend anker", "seconden", "Kiest songs op basis van resterende tijd.");
        Add(RuleKind.HourBoundary, "Uurgrens", "minuut", "Forceert de overgang naar het volgende uur.");
        Add(RuleKind.RequireFolder, "Verplichte map", "map", "Song moet in de gekozen map zitten.");
        Add(RuleKind.ExcludeFolder, "Uitgesloten map", "map", "Song mag niet in de gekozen map zitten.");
        Add(RuleKind.RequireAttribute, "Kenmerk verplicht", "kenmerk", "Kandidaat moet de opgegeven metadata-/attribuutwaarde bevatten.");
        Add(RuleKind.ExcludeAttribute, "Kenmerk uitsluiten", "kenmerk", "Kandidaat met de opgegeven metadata-/attribuutwaarde wordt geweerd.");
        Add(RuleKind.AvoidRecentlySkipped, "Recent overgeslagen vermijden", "minuten", "Geeft een tijdelijke blokkering/straf aan songs die in de historiek als skipped/overgeslagen zijn gemarkeerd.");
        Add(RuleKind.PreferLeastRested, "Voorkeur langst niet gespeeld", "score", "Geeft meer punten aan songs met de meeste rust.");
        Add(RuleKind.PreferHighestPriority, "Voorkeur hoogste prioriteit", "score", "Geeft meer punten aan hoge prioriteiten.");
        Add(RuleKind.PreferTargetTurnover, "Voorkeur doelturnover", "score", "Kiest kandidaten die het dichtst bij hun doelrotatie zitten.");
        Add(RuleKind.PreventAdjacentVersions, "Geen versies naast elkaar", "aan/uit", "Voorkomt remix, edit en origineel naast elkaar.");
        Add(RuleKind.PreventDuplicateAudio, "Geen dubbel audiobestand", "aan/uit", "Voorkomt dat hetzelfde bestand dubbel gepland wordt.");
        Add(RuleKind.PacketSeparation, "Songpacket-spreiding", "minuten", "Spreiding voor songs in hetzelfde packet.");
        Add(RuleKind.AlternateCategoryFallback, "Alternatieve categorie", "prioriteit", "Bepaalt wanneer een alternatieve categorie gebruikt mag worden.");
        Add(RuleKind.MinimumSongRest, "Minimum song rest", "minuten", "Minimale rusttijd voor dezelfde song voordat hij opnieuw kandidaat mag zijn.");
        Add(RuleKind.MaximumSongRest, "Maximum song rest", "minuten", "Waarschuwt of bevoordeelt songs die te lang niet gespeeld zijn.");
        Add(RuleKind.MaximumPlaysPerDay, "Maximum plays per dag", "aantal", "Beperkt het aantal draaibeurten van een song binnen één kalenderdag.");
        Add(RuleKind.DayOffsetWindow, "Dag-offsetvenster", "uren", "Verschuift draaibeurten tussen opeenvolgende dagen naar een ander uurgebied.");
        Add(RuleKind.SlidingDayOffsetWindow, "Glijdend dag-offsetvenster", "uren", "Voorkomt dat songs dag na dag rond hetzelfde tijdstip terugkomen.");
        Add(RuleKind.PlayOffsetWindow, "Play-offsetvenster", "minuten", "Beschermt de spreiding rond eerdere draaibeurten.");
        Add(RuleKind.ShiftRotation, "Shiftrotatie", "score", "Verdeelt songs evenwichtig over ochtend, dag, avond en nacht.");
        Add(RuleKind.HourPositionKick, "Uurpositieverschuiving", "minuten", "Voorkomt dat een song steeds op dezelfde positie binnen het uur draait.");
        Add(RuleKind.ArtistKeywordSeparation, "Artiest-keyword separation", "minuten", "Spreiding op basis van meerdere artiestnamen en aliassen.");
        Add(RuleKind.TitleKeywordSeparation, "Titel-keyword separation", "minuten", "Spreiding op basis van woorden of versiegroepen in titels.");
        Add(RuleKind.AlbumSeparation, "Albumseparation", "minuten", "Voorkomt tracks van hetzelfde album te kort na elkaar.");
        Add(RuleKind.BpmSegueProtection, "BPM segue protection", "BPM", "Beperkt te grote temposprongen tussen opeenvolgende songs.");
        Add(RuleKind.SoundCodeSegueProtection, "Soundcode segue protection", "code", "Blokkeert ongewenste combinaties van soundcodes in een overgang.");
        Add(RuleKind.QuarterHourExposure, "Kwartier-exposure", "percentage", "Verdeelt categorieën en kenmerken over de vier kwartieren van een uur.");
        Add(RuleKind.ShiftExposure, "Shift-exposure", "percentage", "Bewaakt de verdeling over dagdelen of shifts.");
        Add(RuleKind.RadialSpread, "Radiale uurspreiding", "score", "Beloont songs die lang niet rond hetzelfde uur gespeeld zijn.");
        Add(RuleKind.OptimumSongRest, "Optimum song rest", "gewicht", "Geeft de meest uitgeruste geldige song de hoogste doel-score.");
        Add(RuleKind.OptimumHourExposure, "Optimum hour exposure", "gewicht", "Optimaliseert de spreiding van songs over uren van de dag.");
        Add(RuleKind.SameHourOfDayProtection, "Niet telkens hetzelfde uur", "dagen", "Voorkomt dat dezelfde song op opeenvolgende dagen telkens in hetzelfde uur terugkomt. Waarde = terugkijkperiode in dagen; tweede waarde = tolerantie in minuten rond dat uur.");
        Add(RuleKind.OptimumShiftExposure, "Optimum shift exposure", "gewicht", "Optimaliseert de spreiding over dagdelen.");
        Add(RuleKind.OptimumQuarterHourExposure, "Optimum quarter-hour exposure", "gewicht", "Optimaliseert de spreiding over kwartieren.");
        Add(RuleKind.OptimumSpinConsistency, "Optimum spin consistency", "gewicht", "Beloont een gelijkmatige rotatie zonder pieken en gaten.");
        Add(RuleKind.OptimumRadialSpread, "Optimum radial spread", "gewicht", "Geeft voorrang aan songs met de beste historische uurspreiding.");
        Add(RuleKind.OptimumRulePerformance, "Optimum rule performance", "gewicht", "Beloont kandidaten die de meeste zachte regels optimaal halen.");
        Add(RuleKind.LibraryQueryFilter, "Bibliotheekquery", "filter", "Beperkt kandidaten tot songs die aan een opgeslagen zoekfilter voldoen.");
        Add(RuleKind.SongJourney, "Song journey", "score", "Laat de stationprofiel-fases van een song bepalen in welke uren hij tijdens zijn levenscyclus voorkeur/toegang krijgt.");
        Add(RuleKind.VocalProtection, "Vocal protection", "seconden", "Beschermt de eerste vocal/ramp tegen imaging; waarde is extra veiligheidsmarge vóór de eerste vocal.");
        Add(RuleKind.MaximumSameLanguageInRow, "Maximaal dezelfde taal na elkaar", "aantal", "Qualifier leeg = de taal van de kandidaat; of vul bv. Nederlands in. Waarde 1 betekent: nooit twee Nederlandstalige songs na elkaar.");
        Add(RuleKind.MaximumLanguagePlaysPerHour, "Maximaal taal per uur", "aantal", "Vul bij Waarde/kenmerk bv. Nederlands en bij Waarde 5 voor maximaal vijf Nederlandstalige songs per uur.");
        Add(RuleKind.MinimumLanguageSeparation, "Minimumafstand taal", "minuten", "Minimumafstand tussen songs van dezelfde of de opgegeven taal.");
        Add(RuleKind.MaximumGenrePlaysPerHour, "Maximaal genre per uur", "aantal", "Beperk bv. House tot maximaal een bepaald aantal songs per uur. Waarde/kenmerk mag leeg blijven om het kandidaatgenre te gebruiken.");
        Add(RuleKind.MaximumMoodPlaysPerHour, "Maximaal mood per uur", "aantal", "Maximum aantal songs met dezelfde of opgegeven mood per uur.");
        Add(RuleKind.MaximumEraPlaysPerHour, "Maximaal era per uur", "aantal", "Maximum aantal songs uit hetzelfde of opgegeven tijdperk per uur.");
        Add(RuleKind.MaximumGenderPlaysPerHour, "Maximaal stemtype per uur", "aantal", "Maximum aantal Male/Female/Mix/Instrumental-items per uur.");
        Add(RuleKind.MaximumEnergyPlaysPerHour, "Maximaal energieniveau per uur", "aantal", "Waarde/kenmerk kan 1 t/m 5 zijn; leeg gebruikt het energieniveau van de kandidaat.");
        Add(RuleKind.MaximumSoundCodePlaysPerHour, "Maximaal soundcode per uur", "aantal", "Maximum aantal songs met dezelfde of opgegeven soundcode per uur.");
        Add(RuleKind.MaximumSameMoodInRow, "Maximaal dezelfde mood na elkaar", "aantal", "Voorkomt een te lange reeks songs met dezelfde mood.");
        Add(RuleKind.MaximumSameSoundCodeInRow, "Maximaal dezelfde soundcode na elkaar", "aantal", "Voorkomt een te lange reeks songs met dezelfde soundcode.");
        Add(RuleKind.MinimumBpm, "Minimum BPM", "BPM", "Blokkeert songs onder de ingestelde BPM in de gekozen scope/dagpart.");
        Add(RuleKind.MaximumBpm, "Maximum BPM", "BPM", "Blokkeert songs boven de ingestelde BPM in de gekozen scope/dagpart.");
        Add(RuleKind.MinimumEnergy, "Minimum energie", "1-5", "Blokkeert songs onder het ingestelde energieniveau.");
        Add(RuleKind.MaximumEnergy, "Maximum energie", "1-5", "Blokkeert songs boven het ingestelde energieniveau.");
        Add(RuleKind.MinimumYear, "Minimum releasejaar", "jaar", "Alleen songs vanaf dit jaar in de gekozen scope/dagpart.");
        Add(RuleKind.MaximumYear, "Maximum releasejaar", "jaar", "Alleen songs tot en met dit jaar in de gekozen scope/dagpart.");
        Add(RuleKind.MinimumPopularity, "Minimum populariteit", "0-100", "Gebruikt Spotify-populariteit indien aanwezig, anders de provider-onafhankelijke Last.fm-score.");
        Add(RuleKind.MaximumPopularity, "Maximum populariteit", "0-100", "Beperk de maximale populariteit, bv. voor specialty/ontdekkingsuren.");
        Add(RuleKind.MinimumLastFmListeners, "Minimum Last.fm listeners", "aantal", "Alleen songs met minstens dit aantal Last.fm listeners.");
        Add(RuleKind.MaximumLastFmListeners, "Maximum Last.fm listeners", "aantal", "Alleen songs met maximaal dit aantal Last.fm listeners.");
        Add(RuleKind.MinimumLastFmPlayCount, "Minimum Last.fm plays", "aantal", "Alleen songs met minstens dit aantal Last.fm plays/scrobbles.");
        Add(RuleKind.MaximumLastFmPlayCount, "Maximum Last.fm plays", "aantal", "Alleen songs met maximaal dit aantal Last.fm plays/scrobbles.");
        Add(RuleKind.MaximumPopularSongsPerHour, "Maximaal populaire songs per uur", "aantal", "Waarde = maximum per uur; 2e waarde = populariteitsdrempel (standaard 70). Bijvoorbeeld max 6 songs met score >=70.");
        Add(RuleKind.RequireMetadataValue, "Metadatawaarde verplicht", "kenmerk", "Kies Metadata veld en vul Waarde/kenmerk. Voorbeeld: Taal=Nederlands, Genre=House of Discogs land=Belgium.");
        Add(RuleKind.ExcludeMetadataValue, "Metadatawaarde uitsluiten", "kenmerk", "Kies Metadata veld en sluit een specifieke waarde/tag uit.");
        Add(RuleKind.MetadataNumericMinimum, "Metadata numeriek minimum", "getal", "Generieke ondergrens voor Energie, BPM, Jaar, Populariteit, Last.fm listeners/plays, duur of prioriteit.");
        Add(RuleKind.MetadataNumericMaximum, "Metadata numeriek maximum", "getal", "Generieke bovengrens voor Energie, BPM, Jaar, Populariteit, Last.fm listeners/plays, duur of prioriteit.");
        Add(RuleKind.MaximumMetadataValueInRow, "Maximaal metadatawaarde na elkaar", "aantal", "Kies bv. Genre, Mood, Taal, Last.fm tag of Discogs stijl; qualifier leeg gebruikt de kandidaatwaarde.");
        Add(RuleKind.MaximumMetadataValuePerHour, "Maximaal metadatawaarde per uur", "aantal", "Generieke uurcap voor een metadatawaarde.");
        Add(RuleKind.MinimumMetadataValueSeparation, "Minimumafstand metadatawaarde", "minuten", "Generieke separation op Taal, Genre, Mood, Era, tags, label, land enz.");
        Add(RuleKind.PopularityTarget, "Populariteitsdoel", "0-100", "Zachte doelregel: beloont songs waarvan de populariteit dicht bij de ingestelde score ligt.");
        Add(RuleKind.BpmTarget, "BPM-doel", "BPM", "Zachte doelregel: beloont songs waarvan de BPM dicht bij het ingestelde doel ligt.");
        Add(RuleKind.MaximumDiscogsCountryPlaysPerHour, "Maximaal Discogs-land per uur", "aantal", "Vul bv. Belgium, Netherlands of UK als kenmerk.");
        Add(RuleKind.MaximumDiscogsLabelPlaysPerHour, "Maximaal label per uur", "aantal", "Beperk hetzelfde of een specifiek Discogs-label binnen één uur.");
        Add(RuleKind.MaximumLastFmTagPlaysPerHour, "Maximaal Last.fm-tag per uur", "aantal", "Beperk bv. dance, house, trance, chill of een andere Last.fm-tag per uur.");
        Add(RuleKind.MaximumDiscogsStylePlaysPerHour, "Maximaal Discogs-stijl per uur", "aantal", "Beperk bv. House, Euro House, Trance of Techno per uur.");
    }

    void BuildDefaults()
    {
        var block = new MusicBlockTemplate { Name = "Werkdag basis", StationName = "Alle zenders", Description = "Standaard muziekblok" };
        block.Positions.Add(new MusicBlockPosition { Order = 1, IncludeFolders = "TOPAA" });
        block.Positions.Add(new MusicBlockPosition { Order = 2, IncludeFolders = "TOPAE" });
        block.Positions.Add(new MusicBlockPosition { Order = 3, IncludeFolders = "Recurrent" });
        block.Positions.Add(new MusicBlockPosition { Order = 4, IncludeFolders = "TOPAA", Optional = true });
        _musicBlocks.Add(block);
        var hour = new HourTemplateModel { Name = "Werkdag standaard", StationName = "Alle zenders" };
        hour.Elements.Add(new HourTemplateElement { Order = 1, Type = "Muziekblok", Reference = block.Name, TargetMinute = 0 });
        hour.Elements.Add(new HourTemplateElement { Order = 2, Type = "Advertising", Reference = "Advert blok 1", TargetMinute = 20, Timing = "Hard" , Locked = true});
        hour.Elements.Add(new HourTemplateElement { Order = 3, Type = "Muziekblok", Reference = block.Name, TargetMinute = 23 });
        hour.Elements.Add(new HourTemplateElement { Order = 4, Type = "Regional", Reference = "Regional blok", TargetMinute = 45, Timing = "Hard", Locked = true });
        hour.Elements.Add(new HourTemplateElement { Order = 5, Type = "Muziekblok", Reference = block.Name, TargetMinute = 48 });
        hour.Elements.Add(new HourTemplateElement { Order = 6, Type = "Commando", Reference = "NEXT HOUR", TargetMinute = 58, Timing = "Hard", Locked = true });
        _hourTemplates.Add(hour);
        ResetDefaultRuleTree();
    }

    void OpenDatabaseTab_Click(object sender, RoutedEventArgs e)
    {
        DatabaseTab.IsSelected = true;
        UpdateDatabaseCacheStatus();
        StatusText.Text = _songs.Count > 0
            ? $"Rotation One-cache actief: {_songs.Count} items. De mAirList-database wordt alleen via 'Database herladen' opnieuw gelezen."
            : "Nog geen databasecache geladen. Kies in Settings een mAirList-databasebestand.";
    }

    void ChooseDatabaseFile_Click(object sender, RoutedEventArgs e) => ImportMldb_Click(sender, e);

    void ImportMldb_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new WpfOpenFileDialog
        {
            Filter = "mAirList database (*.mldb)|*.mldb|Alle bestanden|*.*",
            FileName = string.IsNullOrWhiteSpace(DatabasePathEdit.Text) ? _settings.DatabasePath : DatabasePathEdit.Text.Trim()
        };
        if (dlg.ShowDialog() != true) return;
        ReloadMairListDatabase(dlg.FileName, true);
    }

    void ReloadDatabase_Click(object sender, RoutedEventArgs e)
    {
        var path = DatabasePathEdit.Text.Trim();
        var useServerDatabase1515 = RemoteClientService1505.IsRemoteSession
            && LocalProfileService1510.Current.UseServerMairListDatabaseWhenRemote
            && !string.IsNullOrWhiteSpace(RemoteClientService1505.ServerMairListDatabasePath);

        // 1.5.23: een remote client hoeft het fysieke serverpad van de .mldb niet lokaal
        // te kunnen openen. ReloadMairListDatabase haalt die beveiligd via de server-API
        // naar de lokale lees-cache. Alleen bij een werkelijk lokale database controleren
        // we hier File.Exists().
        if (!useServerDatabase1515 && (string.IsNullOrWhiteSpace(path) || !File.Exists(path)))
        {
            WpfMessageBox.Show("Het ingestelde lokale mAirList-databasebestand bestaat niet meer. Kies eerst een nieuw .mldb-bestand, of gebruik in je lokale profiel de mAirList-database van de server.", "Database herladen", MessageBoxButton.OK, MessageBoxImage.Information);
            ImportMldb_Click(sender, e);
            return;
        }
        if (useServerDatabase1515) path = RemoteClientService1505.ServerMairListDatabasePath;

        var answer = WpfMessageBox.Show(
            "Rotation One werkt normaal volledig uit de snelle lokale projectcache.\n\n" +
            "Wil je de grote mAirList-database nu bewust opnieuw lezen en de cache vernieuwen? " +
            "Lokale Rotation One-planning, regels en profielen blijven behouden, maar de bibliotheekbasis wordt opnieuw ingelezen.",
            "Databasecache vernieuwen", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes) return;
        ReloadMairListDatabase(path, true);
    }

    void OpenDatabaseCacheFolder_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(AppStateFolder);
            Process.Start(new ProcessStartInfo { FileName = AppStateFolder, UseShellExecute = true });
        }
        catch (Exception ex) { StatusText.Text = "Cachemap kon niet worden geopend: " + ex.Message; }
    }

    async void ReloadMairListDatabase(string path, bool showCompletion)
    {
        if (_databaseReloadInProgress) return;
        _databaseReloadInProgress = true;
        try
        {
            var serverDatabasePath1505 = path;
            var useServerDatabase1515 = RemoteClientService1505.IsRemoteSession
                && LocalProfileService1510.Current.UseServerMairListDatabaseWhenRemote
                && !string.IsNullOrWhiteSpace(RemoteClientService1505.ServerMairListDatabasePath);
            if (useServerDatabase1515) serverDatabasePath1505 = RemoteClientService1505.ServerMairListDatabasePath;
            if (RemoteClientService1505.IsRemoteSession && !string.IsNullOrWhiteSpace(serverDatabasePath1505)
                && (useServerDatabase1515 || !File.Exists(serverDatabasePath1505)))
            {
                StatusText.Text = "mAirList-database wordt vanaf Rotation One Server naar de lokale lees-cache gehaald…";
                path = await RemoteClientService1505.GetRemoteDatabasePathAsync(serverDatabasePath1505);
            }
            else path = serverDatabasePath1505;
            StatusText.Text = "mAirList-database wordt éénmalig op de achtergrond gelezen en naar de snelle Rotation One-cache omgezet…";
            Mouse.OverrideCursor = Cursors.Wait;
            await Dispatcher.Yield(DispatcherPriority.Background);
            var started = Stopwatch.StartNew();

            // 1.4.33: leg bestaande lijstkoppelingen eerst vast op stabiele kenmerken.
            // Daarna mag een mAirList-refresh technische IDs veranderen zonder de hitlijst te breken.
            MigrateLegacyRankingLinksFromCurrentLibrary();
            var localSongs = _songs.Where(x => x.Id < 0).ToList();
            var localFolders = _folders.Where(x => x.Id < 0).ToList();

            // Handmatige audiolokalisaties van mAirList-items worden op stabiele kenmerken
            // meegenomen. Het technische database-ID is hiervoor niet nodig.
            var manualAudioRows = _songs
                .Where(x => x.Id > 0 && !string.IsNullOrWhiteSpace(x.ManualLocalFileName))
                .Select(x => new
                {
                    SourcePath = NormalizeWindowsPath(x.FileName),
                    Artist = (x.Artist ?? "").Trim(),
                    Title = (x.Title ?? "").Trim(),
                    ManualPath = NormalizeWindowsPath(x.ManualLocalFileName)
                })
                .ToList();
            var manualBySource = manualAudioRows
                .Where(x => !string.IsNullOrWhiteSpace(x.SourcePath))
                .GroupBy(x => x.SourcePath, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(x => x.Key, x => x.First().ManualPath, StringComparer.OrdinalIgnoreCase);
            var manualByArtistTitle = manualAudioRows
                .GroupBy(x => $"{x.Artist}\u001f{x.Title}", StringComparer.OrdinalIgnoreCase)
                .Where(x => x.Count() == 1)
                .ToDictionary(x => x.Key, x => x.First().ManualPath, StringComparer.OrdinalIgnoreCase);

            // Rotation One's own R128 measurements are local project metadata. A conscious
            // mAirList database refresh must never throw them away merely because the source
            // .mldb does not expose exactly the same fields/schema.
            var loudnessRows = _songs
                .Where(x => x.Id > 0 && x.LoudnessLufs.HasValue)
                .Select(x => new
                {
                    SourcePath = NormalizeWindowsPath(x.FileName),
                    ArtistTitle = $"{(x.Artist ?? "").Trim()}\u001f{(x.Title ?? "").Trim()}",
                    x.LoudnessLufs,
                    x.AudioPeakLinear,
                    x.LoudnessAnalyzedUtc,
                    x.LoudnessSource,
                    x.LoudnessNormalizationGainDb,
                    x.LoudnessNormalizationTargetLufs,
                    x.LoudnessNormalizationPeakLimited
                }).ToList();
            var loudnessBySource = loudnessRows
                .Where(x => !string.IsNullOrWhiteSpace(x.SourcePath))
                .GroupBy(x => x.SourcePath, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(x => x.Key, x => x.First(), StringComparer.OrdinalIgnoreCase);
            var loudnessByArtistTitle = loudnessRows
                .GroupBy(x => x.ArtistTitle, StringComparer.OrdinalIgnoreCase)
                .Where(x => x.Count() == 1)
                .ToDictionary(x => x.Key, x => x.First(), StringComparer.OrdinalIgnoreCase);

            var r = await Task.Run(() => MldbInspector.InspectReadOnly(path));

            if (RemoteClientService1505.IsRemoteSession)
            {
                LocalProfileService1510.Current.LocalDatabasePath = serverDatabasePath1505;
                LocalProfileService1510.Save();
            }
            else _settings.DatabasePath = path;
            _settings.DatabaseLastWriteUtc = File.GetLastWriteTimeUtc(path);
            _settings.DatabaseCacheBuiltUtc = DateTime.UtcNow;
            _settings.DatabaseCacheSourceLength = new FileInfo(path).Length;
            _settings.DatabaseCacheSongCount = r.Songs.Count;
            _settings.DatabaseCacheFolderCount = r.Folders.Count;
            _settings.DatabaseCacheStationCount = r.Stations.Count;
            _settings.AutoRefreshDatabaseOnOpen = false;
            DatabasePathEdit.Text = RemoteClientService1505.IsRemoteSession ? serverDatabasePath1505 : path;

            DiagnosticBox.Text = $"BESTAND: {(RemoteClientService1505.IsRemoteSession ? serverDatabasePath1505 + " (server) / " + path + " (clientcache)" : path)}\n\nTABELLEN / VIEWS ({r.Tables.Count})\n- {string.Join("\n- ", r.Tables)}\n\nRESULTAAT\n{r.Diagnostic}";
            DatabaseSongsGrid.ItemsSource = null;
            _songs.Clear();
            foreach (var song in r.Songs)
            {
                var sourceKey = NormalizeWindowsPath(song.FileName);
                var artistTitleKey = $"{(song.Artist ?? "").Trim()}\u001f{(song.Title ?? "").Trim()}";
                if (!string.IsNullOrWhiteSpace(sourceKey) && manualBySource.TryGetValue(sourceKey, out var manualPath))
                    song.ManualLocalFileName = manualPath;
                else if (manualByArtistTitle.TryGetValue(artistTitleKey, out manualPath))
                    song.ManualLocalFileName = manualPath;

                var loudnessRow = !string.IsNullOrWhiteSpace(sourceKey) ? loudnessBySource.GetValueOrDefault(sourceKey) : null;
                if (loudnessRow is null) loudnessRow = loudnessByArtistTitle.GetValueOrDefault(artistTitleKey);
                if (loudnessRow is not null)
                {
                    song.LoudnessLufs = loudnessRow.LoudnessLufs;
                    song.AudioPeakLinear = loudnessRow.AudioPeakLinear;
                    song.LoudnessAnalyzedUtc = loudnessRow.LoudnessAnalyzedUtc;
                    song.LoudnessSource = loudnessRow.LoudnessSource ?? "Rotation One EBU R128";
                    song.LoudnessNormalizationGainDb = loudnessRow.LoudnessNormalizationGainDb;
                    song.LoudnessNormalizationTargetLufs = loudnessRow.LoudnessNormalizationTargetLufs;
                    song.LoudnessNormalizationPeakLimited = loudnessRow.LoudnessNormalizationPeakLimited;
                    if (!song.LoudnessNormalizationGainDb.HasValue) RecalculateLoudnessNormalization(song);
                }
                _songs.Add(song);
            }
            // Lokale Rotation One-songs leven in dezelfde bibliotheek en mogen nooit
            // verdwijnen wanneer alleen de mAirList-bron opnieuw wordt ingelezen.
            foreach (var song in localSongs)
                if (!_songs.Any(x => x.Id == song.Id)) _songs.Add(song);
            // Automatische database-refresh doet alleen snelle prefixvertaling; geen recursieve netwerkscan.
            ApplyPathMappingsToAllSongs(false, false, false);

            _folders.Clear();
            foreach (var folder in r.Folders.OrderBy(x => x.Name)) _folders.Add(folder);
            foreach (var folder in localFolders)
                if (!_folders.Any(x => x.Id == folder.Id)) _folders.Add(folder);
            _stations.Clear(); foreach (var station in r.Stations) _stations.Add(station);
            _templates.Clear(); foreach (var template in r.Templates) _templates.Add(template);
            _assignments.Clear();
            BuildImportedAssignmentMatrix(r.TemplateAssignments);
            ImportMairListTemplatesIntoEditors(r);

            var stationToKeep = _stations.FirstOrDefault(x => StationNamesEqual(x.Name, CurrentStation))?.Name
                                ?? _stations.FirstOrDefault()?.Name
                                ?? "Alle zenders";
            RefreshStationSelectors(stationToKeep);
            StationsList.SelectedItem = _stations.FirstOrDefault(x => StationNamesEqual(x.Name, stationToKeep)) ?? _stations.FirstOrDefault();
            RebuildDatabaseIndexes();
            RefreshFolderTree();
            var rankingRepair = RepairRankingLinksAfterLibraryChange(true);
            RefreshStationScopedViews();
            RefreshTemplateChoices();
            RefreshTransitionTemplates();
            RefreshStationProfiles();
            RefreshReports();
            DatabaseSongsGrid.ItemsSource = _songs;
            if (_songs.Count > 0) DatabaseSongsGrid.SelectedIndex = 0;

            if (string.IsNullOrWhiteSpace(_currentProjectPath))
                _currentProjectPath = IOPath.Combine(AppStateFolder, "AutoDatabaseCache.vmp");
            SaveProjectToPath(_currentProjectPath, false);
            UpdateDatabaseCacheStatus();

            started.Stop();
            StatusText.Text = $"Databasecache vernieuwd in {started.Elapsed.TotalSeconds:0.0}s • {_songs.Count} items ({localSongs.Count} Rotation One-extra) • {_stations.Count} stations • {_folders.Count} mappen • lijstkoppelingen: {rankingRepair.Resolved} herkend, {rankingRepair.Missing} te controleren.";
            if (showCompletion)
                WpfMessageBox.Show($"De mAirList-database is ingelezen en samengevoegd met {localSongs.Count} Rotation One-song(s).\n\nLokale songs en lokale mappen zijn behouden. Hitlijstkoppelingen worden voortaan op stabiele songkenmerken hersteld in plaats van op een technisch ID.\n\nLijstkoppelingen: {rankingRepair.Resolved} herkend, {rankingRepair.Missing} te controleren.", "Databasecache klaar", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            WpfMessageBox.Show(ex.Message, "Importfout", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally { Mouse.OverrideCursor = null; _databaseReloadInProgress = false; }
    }

    void UpdateDatabaseCacheStatus()
    {
        if (DatabaseCacheStatusText is null) return;
        if (_songs.Count == 0)
        {
            DatabaseCacheStatusText.Text = "Geen lokale databasecache geladen. Kies één keer een .mldb-bestand.";
            return;
        }

        var built = _settings.DatabaseCacheBuiltUtc == default
            ? "onbekend"
            : _settings.DatabaseCacheBuiltUtc.ToLocalTime().ToString("dd/MM/yyyy HH:mm");
        var source = string.IsNullOrWhiteSpace(_settings.DatabasePath) ? "geen bronpad opgeslagen" : _settings.DatabasePath;
        DatabaseCacheStatusText.Text = $"CACHE ACTIEF • {_songs.Count} items • {_folders.Count} mappen • {_stations.Count} stations • opgebouwd {built}\nBron: {source}\nDe .mldb wordt niet automatisch opnieuw gelezen.";
    }

    void ShowSelectedSongPlays_Click(object sender, RoutedEventArgs e)
    {
        var song = DatabaseSongsGrid.SelectedItem as Song ?? _selectedSong;
        if (song is null)
        {
            WpfMessageBox.Show("Selecteer eerst een song in de database.", "Draaibeurten", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var window = new SongPlaysWindow(song) { Owner = this };
        window.ShowDialog();
    }

    void BuildImportedAssignmentMatrix(IEnumerable<TemplateAssignment> imported)
    {
        var stationNames = _stations.Select(x => x.Name).DefaultIfEmpty("Alle zenders").ToList();
        foreach (var station in stationNames)
            foreach (DayOfWeek day in Enum.GetValues(typeof(DayOfWeek)))
                for (var hour = 0; hour < 24; hour++)
                    _assignments.Add(new VisualTemplateAssignment { StationName = station, Day = day, DayName = day.ToString(), Hour = hour, BoundaryMinute = 58, ForceNextHour = true });

        foreach (var a in imported)
        {
            var targets = _assignments.Where(x => a.StationName.StartsWith("Alle", StringComparison.OrdinalIgnoreCase) || x.StationName.Equals(a.StationName, StringComparison.OrdinalIgnoreCase)).ToList();
            var parsedHour = TryExtractNumber(a.Schedule, "hour", "uur");
            var parsedDay = TryExtractDay(a.Schedule);
            if (parsedHour.HasValue) targets = targets.Where(x => x.Hour == parsedHour.Value).ToList();
            if (parsedDay.HasValue) targets = targets.Where(x => x.Day == parsedDay.Value).ToList();
            foreach (var row in targets)
            {
                if (a.Kind == TemplateKind.Playlist) row.PlaylistTemplate = a.TemplateName;
                else if (a.Kind == TemplateKind.Music) row.MusicTemplate = a.TemplateName;
                else if (a.Kind == TemplateKind.Transition) row.TransitionTemplate = a.TemplateName;
                row.Notes = a.Schedule;
            }
        }
    }

    static int? TryExtractNumber(string text, params string[] labels)
    {
        foreach (var label in labels)
        {
            var i = text.IndexOf(label, StringComparison.OrdinalIgnoreCase);
            if (i < 0) continue;
            var tail = text[(i + label.Length)..].TrimStart(' ', ':', '=');
            var digits = new string(tail.TakeWhile(char.IsDigit).ToArray());
            if (int.TryParse(digits, out var n) && n is >= 0 and <= 23) return n;
        }
        return null;
    }

    static DayOfWeek? TryExtractDay(string text)
    {
        var names = new Dictionary<string, DayOfWeek>(StringComparer.OrdinalIgnoreCase)
        { ["maandag"] = DayOfWeek.Monday, ["monday"] = DayOfWeek.Monday, ["dinsdag"] = DayOfWeek.Tuesday, ["tuesday"] = DayOfWeek.Tuesday, ["woensdag"] = DayOfWeek.Wednesday, ["wednesday"] = DayOfWeek.Wednesday, ["donderdag"] = DayOfWeek.Thursday, ["thursday"] = DayOfWeek.Thursday, ["vrijdag"] = DayOfWeek.Friday, ["friday"] = DayOfWeek.Friday, ["zaterdag"] = DayOfWeek.Saturday, ["saturday"] = DayOfWeek.Saturday, ["zondag"] = DayOfWeek.Sunday, ["sunday"] = DayOfWeek.Sunday };
        foreach (var pair in names) if (text.Contains(pair.Key, StringComparison.OrdinalIgnoreCase)) return pair.Value;
        return null;
    }

    void ImportMairListTemplatesIntoEditors(MldbImportResult r)
    {
        foreach (var t in r.Templates.Where(x => x.Kind == TemplateKind.Music))
        {
            if (_musicBlocks.Any(x => x.Id == t.Id || x.Name.Equals(t.Name, StringComparison.OrdinalIgnoreCase))) continue;
            var b = new MusicBlockTemplate
            {
                Id = t.Id,
                Name = t.Name,
                StationName = "mAirList",
                Description = t.Description + (string.IsNullOrWhiteSpace(t.RawDetails) ? "" : "\n" + t.RawDetails)
            };

            var imported = t.ImportedItems
                .Where(x => x.ElementType is "Map" or "Muziekblok" or "Specifiek item" || x.FolderId.HasValue)
                .OrderBy(x => x.BlockNumber).ThenBy(x => x.Order).ToList();

            if (imported.Count > 0)
            {
                foreach (var item in imported)
                {
                    b.Positions.Add(new MusicBlockPosition
                    {
                        BlockNumber = Math.Clamp(item.BlockNumber, 1, 4),
                        FolderId = item.FolderId,
                        Order = item.Order,
                        IncludeFolders = !string.IsNullOrWhiteSpace(item.Reference)
                            ? item.Reference
                            : item.FolderId.HasValue ? $"Map-ID {item.FolderId.Value}" : "Niet gekoppeld",
                        Notes = $"mAirList blok {Math.Clamp(item.BlockNumber, 1, 4)} • {item.ElementType}"
                    });
                }
            }
            else if (t.ImportedPositions.Count > 0)
            {
                for (var i = 0; i < t.ImportedPositions.Count; i++)
                    b.Positions.Add(new MusicBlockPosition
                    {
                        BlockNumber = 1,
                        Order = i + 1,
                        IncludeFolders = t.ImportedPositions[i],
                        Notes = "Geïmporteerd uit mAirList; bloknummer niet aanwezig in deze databaseversie."
                    });
            }
            else
            {
                b.Positions.Add(new MusicBlockPosition
                {
                    BlockNumber = 1,
                    Order = 1,
                    IncludeFolders = "",
                    Notes = "Inhoud kon niet automatisch gekoppeld worden; gebruik 'XML/details' voor diagnose."
                });
            }
            _musicBlocks.Add(b);
        }

        foreach (var t in r.Templates.Where(x => x.Kind == TemplateKind.Playlist))
        {
            if (_hourTemplates.Any(x => x.Id == t.Id || x.Name.Equals(t.Name, StringComparison.OrdinalIgnoreCase))) continue;
            var hour = new HourTemplateModel { Id = t.Id, Name = t.Name, StationName = "mAirList" };

            if (t.ImportedItems.Count > 0)
            {
                foreach (var item in t.ImportedItems.OrderBy(x => x.Order))
                {
                    hour.Elements.Add(new HourTemplateElement
                    {
                        Order = item.Order,
                        Type = item.ElementType,
                        Reference = item.Reference,
                        MusicBlockNumber = item.ElementType.Equals("Muziekblok", StringComparison.OrdinalIgnoreCase) ? Math.Clamp(item.BlockNumber, 1, 20) : 1,
                        AdvertisingBlock = item.ElementType.Equals("Advertising", StringComparison.OrdinalIgnoreCase) ? Math.Clamp(item.BlockNumber, 1, 20) : 1,
                        TargetMinute = item.TargetMinute,
                        Timing = item.Timing,
                        Locked = item.ElementType is "Advertising" or "Regional" or "Commando" or "Begin uur" or "Einde uur",
                        Notes = "Geïmporteerd uit mAirList XML"
                    });
                }
            }
            else
            {
                for (var i = 0; i < t.ImportedPositions.Count; i++)
                {
                    var label = t.ImportedPositions[i];
                    var lower = label.ToLowerInvariant();
                    var type = lower.Contains("advert") || lower.Contains("commercial") ? "Advertising" :
                               lower.Contains("regional") ? "Regional" :
                               lower.Contains("command") || lower.Contains("commando") ? "Commando" :
                               lower.Contains("news") || lower.Contains("nieuws") ? "Nieuws" :
                               lower.Contains("startofhour") ? "Begin uur" :
                               lower.Contains("endofhour") ? "Einde uur" :
                               lower.Contains("template") || lower.Contains("muziek") ? "Muziekblok" : "Specifiek item";
                    hour.Elements.Add(new HourTemplateElement { Order = i + 1, Type = type, Reference = label, TargetMinute = 0, Timing = "Volgorde" });
                }
            }
            _hourTemplates.Add(hour);
        }
    }

    void RebuildDatabaseIndexes()
    {
        _databaseFolderIndex.Clear();
        _databaseFolderIdIndex.Clear();
        _songById.Clear();
        _artistHistoryIndex.Clear();
        foreach (var song in _songs)
        {
            // Centrale O(1)-lookup voor de planner. Met 20k+ database-items is een
            // FirstOrDefault over _songs in iedere regelcontrole veel te duur voor weekplanning.
            _songById[song.Id] = song;

            // Centrale artiestindex voor snelle participant-separation. Hierdoor matcht
            // bijvoorbeeld "Purple Disco Machine & The Magician" ook met
            // "Purple Disco Machine", zonder tijdens iedere kandidaatcontrole de
            // volledige muziekbibliotheek te hoeven scannen. Imaging telt hier niet mee.
            if (IsMusicItemType(song.ItemType))
            {
                foreach (var participant in ArtistIdentityService.ParticipantKeys(song.Artist))
                {
                    if (!_artistHistoryIndex.TryGetValue(participant, out var artistHistory))
                    {
                        artistHistory = new List<(DateTime When, string Station)>();
                        _artistHistoryIndex[participant] = artistHistory;
                    }
                    foreach (var occurrence in song.Occurrences.Where(x => x.Kind == OccurrenceKind.History))
                        artistHistory.Add((occurrence.When, occurrence.Station ?? ""));
                }
            }

            var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var path in song.AllFolders.Split(" | ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                if (!string.IsNullOrWhiteSpace(path)) keys.Add(path);
            if (!string.IsNullOrWhiteSpace(song.Category)) keys.Add(song.Category.Trim());

            foreach (var key in keys)
            {
                if (!_databaseFolderIndex.TryGetValue(key, out var list))
                {
                    list = new List<Song>();
                    _databaseFolderIndex[key] = list;
                }
                list.Add(song);
            }

            foreach (var token in (song.FolderIdsCsv ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (!long.TryParse(token, out var folderId)) continue;
                if (!_databaseFolderIdIndex.TryGetValue(folderId, out var list))
                {
                    list = new List<Song>();
                    _databaseFolderIdIndex[folderId] = list;
                }
                list.Add(song);
            }
        }
        foreach (var history in _artistHistoryIndex.Values)
            history.Sort((a, b) => a.When.CompareTo(b.When));
        RebuildRankingLookupIndexes();
    }

    void RefreshFolderTree()
    {
        var selectedPath = (FolderTree.SelectedItem as TreeViewItem)?.Tag?.ToString();
        _refreshingFolderTree = true;
        FolderTree.Items.Clear();
        FolderTree.Items.Add(new TreeViewItem { Header = $"Alle songs ({_songs.Count})", Tag = "*", IsExpanded = true });
        FolderTree.Items.Add(new TreeViewItem { Header = $"HOOKS ({_songs.Count(x => x.HasHook)})", Tag = "__HOOKS__" });
        // 1.4.69: mAirList-achtige dynamische virtuele folders op basis van alle
        // beschikbare metadata, plus alle geïmporteerde lijsten/weekedities.
        AddVirtualDatabaseRoots169(FolderTree.Items);

        var byId = _folders.GroupBy(x => x.Id).ToDictionary(x => x.Key, x => x.First());
        var children = _folders
            .Where(x => x.ParentId.HasValue)
            .GroupBy(x => x.ParentId!.Value)
            .ToDictionary(x => x.Key, x => x.OrderBy(y => y.Name, StringComparer.OrdinalIgnoreCase).ToList());
        var roots = _folders
            .Where(x => !x.ParentId.HasValue || !byId.ContainsKey(x.ParentId.Value))
            .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        TreeViewItem Node(FolderInfo folder)
        {
            var path = string.IsNullOrWhiteSpace(folder.FullPath) ? folder.Name : folder.FullPath;
            var count = _databaseFolderIndex.TryGetValue(path, out var songs) ? songs.Count : folder.SongCount;
            var item = new TreeViewItem { Header = $"{folder.Name} ({count})", Tag = path };
            if (children.TryGetValue(folder.Id, out var childFolders))
                foreach (var child in childFolders) item.Items.Add(Node(child));
            return item;
        }

        foreach (var root in roots) FolderTree.Items.Add(Node(root));
        if (roots.Count == 0)
            foreach (var folder in _folders.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase))
                FolderTree.Items.Add(new TreeViewItem { Header = folder.DisplayName, Tag = folder.FullPath });

        if (DatabaseTargetFolderBox is not null)
        {
            var selectedId = (DatabaseTargetFolderBox.SelectedItem as FolderInfo)?.Id;
            DatabaseTargetFolderBox.ItemsSource = _folders.OrderBy(x => x.FullPath, StringComparer.OrdinalIgnoreCase).ToList();
            DatabaseTargetFolderBox.SelectedItem = _folders.FirstOrDefault(x => x.Id == selectedId) ?? _folders.FirstOrDefault();
        }

        if (!string.IsNullOrWhiteSpace(selectedPath))
        {
            // Virtuele attribuutfolders worden lazy opgebouwd; herstel die selectie via
            // de 1.4.69-helper voordat de gewone tree-recursie wordt geprobeerd.
            var restoredVirtual = RestoreVirtualTreeSelection169(selectedPath);
            if (!restoredVirtual)
            {
                TreeViewItem? FindItem(ItemsControl parent)
                {
                    foreach (var raw in parent.Items)
                    {
                        if (raw is not TreeViewItem item) continue;
                        if (string.Equals(item.Tag?.ToString(), selectedPath, StringComparison.OrdinalIgnoreCase)) return item;
                        var nested = FindItem(item);
                        if (nested is not null) return nested;
                    }
                    return null;
                }
                var selected = FindItem(FolderTree);
                if (selected is not null) selected.IsSelected = true;
            }
        }
        _refreshingFolderTree = false;
        if (_rankingV1433Initialized)
        {
            RefreshRankingFolderTree();
            ApplyRankingFolderFilter();
            RefreshJingleFolderTree();
            ApplyJingleFolderFilter();
        }
    }

    void FolderTree_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (_refreshingFolderTree) return;
        _databaseSearchTimer.Stop();
        ApplyDatabaseFilter();
    }

    void DatabaseSearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        // Zoeken in 26k+ items wordt gedebounced: niet opnieuw filteren bij elke toetsaanslag.
        _databaseSearchTimer.Stop();
        _databaseSearchTimer.Start();
    }

    void CommitDatabaseGridEdit()
    {
        try { DatabaseSongsGrid.CommitEdit(DataGridEditingUnit.Cell, true); } catch { }
        try { DatabaseSongsGrid.CommitEdit(DataGridEditingUnit.Row, true); } catch { }
    }

    void ApplyDatabaseFilter()
    {
        CommitDatabaseGridEdit();
        var folder = (FolderTree.SelectedItem as TreeViewItem)?.Tag?.ToString() ?? "*";
        var query = DatabaseSearchBox.Text.Trim();

        IEnumerable<Song> data;
        string? virtualTitle = null;
        var virtualSelection = ResolveVirtualDatabaseSelection169(folder);
        if (virtualSelection is not null)
        {
            data = virtualSelection.Songs;
            virtualTitle = virtualSelection.Title;
        }
        else if (folder == "*") data = _songs;
        else if (folder == "__HOOKS__") data = _songs.Where(x => x.HasHook);
        else if (folder.StartsWith("@vgroup|", StringComparison.OrdinalIgnoreCase)
                 || folder.StartsWith("@virtual-root-", StringComparison.OrdinalIgnoreCase)
                 || folder.StartsWith("@chart-family|", StringComparison.OrdinalIgnoreCase))
        {
            data = Array.Empty<Song>();
            virtualTitle = "Kies links een concrete virtuele map";
        }
        else if (_databaseFolderIndex.TryGetValue(folder.Trim(), out var indexed)) data = indexed;
        else data = Array.Empty<Song>();

        if (query.Length > 0)
        {
            var terms = query.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            data = data.Where(song =>
            {
                foreach (var term in terms)
                {
                    if (!MatchesDatabaseSearchTerm(song, term))
                        return false;
                }
                return true;
            });
        }

        if (folder == "*" && query.Length == 0)
        {
            if (!ReferenceEquals(DatabaseSongsGrid.ItemsSource, _songs)) DatabaseSongsGrid.ItemsSource = _songs;
            DatabaseListTitle.Text = $"Alle songs ({_songs.Count})";
            return;
        }

        var list = data.ToList();
        DatabaseSongsGrid.ItemsSource = list;
        DatabaseListTitle.Text = virtualTitle is not null
            ? $"{virtualTitle} ({list.Count})"
            : folder == "*" ? $"Alle songs ({list.Count})"
            : folder == "__HOOKS__" ? $"HOOKS ({list.Count})"
            : $"{folder} ({list.Count})";
    }

    void AddLocalSong_Click(object sender, RoutedEventArgs e)
    {
        var s = new Song { Id = -DateTime.Now.Ticks, Artist = "Nieuwe artiest", Title = "Nieuwe song", Category = "Lokaal", AllFolders = "Lokaal", Duration = TimeSpan.FromMinutes(3.5) };
        _songs.Add(s); RebuildDatabaseIndexes(); ApplyDatabaseFilter(); DatabaseSongsGrid.SelectedItem = s;
    }

    void DatabaseSongsGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var selection = DatabaseSongsGrid.SelectedItems.Cast<Song>().ToList();
        _databaseAudioPlaying = false;
        try { _player.Pause(); } catch { }
        _selectedSong = selection.Count == 1 ? selection[0] : null;
        _waveformCts?.Cancel();
        _databaseSelectionTimer.Stop();
        _pendingDatabaseDetailSong = _selectedSong;
        _playheadSeconds = 0;
        _loadingSong = true;
        if (_selectedSong is null)
        {
            if (selection.Count > 1)
            {
                ItemTypeEdit.SelectedItem = null;
                ArtistEdit.Text = $"{selection.Count} items geselecteerd";
                TitleEdit.Text = "Gebruik Bulk editor, Verplaats of Kopieer naar map.";
                FoldersEdit.Text = "";
                GenreEdit.Text = ""; LanguageEdit.Text = ""; YearEdit.Text = ""; BpmEdit.Text = ""; SoundCodeEdit.Text = ""; ArtistGroupEdit.Text = ""; TitleGroupEdit.Text = ""; FileEdit.Text = ""; GainEdit.Text = ""; LoudnessEdit.Text = ""; LoudnessCorrectionEdit.Text = ""; LoudnessResultEdit.Text = ""; LoudnessPeakEdit.Text = "";
                if (SongIntelligenceDetailsText is not null) SongIntelligenceDetailsText.Text = $"{selection.Count} items geselecteerd. Song Intelligence kan de selectie in bulk onderzoeken.";
                if (IntelligenceSelectionText is not null) IntelligenceSelectionText.Text = $"{selection.Count} items geselecteerd. Klik op ‘Info voor selectie opzoeken’ om ze in bulk te onderzoeken; selecteer daarna één song voor alle details.";
                if (IntelligenceLookupStatusText is not null) IntelligenceLookupStatusText.Text = "Meerdere items geselecteerd.";
                if (IntelligenceGeneralText is not null) IntelligenceGeneralText.Text = "Meerdere items geselecteerd.";
                if (IntelligenceSourcesText is not null) IntelligenceSourcesText.Text = "Details worden per individuele song getoond.";
                if (IntelligenceMusicBrainzText is not null) IntelligenceMusicBrainzText.Text = "—";
                if (IntelligenceLastFmText is not null) IntelligenceLastFmText.Text = "—";
                if (IntelligenceDiscogsText is not null) IntelligenceDiscogsText.Text = "—";
                ItemPlanningEnabledCheck.IsChecked = false; ItemPlanningStationsEdit.Text = ""; ItemPlanningDaysEdit.Text = ""; ItemPlanningWindowsEdit.Text = ""; ItemPlanningProgramsEdit.Text = ""; ItemPlanningFromPicker.SelectedDate = null; ItemPlanningToPicker.SelectedDate = null; ItemPlanningWeightEdit.Text = ""; ItemPlanningRestEdit.Text = ""; ItemPlanningMaxPerHourEdit.Text = ""; ItemPlanningSummaryText.Text = "Gebruik de Bulk editor om planningregels voor meerdere items tegelijk aan te passen.";
                CueMarkersGrid.ItemsSource = null; SongOccurrencesGrid.ItemsSource = null; RefreshSongEditorialPanel(null); RefreshHookInspector(null);
                AudioStatusText.Text = $"{selection.Count} items geselecteerd.";
            }
            else
            {
                RefreshSelectedSongLoudnessUi();
                LoudnessEdit.ToolTip = "Selecteer een song om LUFS te bekijken of te analyseren.";
                UpdateSongIntelligenceDetails(null);
                RefreshHookInspector(null);
            }
            _loadingSong = false;
            return;
        }
        ItemTypeEdit.SelectedItem = _libraryItemTypes.Contains(_selectedSong.ItemType, StringComparer.OrdinalIgnoreCase) ? _libraryItemTypes.First(x => x.Equals(_selectedSong.ItemType, StringComparison.OrdinalIgnoreCase)) : "Overig";
        ArtistEdit.Text = _selectedSong.Artist; TitleEdit.Text = _selectedSong.Title; FoldersEdit.Text = _selectedSong.AllFolders;
        GenreEdit.Text = _selectedSong.Genre; LanguageEdit.Text = _selectedSong.Language; YearEdit.Text = _selectedSong.Year == 0 ? "" : _selectedSong.Year.ToString(); BpmEdit.Text = _selectedSong.Bpm == 0 ? "" : _selectedSong.Bpm.ToString();
        SoundCodeEdit.Text = _selectedSong.SoundCode; ArtistGroupEdit.Text = _selectedSong.ArtistGroup; TitleGroupEdit.Text = _selectedSong.TitleGroup; FileEdit.Text = _selectedSong.FileName; GainEdit.Text = _selectedSong.GainDb.ToString("0.0"); RefreshSelectedSongLoudnessUi();
        LoadItemPlanningEditor(_selectedSong);
        SpotifyInfoText.Text = string.IsNullOrWhiteSpace(_selectedSong.SpotifyId) ? "Nog niet gekoppeld aan Spotify" : $"Spotify: {_selectedSong.SpotifyAlbum} • {_selectedSong.SpotifyReleaseDate} • populariteit {_selectedSong.SpotifyPopularity}" + (string.IsNullOrWhiteSpace(_selectedSong.SpotifyCamelotKey) ? "" : $" • {_selectedSong.SpotifyCamelotKey}") + (string.IsNullOrWhiteSpace(_selectedSong.SpotifyGenres) ? "" : $" • {_selectedSong.SpotifyGenres}");
        _spotifyResults.Clear();
        UpdateSongIntelligenceDetails(_selectedSong);
        CueMarkersGrid.ItemsSource = _selectedSong.CueMarkers; SongOccurrencesGrid.ItemsSource = _selectedSong.Occurrences.OrderByDescending(x => x.When).ToList();
        RefreshHookInspector(_selectedSong);
        EditorialSongTitle.Text = _selectedSong.Display;
        EditorialSummaryText.Text = "Details worden geladen…";
        _loadingSong = false;
        _pendingDatabaseDetailSong = _selectedSong;
        _databaseSelectionTimer.Stop();
        _databaseSelectionTimer.Start();
    }

    void UpdateSongIntelligenceDetails(Song? song)
    {
        if (song is null)
        {
            if (SongIntelligenceDetailsText is not null) SongIntelligenceDetailsText.Text = "Selecteer één song om MusicBrainz-, Last.fm- en Discogs-details te zien.";
            if (IntelligenceSelectionText is not null) IntelligenceSelectionText.Text = "Selecteer één song om alle gevonden brondata te bekijken.";
            if (IntelligenceLookupStatusText is not null) IntelligenceLookupStatusText.Text = "MusicBrainz, Last.fm en Discogs worden onafhankelijk verwerkt.";
            if (IntelligenceGeneralText is not null) IntelligenceGeneralText.Text = "—";
            if (IntelligenceSourcesText is not null) IntelligenceSourcesText.Text = "—";
            if (IntelligenceMusicBrainzText is not null) IntelligenceMusicBrainzText.Text = "Nog niet onderzocht.";
            if (IntelligenceLastFmText is not null) IntelligenceLastFmText.Text = "Nog niet onderzocht.";
            if (IntelligenceDiscogsText is not null) IntelligenceDiscogsText.Text = "Nog niet onderzocht.";
            return;
        }

        var language = string.IsNullOrWhiteSpace(song.Language) ? "Onbekend" : song.Language;
        var genres = string.IsNullOrWhiteSpace(song.CombinedGenres) ? "Onbekend" : song.CombinedGenres;
        var era = string.IsNullOrWhiteSpace(song.EffectiveEra) ? "Onbekend" : song.EffectiveEra;
        var mood = string.IsNullOrWhiteSpace(song.Mood) ? "Onbekend" : song.Mood;
        var bpm = song.Bpm > 0 ? song.Bpm.ToString() : "Onbekend";
        var popularity = song.PopularityScore > 0 ? $"{song.PopularityScore}/100" : "Onbekend";

        if (SongIntelligenceDetailsText is not null)
        {
            var parts = new List<string>
            {
                $"Planningmetadata: taal {language} • genre {genres} • era {era} • mood {mood} • energie {song.Energy}/5 • BPM {bpm} • populariteit {popularity} ({song.PopularitySource})"
            };
            if (!string.IsNullOrWhiteSpace(song.LanguageSource)) parts.Add($"Taalbron: {song.LanguageSource}");
            parts.Add($"MusicBrainz: {(string.IsNullOrWhiteSpace(song.MusicBrainzLookupStatus) ? (string.IsNullOrWhiteSpace(song.MusicBrainzId) ? "nog niet onderzocht" : "gekoppeld") : song.MusicBrainzLookupStatus)}" + (string.IsNullOrWhiteSpace(song.Isrc) ? "" : $" • ISRC {song.Isrc}"));
            parts.Add($"Last.fm: {(string.IsNullOrWhiteSpace(song.LastFmLookupStatus) ? "nog niet onderzocht" : song.LastFmLookupStatus)} • {song.LastFmListeners:N0} listeners • {song.LastFmPlayCount:N0} plays" + (string.IsNullOrWhiteSpace(song.LastFmTags) ? "" : $" • tags {song.LastFmTags}"));
            parts.Add($"Discogs: {(string.IsNullOrWhiteSpace(song.DiscogsLookupStatus) ? (song.DiscogsReleaseId > 0 ? $"release {song.DiscogsReleaseId}" : "nog niet onderzocht") : song.DiscogsLookupStatus)}" + (string.IsNullOrWhiteSpace(song.DiscogsCountry) ? "" : $" • {song.DiscogsCountry}") + (string.IsNullOrWhiteSpace(song.DiscogsLabel) ? "" : $" • label {song.DiscogsLabel}") + (string.IsNullOrWhiteSpace(song.DiscogsStyles) ? "" : $" • styles {song.DiscogsStyles}"));
            SongIntelligenceDetailsText.Text = string.Join("\n", parts);
        }

        if (IntelligenceSelectionText is not null)
            IntelligenceSelectionText.Text = song.Display;
        if (IntelligenceLookupStatusText is not null)
        {
            var mb = string.IsNullOrWhiteSpace(song.MusicBrainzLookupStatus) ? (string.IsNullOrWhiteSpace(song.MusicBrainzId) ? "nog niet onderzocht" : "gekoppeld") : song.MusicBrainzLookupStatus;
            var lf = string.IsNullOrWhiteSpace(song.LastFmLookupStatus) ? "nog niet onderzocht" : song.LastFmLookupStatus;
            var dg = string.IsNullOrWhiteSpace(song.DiscogsLookupStatus) ? (song.DiscogsReleaseId > 0 ? $"release {song.DiscogsReleaseId}" : "nog niet onderzocht") : song.DiscogsLookupStatus;
            IntelligenceLookupStatusText.Text = $"Providerstatus • MusicBrainz: {mb} • Last.fm: {lf} • Discogs: {dg}";
        }
        if (IntelligenceGeneralText is not null)
            IntelligenceGeneralText.Text =
                $"Taal: {language}\n" +
                $"Genre(s): {genres}\n" +
                $"Mood: {mood}\n" +
                $"Era: {era}\n" +
                $"Energie: {song.Energy}/5\n" +
                $"BPM: {bpm}\n" +
                $"Populariteit: {popularity}\n" +
                $"Jaar: {(song.Year > 0 ? song.Year.ToString() : "Onbekend")}";
        if (IntelligenceSourcesText is not null)
        {
            var langSource = string.IsNullOrWhiteSpace(song.LanguageSource) ? "onbekend/handmatig niet gemarkeerd" : song.LanguageSource;
            IntelligenceSourcesText.Text =
                $"Taalbron: {langSource} • Populariteitsbron: {song.PopularitySource}. " +
                "Energie blijft een Rotation One/audio-itemveld; MusicBrainz, Last.fm en Discogs worden niet als betrouwbare audio-energybron behandeld.";
        }

        if (IntelligenceMusicBrainzText is not null)
        {
            var mbStatus = string.IsNullOrWhiteSpace(song.MusicBrainzLookupStatus)
                ? (string.IsNullOrWhiteSpace(song.MusicBrainzId) ? "Nog niet onderzocht" : "Gekoppeld")
                : song.MusicBrainzLookupStatus;
            IntelligenceMusicBrainzText.Text =
                $"Status: {mbStatus}\n" +
                $"Recording ID: {(string.IsNullOrWhiteSpace(song.MusicBrainzId) ? "—" : song.MusicBrainzId)}\n" +
                $"ISRC: {(string.IsNullOrWhiteSpace(song.Isrc) ? "—" : song.Isrc)}\n" +
                $"Lyrics-taal: {language}" + (string.IsNullOrWhiteSpace(song.LanguageSource) ? "" : $" ({song.LanguageSource})");
        }

        if (IntelligenceLastFmText is not null)
        {
            var lfStatus = string.IsNullOrWhiteSpace(song.LastFmLookupStatus) ? "Nog niet onderzocht" : song.LastFmLookupStatus;
            IntelligenceLastFmText.Text =
                $"Status: {lfStatus}\n" +
                $"Matchmethode: {(string.IsNullOrWhiteSpace(song.LastFmMatchStrategy) ? "—" : song.LastFmMatchStrategy)}\n" +
                $"Listeners: {song.LastFmListeners:N0}\n" +
                $"Plays / scrobbles: {song.LastFmPlayCount:N0}\n" +
                $"Tags: {(string.IsNullOrWhiteSpace(song.LastFmTags) ? "—" : song.LastFmTags)}\n" +
                $"URL: {(string.IsNullOrWhiteSpace(song.LastFmUrl) ? "—" : song.LastFmUrl)}";
        }

        if (IntelligenceDiscogsText is not null)
        {
            var dgStatus = string.IsNullOrWhiteSpace(song.DiscogsLookupStatus)
                ? (song.DiscogsReleaseId > 0 ? $"Release {song.DiscogsReleaseId}" : "Nog niet onderzocht")
                : song.DiscogsLookupStatus;
            IntelligenceDiscogsText.Text =
                $"Status: {dgStatus}\n" +
                $"Release ID: {(song.DiscogsReleaseId > 0 ? song.DiscogsReleaseId.ToString() : "—")}\n" +
                $"Land: {(string.IsNullOrWhiteSpace(song.DiscogsCountry) ? "—" : song.DiscogsCountry)}\n" +
                $"Label: {(string.IsNullOrWhiteSpace(song.DiscogsLabel) ? "—" : song.DiscogsLabel)}\n" +
                $"Genres: {(string.IsNullOrWhiteSpace(song.DiscogsGenres) ? "—" : song.DiscogsGenres)}\n" +
                $"Styles: {(string.IsNullOrWhiteSpace(song.DiscogsStyles) ? "—" : song.DiscogsStyles)}\n" +
                $"Format: {(string.IsNullOrWhiteSpace(song.DiscogsFormat) ? "—" : song.DiscogsFormat)}";
        }
    }

    void RefreshSelectedSongEditorial_Click(object sender, RoutedEventArgs e) => RefreshSongEditorialPanel(DatabaseSongsGrid.SelectedItem as Song ?? _selectedSong);

    void RefreshSongEditorialPanel(Song? song)
    {
        if (EditorialSongTitle is null) return;
        if (song is null)
        {
            EditorialSongTitle.Text = "Selecteer één song";
            EditorialSummaryText.Text = "Per song krijg je hier rotatievraag, scoreopbouw, regels en alle toekomstige draaibeurten per station.";
            EditorialScoreText.Text = "-";
            if (EditorialScoreExplanationText is not null) EditorialScoreExplanationText.Text = "De technische score is geen percentage of rapportcijfer. Ze dient alleen om geldige songs voor dezelfde playlistpositie te rangschikken.";
            EditorialRulesText.Text = "";
            EditorialOccurrencesGrid.ItemsSource = null;
            EditorialStationProfilesGrid.ItemsSource = null;
            return;
        }

        var station = string.IsNullOrWhiteSpace(CurrentStation) ? "Alle zenders" : CurrentStation;
        var analysisHour = HoursGrid?.SelectedItem as HourBlock;
        var when = analysisHour?.HourStart ?? PlanningDate.Date.AddHours(DateTime.Now.Hour);
        var score = ScoreSong(song, when, station, analysisHour);
        var timeline = BuildCompleteSongTimeline(song);
        var history = timeline.Count(x => x.Kind == OccurrenceKind.History);
        var future = timeline.Count(x => x.Kind == OccurrenceKind.Future);
        var profile = song.GetProfile(station);
        var last = timeline.Where(x => x.Kind == OccurrenceKind.History && (station == "Alle zenders" || x.Station == station)).OrderByDescending(x => x.When).FirstOrDefault();
        var next = timeline.Where(x => x.Kind == OccurrenceKind.Future && (station == "Alle zenders" || x.Station == station)).OrderBy(x => x.When).FirstOrDefault();

        var rules = ExplainHardRuleBlocks(song, when, station, analysisHour);
        var stationSettings = StationSettings(station);
        var target = Math.Max(15, profile.TargetRotationMinutes > 0 ? profile.TargetRotationMinutes : stationSettings.DefaultTargetRotationMinutes);
        var minimum = Math.Max(0, profile.MinimumRotationMinutes > 0 ? profile.MinimumRotationMinutes : stationSettings.DefaultMinimumRotationMinutes);
        var maximum = Math.Max(target, profile.MaximumRotationMinutes > 0 ? profile.MaximumRotationMinutes : stationSettings.DefaultMaximumRotationMinutes);
        var rest = last is null ? (double?)null : (when - last.When).TotalMinutes;
        string demandLabel;
        string demandReason;
        if (rules.Count > 0)
        {
            demandLabel = "GEBLOKKEERD";
            demandReason = "Minstens één harde regel verhindert dat deze song nu gekozen wordt.";
        }
        else if (!rest.HasValue)
        {
            demandLabel = "ZEER HOOG";
            demandReason = "Er is geen eerdere draaibeurt gevonden; de song krijgt daarom extra rotatievraag.";
        }
        else if (rest.Value < minimum)
        {
            demandLabel = "TE VROEG";
            demandReason = $"Sinds de laatste draaibeurt zijn {rest.Value:0} minuten verstreken, minder dan het minimum van {minimum:0} minuten.";
        }
        else if (rest.Value < target * 0.75)
        {
            demandLabel = "LAAG";
            demandReason = $"De song is {rest.Value:0} minuten geleden gedraaid; het doel is ongeveer {target:0} minuten.";
        }
        else if (rest.Value <= target * 1.10)
        {
            demandLabel = "NORMAAL";
            demandReason = $"De rusttijd van {rest.Value:0} minuten ligt rond het doel van {target:0} minuten.";
        }
        else if (rest.Value <= maximum)
        {
            demandLabel = "HOOG";
            demandReason = $"De song zit met {rest.Value:0} minuten boven de doelrotatie van {target:0} minuten.";
        }
        else
        {
            demandLabel = "ZEER HOOG";
            demandReason = $"De song zit met {rest.Value:0} minuten voorbij de maximale richtwaarde van {maximum:0} minuten.";
        }

        EditorialSongTitle.Text = song.Display;
        EditorialSummaryText.Text = $"Station: {station} • categorie: {profile.PrimaryCategory} • {history} historische en {future} toekomstige draaibeurten gevonden. Laatste: {last?.WhenText ?? "onbekend"}. Volgende: {next?.WhenText ?? "nog niet gepland"}.";
        EditorialScoreText.Text = $"{demandLabel}  •  technische score {score:0.0}";
        if (EditorialScoreExplanationText is not null)
            EditorialScoreExplanationText.Text = demandReason + " De technische score is geen percentage: alleen kandidaten voor exact dezelfde playlistpositie worden ermee vergeleken. Een hogere waarde wint; bijvoorbeeld -20 staat boven -93 en +10 staat boven -20.";
        EditorialOccurrencesGrid.ItemsSource = timeline.OrderBy(x => x.When).ToList();
        EditorialStationProfilesGrid.ItemsSource = song.StationProfiles.OrderBy(x => x.StationName).ToList();

        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"Analyse voor {when:dd/MM/yyyy HH:mm} op {station}");
        sb.AppendLine($"Basispunten: prioriteit {profile.Priority} + energie {profile.Energy} × 3");
        sb.AppendLine($"Doelrotatie: {target} min • minimum {profile.MinimumRotationMinutes} min • maximum {profile.MaximumRotationMinutes} min");
        sb.AppendLine(rest.HasValue ? $"Rust sinds laatste draaibeurt: {rest.Value:0} min" : "Nog geen draaibeurt gevonden: hoge vraagbonus.");
        sb.AppendLine($"Variatie station: {stationSettings.RotationRandomnessPercent}% — alleen als tie-breaker tussen geldige kandidaten; harde regels worden nooit versoepeld.");
        sb.AppendLine();
        if (rules.Count == 0) sb.AppendLine("Harde regels: deze song is op dit analysemoment geldig.");
        else
        {
            sb.AppendLine("Harde blokkeringen op dit analysemoment:");
            foreach (var rule in rules) sb.AppendLine("• " + rule);
        }
        EditorialRulesText.Text = sb.ToString();
    }

    List<PlayOccurrence> BuildCompleteSongTimeline(Song song)
    {
        var rows = song.Occurrences.Select(x => new PlayOccurrence { When = x.When, Station = x.Station, Source = x.Source, Kind = x.Kind }).ToList();
        void AddFromHours(IEnumerable<HourBlock> hours, string sourcePrefix)
        {
            foreach (var hour in hours)
                foreach (var item in hour.Items.Where(x => x.SongId == song.Id))
                    rows.Add(new PlayOccurrence { When = item.Start, Station = hour.Station, Source = $"{sourcePrefix}: {hour.HourStart:dd/MM/yyyy HH:00} • {hour.TemplateName} • {item.Source}", Kind = item.Start < DateTime.Now ? OccurrenceKind.History : OccurrenceKind.Future });
        }
        AddFromHours(_hours, "Actuele playlist");
        foreach (var plan in _periodPlans) AddFromHours(plan.Value, $"Periodeplan {plan.Key:dd/MM/yyyy}");
        return rows.GroupBy(x => $"{x.When:O}|{x.Station}|{x.Source}|{x.Kind}", StringComparer.OrdinalIgnoreCase).Select(x => x.First()).OrderBy(x => x.When).ToList();
    }

    List<string> ExplainHardRuleBlocks(Song song, DateTime when, string stationName, HourBlock? currentHour, IReadOnlyList<PlaylistItem>? previousSnapshot = null, IReadOnlyList<SchedulerRule>? activeRulesSnapshot = null)
    {
        var blocked = new List<string>();
        var previous = previousSnapshot ?? PlannedItemsBefore(when, stationName, currentHour).ToList();
        blocked.AddRange(ExplainSeasonalBlocks182(song, when, stationName, previous));

        // 1.4.89: de kandidaat-analyse en de planner moeten exact dezelfde universele
        // itemplanning zien. Vroeger kon de UI "GELDIG" tonen terwijl PassesHardRules
        // de song alsnog afwees op AutoPlanning/dagdeel/station/programma/rest/max-per-uur.
        var isMusicItem189 = IsMusicItemType(song.ItemType);
        if ((isMusicItem189 || _settings.ImagingRespectItemAvailability)
            && !song.IsAllowedByItemPlanning(when, stationName, currentHour?.TemplateName, currentHour?.MusicTemplateName))
            blocked.Add($"Itemplanning staat deze song hier niet toe ({song.PlanningRuleSummary}).");
        if ((isMusicItem189 || _settings.ImagingRespectItemMinimumRest) && song.PlanningMinimumRestMinutes > 0)
        {
            var lastPlanned = previous.Where(x => x.SongId == song.Id && x.Start < when).OrderByDescending(x => x.Start).FirstOrDefault();
            var lastHistory = song.Occurrences.Where(x => x.Kind == OccurrenceKind.History && x.When < when && (x.Station == stationName || stationName == "Alle zenders")).OrderByDescending(x => x.When).FirstOrDefault();
            var lastWhen = new DateTime?[] { lastPlanned?.Start, lastHistory?.When }.Where(x => x.HasValue).Select(x => x!.Value).OrderByDescending(x => x).FirstOrDefault();
            if (lastWhen != default && (when - lastWhen).TotalMinutes < song.PlanningMinimumRestMinutes)
                blocked.Add($"Itemplanning minimumrust: vereist {song.PlanningMinimumRestMinutes} min, werkelijk {(when-lastWhen).TotalMinutes:0} min.");
        }
        if ((isMusicItem189 || _settings.ImagingRespectItemMaxPerHour) && song.PlanningMaxPerHour > 0)
        {
            var hourStart189 = new DateTime(when.Year, when.Month, when.Day, when.Hour, 0, 0, when.Kind);
            var count189 = previous.Count(x => x.SongId == song.Id && x.Start >= hourStart189 && x.Start < hourStart189.AddHours(1));
            if (count189 >= song.PlanningMaxPerHour)
                blocked.Add($"Itemplanning maximum per uur: limiet {song.PlanningMaxPerHour}, reeds {count189}.");
        }

        foreach (var rule in (activeRulesSnapshot ?? ActiveRules(when, song, stationName, currentHour).ToList()).Where(x => x.HardRule))
        {
            string? reason = null;
            if (MetadataRuleViolates(rule, song, when, previous))
            {
                var source = rule.StationId.HasValue ? StationLabel170(rule.StationId) : "Globaal";
                blocked.Add(MetadataRuleViolationText(rule, song) + $" [bron: {source} • {RuleGroupPath170(rule.Id)}]");
                continue;
            }
            if (RuleRuntimeHardViolation186(rule, song, when, stationName, currentHour, previous, out var runtimeReason186))
            {
                var source = rule.StationId.HasValue ? StationLabel170(rule.StationId) : "Globaal";
                blocked.Add(runtimeReason186 + $" [bron: {source} • {RuleGroupPath170(rule.Id)}]");
                continue;
            }
            switch (rule.Kind)
            {
                case RuleKind.MinimumTitleSeparation:
                case RuleKind.MinimumSongRest:
                case RuleKind.MinimumTrackSeparationInFolder:
                    var same = previous.Where(x => x.SongId == song.Id && x.Start < when).OrderByDescending(x => x.Start).FirstOrDefault();
                    var hist = song.Occurrences.Where(x => x.Kind == OccurrenceKind.History && (stationName == "Alle zenders" || x.Station == stationName) && x.When < when).OrderByDescending(x => x.When).FirstOrDefault();
                    var lastWhen = new DateTime?[] { same?.Start, hist?.When }.Where(x => x.HasValue).Select(x => x!.Value).OrderByDescending(x => x).FirstOrDefault();
                    if (lastWhen != default && (when - lastWhen).TotalMinutes < rule.Value) reason = $"{rule.Kind}: vereist {rule.Value} min, werkelijk {(when-lastWhen).TotalMinutes:0} min (laatste {lastWhen:dd/MM HH:mm}).";
                    break;
                case RuleKind.MinimumArtistSeparation:
                    {
                        var artist = previous.Where(x => x.Start < when && PlannedMusicHasArtist(x, song.Artist)).OrderByDescending(x => x.Start).FirstOrDefault();
                        var artistHistory = LatestArtistHistoryBefore(song, when, stationName);
                        var plannedWhen = artist?.Start;
                        var latestWhen = new DateTime?[] { plannedWhen, artistHistory }.Where(x => x.HasValue).Select(x => x!.Value).OrderByDescending(x => x).FirstOrDefault();
                        if (latestWhen != default && (when - latestWhen).TotalMinutes < rule.Value)
                        {
                            reason = artist is not null
                                ? $"Artiestscheiding: vereist {rule.Value} min, werkelijk {(when-latestWhen).TotalMinutes:0} min na {artist.Artist} – {artist.Title} (dezelfde artiest/deelnemer in een samenwerking)."
                                : $"Artiestscheiding: vereist {rule.Value} min, werkelijk {(when-latestWhen).TotalMinutes:0} min sinds een eerdere song met dezelfde artiest/deelnemer.";
                        }
                    }
                    break;
                case RuleKind.SlidingDayOffsetWindow:
                    {
                        var windowMinutes = Math.Max(0, rule.Value) * 60.0;
                        var previousDay = when.Date.AddDays(-1);
                        double ClockDistance(DateTime t)
                        {
                            var diff = Math.Abs(when.TimeOfDay.TotalMinutes - t.TimeOfDay.TotalMinutes);
                            return Math.Min(diff, 1440 - diff);
                        }
                        var priorPlanned = previous.Where(x => x.SongId == song.Id && x.Start.Date == previousDay).OrderByDescending(x => x.Start).FirstOrDefault();
                        var priorHistory = song.Occurrences.Where(x => x.Kind == OccurrenceKind.History && x.When < when && x.When.Date == previousDay && (stationName == "Alle zenders" || x.Station == stationName)).OrderByDescending(x => x.When).FirstOrDefault();
                        var priorTimes = new DateTime?[] { priorPlanned?.Start, priorHistory?.When }.Where(x => x.HasValue).Select(x => x!.Value).ToList();
                        var conflict = priorTimes.OrderBy(ClockDistance).FirstOrDefault();
                        if (windowMinutes > 0 && conflict != default && ClockDistance(conflict) < windowMinutes)
                            reason = $"Glijdend dag-offsetvenster: gisteren speelde deze song om {conflict:HH:mm}; vandaag moet hij minstens {rule.Value} uur van dat kloktijdstip verschuiven (verschil {ClockDistance(conflict) / 60.0:0.0} u).";
                    }
                    break;
                case RuleKind.PreventDuplicateAudio:
                    if (previous.Any(x => x.SongId == song.Id)) reason = "Dezelfde song/audio staat al eerder in de beoordeelde playlistperiode.";
                    break;
                case RuleKind.MaximumArtistPlaysPerHour:
                    var count = previous.Count(x => x.Start >= when.Date.AddHours(when.Hour) && PlannedMusicHasArtist(x, song.Artist));
                    if (count >= rule.Value) reason = $"Maximum artiestplays per uur: limiet {rule.Value}, reeds {count} song(s) met dezelfde artiest/deelnemer.";
                    break;
                case RuleKind.MaximumPlaysPerDay:
                    var dayCount = previous.Count(x => x.Start.Date == when.Date && x.SongId == song.Id);
                    if (dayCount >= rule.Value) reason = $"Maximum plays per dag: limiet {rule.Value}, reeds {dayCount}.";
                    break;
                case RuleKind.MaximumSongDuration:
                    if (song.Duration.TotalSeconds > rule.Value) reason = $"Songduur {song.DurationText} is langer dan maximum {rule.Value:0} sec.";
                    break;
                case RuleKind.MinimumSongDuration:
                    if (song.Duration.TotalSeconds < rule.Value) reason = $"Songduur {song.DurationText} is korter dan minimum {rule.Value:0} sec.";
                    break;
                case RuleKind.DaypartRestriction:
                    if (rule.SecondaryValue > 0)
                    {
                        var allowed = rule.Value <= rule.SecondaryValue ? when.Hour >= rule.Value && when.Hour < rule.SecondaryValue : when.Hour >= rule.Value || when.Hour < rule.SecondaryValue;
                        if (!allowed) reason = $"Dagdeelbeperking: alleen toegestaan van {rule.Value:00}:00 tot {rule.SecondaryValue:00}:00.";
                    }
                    break;
            }
            if (!string.IsNullOrWhiteSpace(reason))
            {
                var source = rule.StationId.HasValue ? StationLabel170(rule.StationId) : "Globaal";
                blocked.Add(reason + $" [bron: {source} • {RuleGroupPath170(rule.Id)}]");
            }
        }
        if (!song.IsAllowedAt(when.Hour)) blocked.Add($"Songprofiel staat afspelen om {when.Hour:00}:00 niet toe (venster {song.StartHour:00}:00–{song.EndHour:00}:00)." );
        return blocked;
    }

    void UpdatePlaylistSelectionAnalysis(PlaylistItem item)
    {
        if (PlaylistSelectionAnalysisBox is null) return;
        var hour = HoursGrid?.SelectedItem as HourBlock;
        if (item.IsPlanningError && hour is not null)
        {
            var block = _musicBlocks.FirstOrDefault(x => x.Name.Equals(item.PlanningBlockName, StringComparison.OrdinalIgnoreCase));
            var position = block?.Positions.FirstOrDefault(x => x.BlockNumber == item.PlanningBlockNumber && x.Order == item.PlanningPositionOrder);
            if (position is null) { PlaylistSelectionAnalysisBox.Text = item.ErrorReason; return; }
            var all = CandidateSongs(position, item.Start)
                .Concat(AlternateCategoryCandidateGroups186(position, item.Start, hour.Station, hour).SelectMany(x => x.Songs))
                .DistinctBy(x => x.Id)
                .Take(Math.Max(50, _settings.CandidatePoolSize)).ToList();
            var previous189 = PlannedItemsBefore(item.Start, hour.Station, hour).ToList();
            var flattened189 = _ruleGroups.SelectMany(g => FlattenRuleGroupWithDepth(g, 0)).ToList();
            var ranked = all.Select(s =>
            {
                var active189 = ActiveRules(item.Start, s, hour.Station, hour, flattened189).ToList();
                var rules189 = ExplainHardRuleBlocks(s, item.Start, hour.Station, hour, previous189, active189);
                var passes189 = rules189.Count == 0 && PassesHardRules(s, item.Start, hour.Station, hour, previous189, activeRulesSnapshot: active189);
                if (!passes189 && rules189.Count == 0) rules189.Add("Interne plannerbeperking: kandidaat faalt de finale hard-rule evaluator.");
                return new { Song = s, Score = ScoreSong(s, item.Start, hour.Station, hour, previous189, position, item.PlanningContext, activeRulesSnapshot: active189), Rules = rules189, Passes = passes189 };
            })
                .OrderByDescending(x => x.Passes).ThenByDescending(x => x.Score).Take(12).ToList();
            var sb = new System.Text.StringBuilder();
            sb.AppendLine(item.ErrorLocation);
            sb.AppendLine(item.ErrorReason);
            sb.AppendLine();
            sb.AppendLine("Beste kandidaten:");
            var n = 1;
            foreach (var row in ranked)
            {
                sb.AppendLine($"{n++}. {row.Song.Artist} – {row.Song.Title} • score {row.Score:0.0} • {(row.Passes ? "GELDIG" : "GEBLOKKEERD")}");
                foreach (var reason in row.Rules.Take(3)) sb.AppendLine("   - " + reason);
            }
            PlaylistSelectionAnalysisBox.Text = sb.ToString();
            return;
        }
        if (item.SongId.HasValue)
        {
            var song = _songs.FirstOrDefault(x => x.Id == item.SongId.Value);
            if (song is not null)
            {
                var timeline = BuildCompleteSongTimeline(song);
                var before = hour?.Items.Where(x => x.Start < item.Start).OrderByDescending(x => x.Start).FirstOrDefault();
                var after = hour?.Items.Where(x => x.Start > item.Start).OrderBy(x => x.Start).FirstOrDefault();
                var imagingBefore = before?.Type is "Jingle" or "Promo" or "TOTH";
                var imagingAfter = after?.Type is "Jingle" or "Promo" or "TOTH";
                PlaylistSelectionAnalysisBox.Text = $"{song.Display}\nScore op deze positie: {ScoreSong(song, item.Start, item.Station, hour):0.0}\nLaatste: {timeline.Where(x=>x.Kind==OccurrenceKind.History && x.When<item.Start).OrderByDescending(x=>x.When).FirstOrDefault()?.WhenText ?? "onbekend"}\nVolgende: {timeline.Where(x=>x.Kind==OccurrenceKind.Future && x.When>item.Start).OrderBy(x=>x.When).FirstOrDefault()?.WhenText ?? "geen"}\nImaging vóór: {(imagingBefore ? "ja" : "nee")} • imaging na: {(imagingAfter ? "ja" : "nee")}\nBron: {item.Source}";
                return;
            }
        }
        PlaylistSelectionAnalysisBox.Text = $"{item.Type} • {item.Title}\nStart: {item.StartText}\nBron: {item.Source}";
    }

    void LoadItemPlanningEditor(Song song)
    {
        if (ItemPlanningEnabledCheck is null) return;
        ItemPlanningEnabledCheck.IsChecked = song.AutoPlanningEnabled;
        ItemPlanningStationsEdit.Text = string.IsNullOrWhiteSpace(song.PlanningStationsCsv) ? "Alle" : song.PlanningStationsCsv;
        ItemPlanningDaysEdit.Text = string.IsNullOrWhiteSpace(song.PlanningDaysCsv) ? "Ma,Di,Wo,Do,Vr,Za,Zo" : song.PlanningDaysCsv;
        ItemPlanningWindowsEdit.Text = song.PlanningTimeWindows ?? "";
        ItemPlanningProgramsEdit.Text = string.IsNullOrWhiteSpace(song.PlanningProgramsCsv) ? "Alle" : song.PlanningProgramsCsv;
        ItemPlanningFromPicker.SelectedDate = song.PlanningValidFrom;
        ItemPlanningToPicker.SelectedDate = song.PlanningValidTo;
        ItemPlanningWeightEdit.Text = song.PlanningWeight.ToString(CultureInfo.InvariantCulture);
        ItemPlanningRestEdit.Text = song.PlanningMinimumRestMinutes.ToString(CultureInfo.InvariantCulture);
        ItemPlanningMaxPerHourEdit.Text = song.PlanningMaxPerHour.ToString(CultureInfo.InvariantCulture);
        ItemPlanningSummaryText.Text = song.PlanningRuleSummary;
    }

    void SaveItemPlanningRules_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedSong is null) { WpfMessageBox.Show("Selecteer eerst één database-item."); return; }
        if (!int.TryParse(ItemPlanningWeightEdit.Text.Trim(), out var weight) || weight < 0 || weight > 1000) { WpfMessageBox.Show("Gewicht moet tussen 0 en 1000 liggen."); return; }
        if (!int.TryParse(ItemPlanningRestEdit.Text.Trim(), out var rest) || rest < 0 || rest > 100000) { WpfMessageBox.Show("Minimum rust bevat geen geldige waarde."); return; }
        if (!int.TryParse(ItemPlanningMaxPerHourEdit.Text.Trim(), out var maxPerHour) || maxPerHour < 0 || maxPerHour > 1000) { WpfMessageBox.Show("Maximum per uur moet 0 t.e.m. 1000 zijn."); return; }
        if (!Song.ValidatePlanningTimeWindows(ItemPlanningWindowsEdit.Text, out var windowError)) { WpfMessageBox.Show(windowError); return; }

        _selectedSong.AutoPlanningEnabled = ItemPlanningEnabledCheck.IsChecked == true;
        _selectedSong.PlanningStationsCsv = string.IsNullOrWhiteSpace(ItemPlanningStationsEdit.Text) ? "Alle" : ItemPlanningStationsEdit.Text.Trim();
        _selectedSong.PlanningDaysCsv = string.IsNullOrWhiteSpace(ItemPlanningDaysEdit.Text) ? "Ma,Di,Wo,Do,Vr,Za,Zo" : ItemPlanningDaysEdit.Text.Trim();
        _selectedSong.PlanningTimeWindows = ItemPlanningWindowsEdit.Text.Trim();
        _selectedSong.PlanningProgramsCsv = string.IsNullOrWhiteSpace(ItemPlanningProgramsEdit.Text) ? "Alle" : ItemPlanningProgramsEdit.Text.Trim();
        _selectedSong.PlanningValidFrom = ItemPlanningFromPicker.SelectedDate?.Date;
        _selectedSong.PlanningValidTo = ItemPlanningToPicker.SelectedDate?.Date;
        _selectedSong.PlanningWeight = weight;
        _selectedSong.PlanningMinimumRestMinutes = rest;
        _selectedSong.PlanningMaxPerHour = maxPerHour;
        ItemPlanningSummaryText.Text = _selectedSong.PlanningRuleSummary;
        DatabaseSongsGrid.Items.Refresh();
        StatusText.Text = $"Planningregels opgeslagen voor {_selectedSong.Display}.";
    }

    void ItemTypeEdit_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingSong || _selectedSong is null) return;
        var value = ItemTypeEdit.SelectedItem?.ToString()?.Trim();
        if (string.IsNullOrWhiteSpace(value)) return;
        _selectedSong.ItemType = value;
        QueueMmdSync(_selectedSong);
        _databaseGridRefreshTimer.Stop();
        _databaseGridRefreshTimer.Start();
    }

    void SongEditor_Changed(object sender, TextChangedEventArgs e)
    {
        if (_loadingSong || _selectedSong is null) return;
        _selectedSong.Artist = ArtistEdit.Text; _selectedSong.Title = TitleEdit.Text; _selectedSong.AllFolders = FoldersEdit.Text; _selectedSong.Genre = GenreEdit.Text; _selectedSong.Language = LanguageEdit.Text.Trim();
        if (ReferenceEquals(sender, LanguageEdit)) _selectedSong.LanguageSource = string.IsNullOrWhiteSpace(_selectedSong.Language) ? "" : "Handmatig";
        int.TryParse(YearEdit.Text, out var year); _selectedSong.Year = year; int.TryParse(BpmEdit.Text, out var bpm); _selectedSong.Bpm = bpm;
        _selectedSong.SoundCode = SoundCodeEdit.Text; _selectedSong.ArtistGroup = ArtistGroupEdit.Text; _selectedSong.TitleGroup = TitleGroupEdit.Text; double.TryParse(GainEdit.Text, out var gain); _selectedSong.GainDb = gain;
        if (ReferenceEquals(sender, FoldersEdit)) _databaseFolderIndexDirty = true;
        QueueMmdSync(_selectedSong);
        _databaseGridRefreshTimer.Stop();
        _databaseGridRefreshTimer.Start();
    }

    void PlaySelectedSong_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedSong is null) { AudioStatusText.Text = "Selecteer eerst een song."; return; }
        StopDetachedDatabasePreviews195();
        string playablePath;
        try { playablePath = ResolveAuditionAudioPath1505(_selectedSong); }
        catch (Exception ex) { AudioStatusText.Text = "Audio kon niet van Rotation One Server worden opgehaald: " + ex.Message; return; }
        if (string.IsNullOrWhiteSpace(playablePath) || !File.Exists(playablePath))
        {
            AudioStatusText.Text = "Audio niet gevonden. Klik op 'Song localiseren…' om het audiobestand aan deze song te koppelen.";
            return;
        }

        try
        {
            if (!_openedAudioPath.Equals(playablePath, StringComparison.OrdinalIgnoreCase) || !_bassDatabasePlayer.HasStream)
            {
                _bassDatabasePlayer.Open(playablePath);
                _bassDatabasePlayer.SetGainDb(_selectedSong.GainDb);
                _openedAudioPath = playablePath;
                _playheadSeconds = 0;
                if (_selectedSong.Duration <= TimeSpan.Zero && _bassDatabasePlayer.DurationSeconds > 0)
                    _selectedSong.Duration = TimeSpan.FromSeconds(_bassDatabasePlayer.DurationSeconds);
            }
            try { _player.Stop(); _player.Close(); } catch { }
            _bassDatabasePlayer.SetGainDb(_selectedSong.GainDb);
            _databaseUsingBass = true;
            _bassAuditionFallbackReason = "";
            _databaseAudioPlaying = true;
            _bassDatabasePlayer.Play();
            StartDatabaseRealtimeCursor(_bassDatabasePlayer.PositionSeconds);
            SetBassBackendStatus198("Database", "BASS native", "");
            UpdatePlaybackStatus($"Speelt • BASS • open {_bassDatabasePlayer.LastOpenMilliseconds:0} ms • start {_bassDatabasePlayer.LastPlayMilliseconds:0} ms");
            return;
        }
        catch (Exception bassEx)
        {
            _databaseUsingBass = false;
            _bassAuditionFallbackReason = bassEx.Message;
            SetBassBackendStatus198("Database", "WPF fallback", _bassAuditionFallbackReason);
            try { _bassDatabasePlayer.Close(); } catch { }
        }

        try
        {
            if (!_openedAudioPath.Equals(playablePath, StringComparison.OrdinalIgnoreCase) || _player.Source is null)
            {
                _player.Open(new Uri(playablePath));
                _openedAudioPath = playablePath;
                _playheadSeconds = 0;
            }
            _databaseAudioPlaying = true;
            _player.Play();
            StartDatabaseRealtimeCursor(_playheadSeconds);
            UpdatePlaybackStatus("Speelt (WPF fallback)");
        }
        catch (Exception ex) { AudioStatusText.Text = ex.Message + (string.IsNullOrWhiteSpace(_bassAuditionFallbackReason) ? "" : " • BASS: " + _bassAuditionFallbackReason); }
    }

    void LocateSelectedSong_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedSong is null)
        {
            WpfMessageBox.Show("Selecteer eerst een song in de database.", "Song localiseren", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var current = ResolveSongAudioPath(_selectedSong);
        var dlg = new WpfOpenFileDialog
        {
            Title = $"Audiobestand zoeken voor {_selectedSong.Display}",
            Filter = "Audiobestanden|*.mp3;*.wav;*.flac;*.m4a;*.aac;*.ogg;*.wma|Alle bestanden|*.*",
            CheckFileExists = true,
            Multiselect = false
        };
        try
        {
            var candidate = !string.IsNullOrWhiteSpace(current) ? current : _selectedSong.FileName;
            var folder = string.IsNullOrWhiteSpace(candidate) ? "" : IOPath.GetDirectoryName(NormalizeWindowsPath(candidate));
            if (!string.IsNullOrWhiteSpace(folder) && Directory.Exists(folder)) dlg.InitialDirectory = folder;
            if (!string.IsNullOrWhiteSpace(candidate)) dlg.FileName = IOPath.GetFileName(candidate);
        }
        catch { }

        if (dlg.ShowDialog() != true) return;
        var selectedPath = NormalizeWindowsPath(dlg.FileName);
        if (string.IsNullOrWhiteSpace(selectedPath) || !File.Exists(selectedPath))
        {
            AudioStatusText.Text = "Het gekozen audiobestand bestaat niet.";
            return;
        }

        _databaseAudioPlaying = false;
        StopDatabaseRealtimeCursor(false);
        try { _bassDatabasePlayer.Close(); } catch { }
        try { _player.Stop(); _player.Close(); } catch { }
        _databaseUsingBass = false;
        _openedAudioPath = "";
        _playheadSeconds = 0;
        _selectedSong.ManualLocalFileName = selectedPath;
        _selectedSong.LocalFileName = selectedPath;
        _selectedSong.PathResolutionInfo = "Handmatig gelokaliseerd";
        QueueMmdSync(_selectedSong);
        _waveformCache.Remove(_selectedSong.Id);
        DatabaseSongsGrid.Items.Refresh();
        AudioStatusText.Text = "Song gelokaliseerd: " + selectedPath;
        StatusText.Text = $"Audiobestand gekoppeld aan {_selectedSong.Display}. Deze handmatige locatie blijft bewaard bij een database-refresh.";

        if (!string.IsNullOrWhiteSpace(_currentProjectPath))
        {
            try { SaveProjectToPath(_currentProjectPath, false); }
            catch (Exception ex) { StatusText.Text += " Opslaan mislukt: " + ex.Message; }
        }
        _ = LoadWaveformForSelectedSongAsync();
    }
    void PauseSelectedSong_Click(object sender, RoutedEventArgs e)
    {
        if (_databaseUsingBass && _bassDatabasePlayer.HasStream)
        {
            _playheadSeconds = Math.Max(0, _bassDatabasePlayer.PositionSeconds);
            _bassDatabasePlayer.Pause();
        }
        else
        {
            if (_player.Source is not null) _playheadSeconds = Math.Max(0, _player.Position.TotalSeconds);
            _player.Pause();
        }
        _databaseAudioPlaying = false;
        StopDatabaseRealtimeCursor(false);
        UpdateDatabasePlayheadOverlay(false);
        UpdatePlaybackStatus("Gepauzeerd");
    }
    void StopSelectedSong_Click(object sender, RoutedEventArgs e)
    {
        _databaseAudioPlaying = false;
        StopDatabaseRealtimeCursor(false);
        if (_databaseUsingBass) _bassDatabasePlayer.Stop(true);
        else
        {
            _player.Stop();
            _player.Position = TimeSpan.Zero;
        }
        _playheadSeconds = 0;
        UpdateDatabasePlayheadOverlay(false);
        AudioStatusText.Text = "Gestopt";
    }

    void UpdatePlaybackStatus(string prefix = "Speelt")
    {
        if (_selectedSong is null) return;
        var total = _selectedSong.Duration;
        if (total <= TimeSpan.Zero && _databaseUsingBass && _bassDatabasePlayer.DurationSeconds > 0)
            total = TimeSpan.FromSeconds(_bassDatabasePlayer.DurationSeconds);
        if (total <= TimeSpan.Zero && _player.NaturalDuration.HasTimeSpan) total = _player.NaturalDuration.TimeSpan;
        var engine = _databaseUsingBass
            ? " • Engine: BASS native" + (_bassDatabasePlayer.BufferUnderruns > 0 ? $" • bufferherstel {_bassDatabasePlayer.BufferUnderruns}×" : "")
            : (!string.IsNullOrWhiteSpace(_bassAuditionFallbackReason)
                ? $" • Engine: WPF fallback • BASS niet actief: {_bassAuditionFallbackReason}"
                : "");
        AudioStatusText.Text = $"{prefix}: {_selectedSong.Display} • {TimeSpan.FromSeconds(Math.Max(0, _playheadSeconds)).ToString(@"mm\:ss\.fff")} / {(total > TimeSpan.Zero ? total.ToString(@"mm\:ss\.fff") : "--:--")}{engine}";
    }

    void WaveformCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left || _selectedSong is null) return;
        var seconds = DatabaseWaveformPointToSeconds(e.GetPosition(WaveformCanvas).X);
        _databaseCursorWasPlayingBeforeDrag = _databaseAudioPlaying;
        _databaseCursorDragging = true;
        try { DbWaveformSurface?.CaptureMouse(); } catch { }

        // Eén klik verplaatst de cursor onmiddellijk zonder audio-I/O of waveform redraw.
        // Dubbelklik behoudt het bestaande gedrag: meteen vanaf dat punt beluisteren.
        SetDatabaseCursorVisualOnly(seconds);
        if (e.ClickCount >= 2)
        {
            _databaseCursorDragging = false;
            try { DbWaveformSurface?.ReleaseMouseCapture(); } catch { }
            SetDatabasePlayhead(seconds, true);
        }
        e.Handled = true;
    }

    void CreateDefaultMarkers_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedSong is null) return; _selectedSong.CueMarkers.Clear(); var d = Math.Max(1, _selectedSong.Duration.TotalSeconds);
        _selectedSong.CueMarkers.Add(new CueMarker { Name = "Cue In", Seconds = 0 }); _selectedSong.CueMarkers.Add(new CueMarker { Name = "Fade In", Seconds = 0.2 }); _selectedSong.CueMarkers.Add(new CueMarker { Name = "Start Next", Seconds = Math.Max(0, d - 8) }); _selectedSong.CueMarkers.Add(new CueMarker { Name = "Fade Out", Seconds = Math.Max(0, d - 5) }); _selectedSong.CueMarkers.Add(new CueMarker { Name = "Cue Out", Seconds = d }); QueueMmdSync(_selectedSong); DrawWaveformMarkers();
    }
    void AddCueMarker_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedSong is null) return;
        var marker = new CueMarker { Name = "Vrije marker", Seconds = ClampDatabaseMarkerSeconds(_playheadSeconds), Source = "Lokaal" };
        _selectedSong.CueMarkers.Add(marker);
        QueueMmdSync(_selectedSong);
        SelectDatabaseCueMarker(marker);
        DrawWaveformMarkers();
    }

    void DeleteCueMarker_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedSong is not null && CueMarkersGrid.SelectedItem is CueMarker marker)
        {
            InvalidateGeneratedHookIfMarker(_selectedSong, marker.Name);
            _selectedSong.CueMarkers.Remove(marker);
            QueueMmdSync(_selectedSong);
            CueMarkersGrid.Items.Refresh();
        }
        DrawWaveformMarkers();
    }

    void DbCuePointButton_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedSong is null || sender is not Button button || button.Tag is not string requestedName) return;
        var requestedCanonical = CanonicalMixMarkerName(requestedName);
        var marker = _selectedSong.CueMarkers.FirstOrDefault(x =>
            string.Equals(CanonicalMixMarkerName(x.Name), requestedCanonical, StringComparison.OrdinalIgnoreCase));

        // 1.4.48: een markerknop betekent voortaan letterlijk "dit is hier mijn Cue In/Ramp/...".
        // Geen Shift meer nodig. Ctrl+klik blijft beschikbaar als snelle navigatie naar een bestaand punt.
        if (marker is not null && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
        {
            SelectDatabaseCueMarker(marker);
            SetDatabasePlayhead(marker.Seconds, false);
            CenterDatabaseWaveformOnSeconds(marker.Seconds);
            AudioStatusText.Text = $"Naar {requestedName}: {FormatDatabaseMarkerTime(marker.Seconds)}.";
            return;
        }

        var seconds = ClampDatabaseMarkerSeconds(_playheadSeconds);
        if (marker is null)
        {
            marker = new CueMarker
            {
                Name = requestedName,
                Seconds = seconds,
                Source = "Lokaal"
            };
            _selectedSong.CueMarkers.Add(marker);
            AudioStatusText.Text = $"{requestedName} aangemaakt op cursor {FormatDatabaseMarkerTime(seconds)}.";
        }
        else
        {
            marker.Seconds = seconds;
            marker.Source = "Lokaal";
            AudioStatusText.Text = $"{requestedName} direct op cursor gezet: {FormatDatabaseMarkerTime(seconds)}.";
        }

        InvalidateGeneratedHookIfMarker(_selectedSong, requestedName);
        SelectDatabaseCueMarker(marker);
        CueMarkersGrid.Items.Refresh();
        QueueMmdSync(_selectedSong);
        DrawDatabaseCueMarkerOverlay();
    }

    void DbSetSelectedMarkerAtCursor_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedSong is null || CueMarkersGrid.SelectedItem is not CueMarker marker)
        {
            AudioStatusText.Text = "Selecteer eerst een marker in de lijst.";
            return;
        }
        marker.Seconds = ClampDatabaseMarkerSeconds(_playheadSeconds);
        marker.Source = "Lokaal";
        InvalidateGeneratedHookIfMarker(_selectedSong, marker.Name);
        CueMarkersGrid.Items.Refresh();
        QueueMmdSync(_selectedSong);
        DrawWaveformMarkers();
        AudioStatusText.Text = $"{marker.Name} staat nu op {FormatDatabaseMarkerTime(marker.Seconds)}.";
    }

    void DbGoToSelectedMarker_Click(object sender, RoutedEventArgs e)
    {
        if (CueMarkersGrid.SelectedItem is not CueMarker marker)
        {
            AudioStatusText.Text = "Selecteer eerst een marker in de lijst.";
            return;
        }
        SetDatabasePlayhead(marker.Seconds, false);
        CenterDatabaseWaveformOnSeconds(marker.Seconds);
        AudioStatusText.Text = $"Naar {marker.Name}: {FormatDatabaseMarkerTime(marker.Seconds)}.";
    }

    double ClampDatabaseMarkerSeconds(double seconds)
    {
        var total = _selectedSong?.Duration.TotalSeconds ?? 0;
        if (total <= 0 && _databaseUsingBass && _bassDatabasePlayer.DurationSeconds > 0) total = _bassDatabasePlayer.DurationSeconds;
        if (total <= 0 && _player.NaturalDuration.HasTimeSpan) total = _player.NaturalDuration.TimeSpan.TotalSeconds;
        return Math.Max(0, total > 0 ? Math.Min(total, seconds) : seconds);
    }

    static string FormatDatabaseMarkerTime(double seconds) =>
        TimeSpan.FromSeconds(Math.Max(0, seconds)).ToString(@"mm\:ss\.fff");

    void SelectDatabaseCueMarker(CueMarker marker)
    {
        CueMarkersGrid.SelectedItem = marker;
        CueMarkersGrid.ScrollIntoView(marker);
    }

    void SetDatabasePlayhead(double seconds, bool startPlayback)
    {
        var safe = ClampDatabaseMarkerSeconds(seconds);
        _playheadSeconds = safe;
        var shouldBePlaying = startPlayback || _databaseAudioPlaying;
        string path;
        try { path = ResolveAuditionAudioPath1505(_selectedSong); }
        catch (Exception ex) { AudioStatusText.Text = "Audio kon niet van Rotation One Server worden opgehaald: " + ex.Message; return; }
        if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
        {
            try
            {
                if (!_openedAudioPath.Equals(path, StringComparison.OrdinalIgnoreCase) || !_bassDatabasePlayer.HasStream)
                {
                    _bassDatabasePlayer.Open(path);
                    if (_selectedSong is not null) _bassDatabasePlayer.SetGainDb(_selectedSong.GainDb);
                    _openedAudioPath = path;
                }
                try { _player.Stop(); _player.Close(); } catch { }
                _databaseUsingBass = true;
                _bassAuditionFallbackReason = "";
                _bassDatabasePlayer.Seek(safe);
                _databaseAudioPlaying = shouldBePlaying;
                if (shouldBePlaying) _bassDatabasePlayer.Play();
                else _bassDatabasePlayer.Pause();
                if (_databaseAudioPlaying) StartDatabaseRealtimeCursor(safe);
                else StopDatabaseRealtimeCursor(false);
            }
            catch (Exception bassEx)
            {
                _databaseUsingBass = false;
                _bassAuditionFallbackReason = bassEx.Message;
                try
                {
                    if (!_openedAudioPath.Equals(path, StringComparison.OrdinalIgnoreCase) || _player.Source is null)
                    {
                        _pendingSeekSeconds = safe;
                        _playWhenMediaOpened = shouldBePlaying;
                        _player.Open(new Uri(path, UriKind.Absolute));
                        _openedAudioPath = path;
                    }
                    else
                    {
                        _player.Position = TimeSpan.FromSeconds(safe);
                        _databaseAudioPlaying = shouldBePlaying;
                        if (shouldBePlaying) _player.Play();
                        else _player.Pause();
                        if (_databaseAudioPlaying) StartDatabaseRealtimeCursor(safe);
                        else StopDatabaseRealtimeCursor(false);
                    }
                }
                catch (Exception ex) { AudioStatusText.Text = ex.Message + " • BASS: " + bassEx.Message; }
            }
        }
        if (_databasePlayheadVisual is null) DrawWaveformMarkers();
        else UpdateDatabasePlayheadOverlay(false);
    }
    void WaveformCanvas_SizeChanged(object sender, SizeChangedEventArgs e) => DrawWaveformMarkers();
    void ReloadWaveform_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedSong is null) return;
        _waveformCache.Remove(_selectedSong.Id);
        _ = LoadWaveformForSelectedSongAsync();
    }

    async void RunAutoCueForSelection_Click(object sender, RoutedEventArgs e)
    {
        var songs = DatabaseSongsGrid.SelectedItems.Cast<Song>().ToList();
        if (songs.Count == 0 && _selectedSong is not null) songs.Add(_selectedSong);
        if (songs.Count == 0)
        {
            WpfMessageBox.Show("Selecteer eerst één of meerdere database-items.", "AutoCue", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var completed = 0;
        var failed = new List<string>();
        foreach (var song in songs)
        {
            string path;
            try { path = await ResolveAuditionAudioPathAsync1505(song); }
            catch (Exception ex) { failed.Add($"{song.Display}: serveraudio niet bereikbaar ({ex.Message})"); continue; }
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                failed.Add($"{song.Display}: lokaal/serverbestand niet gevonden");
                continue;
            }
            try
            {
                AudioStatusText.Text = $"AutoCue analyseren {completed + failed.Count + 1}/{songs.Count}: {song.Display}";
                var bins = Math.Clamp(_settings.WaveformCacheBins, 2000, 100000);
                var waveform = await Task.Run(() => TryLoadWaveformDiskCache(path, bins, CancellationToken.None) ?? ReadWaveformPeaks(path, bins, CancellationToken.None));
                if (waveform.Length == 0)
                {
                    failed.Add($"{song.Display}: waveform leeg");
                    continue;
                }
                _waveformCache[song.Id] = waveform;
                ApplyAutoCue(song, waveform, force: true);
                completed++;
            }
            catch (Exception ex)
            {
                failed.Add($"{song.Display}: {ex.Message}");
            }
        }

        CueMarkersGrid.Items.Refresh();
        DrawWaveformMarkers();
        AudioStatusText.Text = failed.Count == 0
            ? $"AutoCue toegepast op {completed} item(s)."
            : $"AutoCue: {completed} gelukt, {failed.Count} mislukt. Eerste fout: {failed[0]}";
    }

    void OpenAutoCueSettings_Click(object sender, RoutedEventArgs e)
    {
        MainTabs.SelectedItem = SettingsTab;
        Dispatcher.BeginInvoke(new Action(() => AutoCueOnImportCheck.BringIntoView()), DispatcherPriority.Background);
        StatusText.Text = "AutoCue-instellingen staan in Settings onder ‘Waveformcache & AutoCue’.";
    }

    async Task LoadWaveformForSelectedSongAsync()
    {
        // Annuleren is normaal wanneer de gebruiker snel een andere song kiest.
        // We laten de worker daarom netjes terugkeren in plaats van een
        // OperationCanceledException te gooien die Visual Studio als crash toont.
        var previousCts = _waveformCts;
        _waveformCts = new CancellationTokenSource();
        previousCts?.Cancel();
        previousCts?.Dispose();

        var token = _waveformCts.Token;
        var song = _selectedSong;
        if (song is null) { DrawWaveformMarkers(); return; }

        var path = await ResolveAuditionAudioPathAsync1505(song);
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            AudioStatusText.Text = RemoteClientService1505.IsRemoteSession
                ? "Waveform niet beschikbaar: audio kon niet van de Rotation One Server worden opgehaald."
                : "Waveform niet beschikbaar: lokaal bestand niet gevonden. Klik op 'Song localiseren…'.";
            DrawWaveformMarkers();
            return;
        }

        if (_waveformCache.ContainsKey(song.Id)) { DrawWaveformMarkers(); return; }
        AudioStatusText.Text = "Waveformcache wordt gecontroleerd…";

        try
        {
            var bins = Math.Clamp(_settings.WaveformCacheBins, 2000, 100000);
            var cached = _settings.PersistWaveformCache ? await Task.Run(() => TryLoadWaveformDiskCache(path, bins, token)) : null;
            var peaks = cached ?? await Task.Run(() => ReadWaveformPeaks(path, bins, token));
            if (token.IsCancellationRequested || peaks.Length == 0 || _selectedSong?.Id != song.Id) return;

            _waveformCache[song.Id] = peaks;
            if (cached is null && _settings.PersistWaveformCache)
                _ = Task.Run(() => SaveWaveformDiskCache(path, bins, peaks));
            AudioStatusText.Text = cached is null ? $"Waveform gegenereerd en lokaal opgeslagen • {song.Display}" : $"Waveform direct uit lokale cache • {song.Display}";
            DrawWaveformMarkers();
        }
        catch (Exception ex)
        {
            // Annulering is geen fout en mag de applicatie nooit sluiten.
            if (token.IsCancellationRequested) return;
            AudioStatusText.Text = "Waveform kon niet worden gelezen: " + ex.Message;
            DrawWaveformMarkers();
        }
    }

    string WaveformCacheRoot()
    {
        var configured = _settings.WaveformCacheFolder?.Trim();
        var root = string.IsNullOrWhiteSpace(configured)
            ? IOPath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VersuzMusicPlanner", "WaveformCache")
            : configured;
        Directory.CreateDirectory(root);
        var versionRoot = IOPath.Combine(root, WaveformCacheFormatVersion);
        Directory.CreateDirectory(versionRoot);
        return versionRoot;
    }

    void EnsureWaveformCacheVersion()
    {
        try
        {
            var configured = _settings.WaveformCacheFolder?.Trim();
            var root = string.IsNullOrWhiteSpace(configured)
                ? IOPath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VersuzMusicPlanner", "WaveformCache")
                : configured;
            Directory.CreateDirectory(root);
            var marker = IOPath.Combine(root, "cache-format.txt");
            var previous = File.Exists(marker) ? File.ReadAllText(marker).Trim() : "";
            if (!string.Equals(previous, WaveformCacheFormatVersion, StringComparison.Ordinal))
            {
                foreach (var file in Directory.EnumerateFiles(root, "*.vwc", SearchOption.AllDirectories))
                {
                    try { File.Delete(file); } catch { }
                }
                foreach (var directory in Directory.EnumerateDirectories(root))
                {
                    if (string.Equals(IOPath.GetFileName(directory), WaveformCacheFormatVersion, StringComparison.OrdinalIgnoreCase)) continue;
                    try { Directory.Delete(directory, true); } catch { }
                }
                File.WriteAllText(marker, WaveformCacheFormatVersion);
            }
        }
        catch { }
    }

    string WaveformCachePath(string audioPath, int bins)
    {
        var fi = new FileInfo(audioPath);
        var identity = $"{WaveformCacheFormatVersion}|{IOPath.GetFullPath(audioPath).ToUpperInvariant()}|{fi.Length}|{fi.LastWriteTimeUtc.Ticks}|{bins}";
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity)));
        return IOPath.Combine(WaveformCacheRoot(), hash + ".vwc");
    }

    WaveformData? TryLoadWaveformDiskCache(string audioPath, int bins, CancellationToken token)
    {
        try
        {
            token.ThrowIfCancellationRequested();
            var file = WaveformCachePath(audioPath, bins);
            if (!File.Exists(file)) return null;
            using var fs = File.OpenRead(file);
            using var br = new BinaryReader(fs, Encoding.UTF8, leaveOpen: false);
            if (br.ReadInt32() != 0x31574356) return null;
            var channels = br.ReadInt32();
            var duration = br.ReadDouble();
            var length = br.ReadInt32();
            if (length <= 0 || length > 200000) return null;
            float[] ReadArray()
            {
                var a = new float[length];
                for (var i = 0; i < length; i++) { if ((i & 2047) == 0) token.ThrowIfCancellationRequested(); a[i] = br.ReadSingle(); }
                return a;
            }
            return new WaveformData { Channels = channels, DurationSeconds = duration, LeftMin = ReadArray(), LeftMax = ReadArray(), RightMin = ReadArray(), RightMax = ReadArray() };
        }
        catch (OperationCanceledException) { throw; }
        catch { return null; }
    }

    void SaveWaveformDiskCache(string audioPath, int bins, WaveformData data)
    {
        try
        {
            var file = WaveformCachePath(audioPath, bins);
            var temp = file + ".tmp";
            using (var fs = File.Create(temp))
            using (var bw = new BinaryWriter(fs, Encoding.UTF8, leaveOpen: false))
            {
                bw.Write(0x31574356); bw.Write(data.Channels); bw.Write(data.DurationSeconds); bw.Write(data.Length);
                void WriteArray(float[] a) { for (var i = 0; i < data.Length; i++) bw.Write(i < a.Length ? a[i] : 0f); }
                WriteArray(data.LeftMin); WriteArray(data.LeftMax); WriteArray(data.RightMin); WriteArray(data.RightMax);
            }
            File.Move(temp, file, true);
        }
        catch { }
    }

    readonly record struct AutoCueOutroResult(double StartNext, double FadeOut, string Mode);

    void ApplyAutoCue(Song song, WaveformData waveform, bool force = false)
    {
        if (!_settings.AutoCueOnImport && !force) return;
        if (!force && !_settings.AutoCueOverwriteExisting && song.CueMarkers.Count > 0) return;
        if (waveform.Length <= 1 || waveform.DurationSeconds <= 0) return;
        var threshold = Math.Pow(10, Math.Clamp(_settings.AutoCueThresholdDb, -90, -3) / 20.0);
        double PeakAt(int i) => Math.Max(Math.Max(Math.Abs(waveform.LeftMin[i]), Math.Abs(waveform.LeftMax[i])), Math.Max(Math.Abs(waveform.RightMin[i]), Math.Abs(waveform.RightMax[i])));
        var first = 0; while (first < waveform.Length - 1 && PeakAt(first) < threshold) first++;
        var last = waveform.Length - 1; while (last > first && PeakAt(last) < threshold) last--;
        var step = waveform.DurationSeconds / waveform.Length;
        var cueIn = Math.Max(0, first * step - _settings.AutoCueStartPaddingMs / 1000.0);
        var cueOut = Math.Min(waveform.DurationSeconds, (last + 1) * step + _settings.AutoCueEndPaddingMs / 1000.0);
        var outro = DetectAutomaticOutro(waveform, cueIn, cueOut, PeakAt);
        song.CueMarkers.Clear();
        song.CueMarkers.Add(new CueMarker { Name = "Cue In", Seconds = cueIn, Source = "AutoCue" });
        song.CueMarkers.Add(new CueMarker { Name = "Fade In", Seconds = Math.Min(cueOut, cueIn + 0.20), Source = "AutoCue" });
        song.CueMarkers.Add(new CueMarker { Name = "Start Next", Seconds = outro.StartNext, Source = $"AutoCue {outro.Mode}" });
        song.CueMarkers.Add(new CueMarker { Name = "Fade Out", Seconds = outro.FadeOut, Source = $"AutoCue {outro.Mode}" });
        song.CueMarkers.Add(new CueMarker { Name = "Cue Out", Seconds = cueOut, Source = "AutoCue" });
        QueueMmdSync(song);
    }

    AutoCueOutroResult DetectAutomaticOutro(WaveformData waveform, double cueIn, double cueOut, Func<int, double> peakAt)
    {
        var step = waveform.DurationSeconds / Math.Max(1, waveform.Length);
        var analysisSeconds = Math.Clamp(_settings.AutoCueOutroAnalysisSeconds, 5, 120);
        var maxBefore = Math.Clamp(_settings.AutoCueMaximumStartNextBeforeCueOutSeconds, 1, analysisSeconds);
        var analysisStartSeconds = Math.Max(cueIn, cueOut - analysisSeconds);
        var latestCandidateSeconds = Math.Max(analysisStartSeconds, cueOut - 0.25);
        var firstBin = Math.Clamp((int)Math.Floor(analysisStartSeconds / step), 0, waveform.Length - 1);
        var lastBin = Math.Clamp((int)Math.Ceiling(cueOut / step) - 1, firstBin, waveform.Length - 1);
        var windowBins = Math.Max(1, (int)Math.Round(0.50 / step));
        var persistBins = Math.Max(windowBins, (int)Math.Round(Math.Clamp(_settings.AutoCueDropMustPersistSeconds, 0.5, 10) / step));
        var minimumDropDb = Math.Clamp(_settings.AutoCueMinimumDropDb, 1, 30);

        double DbForRange(int start, int count)
        {
            var end = Math.Min(lastBin + 1, start + count);
            if (end <= start) return -96;
            double sumSquares = 0;
            var samples = 0;
            for (var i = start; i < end; i++)
            {
                var peak = Math.Max(1e-6, peakAt(i));
                sumSquares += peak * peak;
                samples++;
            }
            return 20 * Math.Log10(Math.Sqrt(sumSquares / Math.Max(1, samples)));
        }

        var referenceEnd = Math.Max(firstBin + windowBins, lastBin - persistBins);
        var referenceLevels = new List<double>();
        for (var i = firstBin; i < referenceEnd; i += windowBins)
            referenceLevels.Add(DbForRange(i, windowBins));
        var referenceDb = referenceLevels.Count == 0
            ? DbForRange(firstBin, Math.Max(windowBins, lastBin - firstBin))
            : referenceLevels.OrderBy(x => x).ElementAt(referenceLevels.Count * 2 / 3);

        var earliestAllowed = Math.Max(analysisStartSeconds, cueOut - maxBefore);
        var earliestBin = Math.Clamp((int)Math.Floor(earliestAllowed / step), firstBin, lastBin);
        for (var candidate = earliestBin; candidate + persistBins <= lastBin + 1; candidate++)
        {
            var candidateSeconds = candidate * step;
            if (candidateSeconds > latestCandidateSeconds) break;
            var afterDb = DbForRange(candidate, persistBins);
            if (referenceDb - afterDb < minimumDropDb) continue;
            var tailDb = DbForRange(candidate, lastBin - candidate + 1);
            if (referenceDb - tailDb < minimumDropDb * 0.75) continue;
            var reboundDb = double.NegativeInfinity;
            for (var i = candidate; i <= lastBin; i += windowBins)
                reboundDb = Math.Max(reboundDb, DbForRange(i, windowBins));
            if (reboundDb > referenceDb - minimumDropDb * 0.35) continue;

            var point = Math.Clamp(candidateSeconds, cueIn, cueOut);
            return new AutoCueOutroResult(point, point, "fade/outro");
        }

        if (_settings.AutoCueHardEndDetection)
        {
            var overlap = Math.Clamp(_settings.AutoCueHardEndMaximumOverlapMs, 0, 2000) / 1000.0;
            var hardWindowStart = Math.Max(cueIn, cueOut - 3.0);
            var hardFirst = Math.Clamp((int)Math.Floor(hardWindowStart / step), 0, lastBin);
            var strongest = hardFirst;
            var strongestPeak = 0.0;
            for (var i = hardFirst; i <= lastBin; i++)
            {
                var value = peakAt(i);
                if (value >= strongestPeak) { strongestPeak = value; strongest = i; }
            }

            var releaseBin = strongest;
            if (_settings.AutoCueProtectFinalImpact && strongestPeak > 0)
            {
                var releaseThreshold = strongestPeak * 0.35;
                var quietBinsNeeded = Math.Max(1, (int)Math.Round(0.04 / step));
                var quiet = 0;
                for (var i = strongest; i <= lastBin; i++)
                {
                    if (peakAt(i) <= releaseThreshold) quiet++; else quiet = 0;
                    if (quiet >= quietBinsNeeded) { releaseBin = Math.Max(strongest, i - quietBinsNeeded + 1); break; }
                    releaseBin = i;
                }
            }

            var protectedImpactPoint = Math.Min(cueOut, (releaseBin + 1) * step);
            var earliestHardStart = Math.Max(cueIn, cueOut - overlap);
            var hardStart = Math.Max(earliestHardStart, protectedImpactPoint);

            if (!_settings.AutoCueAllowReverbTailOverlap)
                hardStart = Math.Max(hardStart, cueOut - Math.Min(0.05, overlap));

            hardStart = Math.Clamp(hardStart, cueIn, cueOut);
            // A cold end must not be faded artificially. Fade Out at Cue Out yields zero fade duration,
            // while Start Next can overlap only the configured final milliseconds/reverb tail.
            return new AutoCueOutroResult(hardStart, cueOut, "hard end");
        }

        var fallback = Math.Max(cueIn, cueOut - Math.Clamp(_settings.AutoCueStartNextBeforeCueOutSeconds, 0, 15));
        return new AutoCueOutroResult(fallback, cueOut, "fallback");
    }

    static WaveformData ReadWaveformPeaks(string path, int bins, CancellationToken token)
    {
        IDisposable owner;
        ISampleProvider provider;
        double declaredDurationSeconds;
        try
        {
            (owner, provider, declaredDurationSeconds) = OpenWaveformSource(path);
        }
        catch (InvalidDataException)
        {
            // Een beschadigd of niet-standaard WAV/MP3-bestand mag de editor nooit stoppen.
            // Toon een lege placeholder-waveform; playback kan het item vervolgens overslaan of melden.
            return new WaveformData { LeftMin = new float[] { 0 }, LeftMax = new float[] { 0 }, RightMin = new float[] { 0 }, RightMax = new float[] { 0 }, Channels = 2, DurationSeconds = 0.01 };
        }
        using (owner)
        {
            // Decode first into fixed-size peak blocks. This avoids the old error where an
            // inaccurate MP3 duration estimate produced a long row of empty bins, making the
            // waveform appear to end before Cue Out/Start Next.
            var channels = Math.Max(1, provider.WaveFormat.Channels);
            const int framesPerBlock = 2048;
            var blockLeftMin = new List<float>();
            var blockLeftMax = new List<float>();
            var blockRightMin = new List<float>();
            var blockRightMax = new List<float>();
            var buffer = new float[32768 - (32768 % channels)];
            long totalFramesRead = 0;
            var framesInBlock = 0;
            var lMin = 1f; var lMax = -1f; var rMin = 1f; var rMax = -1f;
            int read;

            void FlushBlock()
            {
                if (framesInBlock <= 0) return;
                blockLeftMin.Add(lMin); blockLeftMax.Add(lMax);
                blockRightMin.Add(rMin); blockRightMax.Add(rMax);
                framesInBlock = 0;
                lMin = rMin = 1f; lMax = rMax = -1f;
            }

            while ((read = provider.Read(buffer, 0, buffer.Length)) > 0)
            {
                if (token.IsCancellationRequested)
                    return new WaveformData { LeftMin = Array.Empty<float>(), LeftMax = Array.Empty<float>(), RightMin = Array.Empty<float>(), RightMax = Array.Empty<float>(), Channels = channels, DurationSeconds = declaredDurationSeconds };

                var complete = read - (read % channels);
                for (var i = 0; i < complete; i += channels)
                {
                    var left = Math.Clamp(buffer[i], -1f, 1f);
                    var right = channels > 1 ? Math.Clamp(buffer[i + 1], -1f, 1f) : left;
                    lMin = Math.Min(lMin, left); lMax = Math.Max(lMax, left);
                    rMin = Math.Min(rMin, right); rMax = Math.Max(rMax, right);
                    framesInBlock++; totalFramesRead++;
                    if (framesInBlock >= framesPerBlock) FlushBlock();
                }
            }
            FlushBlock();

            var actualDurationSeconds = totalFramesRead > 0
                ? totalFramesRead / (double)Math.Max(1, provider.WaveFormat.SampleRate)
                : declaredDurationSeconds;
            var sourceCount = blockLeftMin.Count;
            if (sourceCount == 0)
                return new WaveformData { LeftMin = new float[] { 0 }, LeftMax = new float[] { 0 }, RightMin = new float[] { 0 }, RightMax = new float[] { 0 }, Channels = channels, DurationSeconds = actualDurationSeconds };

            var outputBins = Math.Max(1, Math.Min(bins, sourceCount));
            var leftMin = new float[outputBins]; var leftMax = new float[outputBins];
            var rightMin = new float[outputBins]; var rightMax = new float[outputBins];
            for (var bin = 0; bin < outputBins; bin++)
            {
                var from = (int)((long)bin * sourceCount / outputBins);
                var to = Math.Max(from + 1, (int)((long)(bin + 1) * sourceCount / outputBins));
                var lm = 1f; var lx = -1f; var rm = 1f; var rx = -1f;
                for (var i = from; i < Math.Min(to, sourceCount); i++)
                {
                    lm = Math.Min(lm, blockLeftMin[i]); lx = Math.Max(lx, blockLeftMax[i]);
                    rm = Math.Min(rm, blockRightMin[i]); rx = Math.Max(rx, blockRightMax[i]);
                }
                leftMin[bin] = lm == 1f && lx == -1f ? 0 : lm;
                leftMax[bin] = lm == 1f && lx == -1f ? 0 : lx;
                rightMin[bin] = rm == 1f && rx == -1f ? 0 : rm;
                rightMax[bin] = rm == 1f && rx == -1f ? 0 : rx;
            }

            return new WaveformData
            {
                LeftMin = leftMin, LeftMax = leftMax, RightMin = rightMin, RightMax = rightMax,
                Channels = channels, DurationSeconds = Math.Max(0.01, actualDurationSeconds)
            };
        }
    }

    static (IDisposable Owner, ISampleProvider Provider, double DurationSeconds) OpenWaveformSource(string path)
    {
        Span<byte> header = stackalloc byte[12];
        using (var fs = File.OpenRead(path))
            _ = fs.Read(header);

        static bool IsMpeg(ReadOnlySpan<byte> h)
            => h.Length >= 3 && (h[0] == (byte)'I' && h[1] == (byte)'D' && h[2] == (byte)'3' ||
                                h.Length >= 2 && h[0] == 0xFF && (h[1] & 0xE0) == 0xE0);

        static (IDisposable Owner, ISampleProvider Provider, double DurationSeconds) Finish(WaveStream stream)
        {
            try
            {
                var provider = stream.ToSampleProvider(); // valideer het interne WAV/AIFF-formaat nu al
                return (stream, provider, Math.Max(0.01, stream.TotalTime.TotalSeconds));
            }
            catch
            {
                stream.Dispose();
                throw;
            }
        }

        var errors = new List<Exception>();
        var isWave = header.Length >= 12 && header[0] == (byte)'R' && header[1] == (byte)'I' && header[2] == (byte)'F' && header[3] == (byte)'F';
        var isAiff = header.Length >= 12 && header[0] == (byte)'F' && header[1] == (byte)'O' && header[2] == (byte)'R' && header[3] == (byte)'M';

        if (isWave)
        {
            // 1) Normale PCM/IEEE-float/extensible WAV rechtstreeks.
            try { return Finish(new WaveFileReader(path)); }
            catch (Exception ex) { errors.Add(ex); }

            // 2) Gecomprimeerde WAV (bv. ADPCM) via Windows ACM naar PCM.
            try
            {
                var source = new WaveFileReader(path);
                try { return Finish(WaveFormatConversionStream.CreatePcmStream(source)); }
                catch { source.Dispose(); throw; }
            }
            catch (Exception ex) { errors.Add(ex); }

            // 3) Laatste Windows-codec-fallback. Ook deze fout wordt opgevangen.
            try { return Finish(new MediaFoundationReader(path)); }
            catch (Exception ex) { errors.Add(ex); }
        }
        else if (isAiff)
        {
            try { return Finish(new AiffFileReader(path)); }
            catch (Exception ex) { errors.Add(ex); }
        }
        else if (IsMpeg(header))
        {
            try { return Finish(new Mp3FileReader(path)); }
            catch (Exception ex) { errors.Add(ex); }
            try { return Finish(new MediaFoundationReader(path)); }
            catch (Exception ex) { errors.Add(ex); }
        }
        else
        {
            try { return Finish(new AudioFileReader(path)); }
            catch (Exception ex) { errors.Add(ex); }
            try { return Finish(new MediaFoundationReader(path)); }
            catch (Exception ex) { errors.Add(ex); }
        }

        throw new InvalidDataException(
            $"Audiobestand kan niet worden gedecodeerd: {Path.GetFileName(path)}. " +
            "Het bestand heeft mogelijk een niet-ondersteunde WAV-codec of een beschadigde header.",
            new AggregateException(errors));
    }

    void DbWaveformZoomIn_Click(object sender, RoutedEventArgs e) =>
        SetDatabaseWaveformZoom(Math.Min(600, Math.Max(2, _dbWaveformPixelsPerSecond) * 1.6), _playheadSeconds, GetDatabaseViewportCenter());

    void DbWaveformZoomOut_Click(object sender, RoutedEventArgs e) =>
        SetDatabaseWaveformZoom(Math.Max(1.5, _dbWaveformPixelsPerSecond / 1.6), _playheadSeconds, GetDatabaseViewportCenter());

    void DbWaveformZoomSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_updatingDbWaveformZoomUi || !IsLoaded || _selectedSong is null) return;
        SetDatabaseWaveformZoom(e.NewValue, _playheadSeconds, GetDatabaseViewportCenter(), false);
    }

    void DbWaveformScroller_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (_selectedSong is null || DbWaveformScroller is null) return;
        var point = e.GetPosition(DbWaveformScroller);
        var absoluteX = DbWaveformScroller.HorizontalOffset + point.X;
        var seconds = DatabaseWaveformXToSeconds(absoluteX);
        var factor = e.Delta > 0 ? 1.28 : 1 / 1.28;
        SetDatabaseWaveformZoom(Math.Clamp(_dbWaveformPixelsPerSecond * factor, 1.5, 600), seconds, point.X);
        e.Handled = true;
    }

    void DbWaveformCenterCursor_Click(object sender, RoutedEventArgs e) => CenterDatabaseWaveformOnSeconds(_playheadSeconds);

    void DbWaveformZoomAll_Click(object sender, RoutedEventArgs e)
    {
        _dbWaveformFitAll = true;
        DrawWaveformMarkers();
        DbWaveformScroller?.ScrollToHorizontalOffset(0);
        UpdateDatabaseZoomUi();
    }

    double GetDatabaseViewportCenter() => Math.Max(0, (DbWaveformScroller?.ViewportWidth ?? 600) / 2);

    double GetDatabaseWaveformDuration()
    {
        if (_selectedSong is null) return 1;
        if (_waveformCache.TryGetValue(_selectedSong.Id, out var waveform) && waveform.DurationSeconds > 0) return waveform.DurationSeconds;
        var duration = _selectedSong.Duration.TotalSeconds;
        if (duration <= 0 && _databaseUsingBass && _bassDatabasePlayer.DurationSeconds > 0) duration = _bassDatabasePlayer.DurationSeconds;
        if (duration <= 0 && _player.NaturalDuration.HasTimeSpan) duration = _player.NaturalDuration.TimeSpan.TotalSeconds;
        return Math.Max(1, duration);
    }

    double DatabaseWaveformXToSeconds(double x)
    {
        var width = Math.Max(20, WaveformCanvas?.ActualWidth ?? 20);
        return Math.Clamp((x - 10) / Math.Max(1, width - 20) * GetDatabaseWaveformDuration(), 0, GetDatabaseWaveformDuration());
    }

    void SetDatabaseWaveformZoom(double pixelsPerSecond, double anchorSeconds, double anchorViewportX, bool updateSlider = true)
    {
        if (_selectedSong is null) return;
        _dbWaveformFitAll = false;
        _dbWaveformPixelsPerSecond = Math.Clamp(pixelsPerSecond, 1.5, 600);
        DrawWaveformMarkers();
        UpdateDatabaseZoomUi(updateSlider);
        Dispatcher.BeginInvoke(() =>
        {
            if (DbWaveformScroller is null) return;
            var duration = GetDatabaseWaveformDuration();
            var width = Math.Max(20, WaveformCanvas.ActualWidth);
            var anchorX = 10 + Math.Clamp(anchorSeconds, 0, duration) / duration * Math.Max(1, width - 20);
            DbWaveformScroller.ScrollToHorizontalOffset(Math.Max(0, anchorX - anchorViewportX));
        }, DispatcherPriority.Loaded);
    }

    void CenterDatabaseWaveformOnSeconds(double seconds)
    {
        if (DbWaveformScroller is null || _selectedSong is null) return;
        Dispatcher.BeginInvoke(() =>
        {
            var duration = GetDatabaseWaveformDuration();
            var width = Math.Max(20, WaveformCanvas.ActualWidth);
            var x = 10 + Math.Clamp(seconds, 0, duration) / duration * Math.Max(1, width - 20);
            DbWaveformScroller.ScrollToHorizontalOffset(Math.Max(0, x - DbWaveformScroller.ViewportWidth / 2));
        }, DispatcherPriority.Loaded);
    }

    void UpdateDatabaseZoomUi(bool updateSlider = true)
    {
        if (DbWaveformZoomText is not null) DbWaveformZoomText.Text = _dbWaveformFitAll ? "Alles" : $"{_dbWaveformPixelsPerSecond:0.#} px/s";
        if (!updateSlider || DbWaveformZoomSlider is null) return;
        _updatingDbWaveformZoomUi = true;
        DbWaveformZoomSlider.Value = Math.Clamp(_dbWaveformPixelsPerSecond, DbWaveformZoomSlider.Minimum, DbWaveformZoomSlider.Maximum);
        _updatingDbWaveformZoomUi = false;
    }

    void DrawWaveformMarkers()
    {
        DrawDatabaseWaveformBaseCached();
        DrawDatabaseCueMarkerOverlay();
        EnsureDatabasePlayheadVisual();
        UpdateDatabasePlayheadOverlay(false);
        UpdateDatabaseZoomUi();
        DrawHookPreview();
    }

    void UpdateDatabasePlayheadOverlay(bool updateText)
    {
        // 1.4.43: de playhead is één los overlay-object. Geen tekstlabel en geen
        // waveform-hertekening tijdens playback of slepen.
        if (DbWaveformCursorCanvas is null || _selectedSong is null) return;
        EnsureDatabasePlayheadVisual();
        if (_databasePlayheadVisual is null) return;
        var width = Math.Max(20, DbWaveformSurface?.ActualWidth > 0 ? DbWaveformSurface.ActualWidth : WaveformCanvas?.ActualWidth ?? 20);
        var height = Math.Max(80, DbWaveformSurface?.ActualHeight > 0 ? DbWaveformSurface.ActualHeight : 205);
        var total = GetDatabaseWaveformDuration();
        var playX = 10 + (Math.Max(0, Math.Min(total, _playheadSeconds)) / Math.Max(0.001, total)) * Math.Max(1, width - 20);
        _databasePlayheadVisual.X1 = playX;
        _databasePlayheadVisual.X2 = playX;
        _databasePlayheadVisual.Y1 = 0;
        _databasePlayheadVisual.Y2 = height;
    }

    void BuildDay_Click(object sender, RoutedEventArgs e)
    {
        PrepareTemplateEditorsForPlanning();
        BuildDay();
    }
    void BuildDay()
    {
        // 1.4.41: uur-/muziektemplatekoppelingen worden altijd opnieuw uit het actuele
        // toewijzingsrooster gehaald. Reeds geplande items blijven behouden, maar een oude
        // period-cache kan de zichtbare templatekeuze nooit meer terugzetten naar een oude waarde.
        var freshHours = BuildHoursForDate(PlanningDate.Date);
        var cachedStationHours = _periodPlans.TryGetValue(PlanningDate.Date, out var cached)
            ? cached.Where(hour => StationNamesEqual(hour.Station, CurrentStation))
                .GroupBy(hour => hour.HourStart.Hour)
                .ToDictionary(group => group.Key, group => group.First())
            : new Dictionary<int, HourBlock>();

        _hours.Clear();
        foreach (var fresh in freshHours)
        {
            if (cachedStationHours.TryGetValue(fresh.HourStart.Hour, out var old))
                foreach (var item in old.Items) fresh.Items.Add(Clone(item));
            _hours.Add(fresh);
        }

        // Houd ook de actieve cache synchroon met wat de gebruiker nu in PLAYLISTS ziet.
        _periodPlans[PlanningDate.Date] = _hours.Select(CloneHour).ToList();
        HoursGrid.SelectedIndex = _hours.Count > 0 ? 0 : -1;
        RefreshPlaylistCoverage196();
    }

    List<HourBlock> BuildHoursForDate(DateTime date)
    {
        var result = new List<HourBlock>();
        var fallbackHourTemplate = ResolveHourTemplatesForStation(CurrentStation).FirstOrDefault()?.Name ?? "";
        var fallbackMusicTemplate = ResolveMusicBlocksForStation(CurrentStation).FirstOrDefault()?.Name ?? "";
        for (int h = 0; h < 24; h++)
        {
            var a = FindAssignment(CurrentStation, date.AddHours(h).DayOfWeek, h);
            result.Add(new HourBlock { HourStart = date.Date.AddHours(h), Station = CurrentStation, TemplateName = !string.IsNullOrWhiteSpace(a?.PlaylistTemplate) ? a!.PlaylistTemplate : fallbackHourTemplate, MusicTemplateName = !string.IsNullOrWhiteSpace(a?.MusicTemplate) ? a!.MusicTemplate : fallbackMusicTemplate, TransitionTemplateName = a?.TransitionTemplate ?? "", BoundaryMinute = a?.BoundaryMinute ?? 58, ForceNextHour = a?.ForceNextHour ?? true, Command = _settings.BoundaryCommand });
        }
        return result;
    }

    static HourBlock CloneHour(HourBlock source)
    {
        var h = new HourBlock { HourStart = source.HourStart, Station = source.Station, TemplateName = source.TemplateName, MusicTemplateName = source.MusicTemplateName, TransitionTemplateName = source.TransitionTemplateName, BoundaryMinute = source.BoundaryMinute, ForceNextHour = source.ForceNextHour, Command = source.Command };
        foreach (var item in source.Items) h.Items.Add(Clone(item));
        return h;
    }
    void PlanningDatePicker_SelectedDateChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateWorkDateDisplay();
        if (IsLoaded && !_buildingPeriod) BuildDay();
    }

    void PlanningToday_Click(object sender, RoutedEventArgs e) => PlanningDatePicker.SelectedDate = DateTime.Today;

    void UpdateWorkDateDisplay()
    {
        if (WorkDateDisplay is null) return;
        var date = PlanningDatePicker?.SelectedDate ?? DateTime.Today;
        WorkDateDisplay.Text = date.ToString("dddd dd MMMM yyyy", new System.Globalization.CultureInfo("nl-BE"));
    }

    void PeriodCalendar_SelectedDatesChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (PeriodCalendar.SelectedDates.Count == 0) return;
        PeriodStartPicker.SelectedDate = PeriodCalendar.SelectedDates.Min().Date;
        PeriodEndPicker.SelectedDate = PeriodCalendar.SelectedDates.Max().Date;
    }
    void StationBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _switchingStationContext) return;
        SwitchStationContext(CurrentStation);
    }

    static bool IsGlobalStationName(string? value)
        => string.IsNullOrWhiteSpace(value)
           || value.Equals("Alle", StringComparison.OrdinalIgnoreCase)
           || value.Equals("Alle zenders", StringComparison.OrdinalIgnoreCase)
           || value.Equals("Alle stations", StringComparison.OrdinalIgnoreCase)
           || value.Equals("Globaal", StringComparison.OrdinalIgnoreCase)
           || value.Equals("All", StringComparison.OrdinalIgnoreCase);

    static bool StationNamesEqual(string? left, string? right)
        => string.Equals((left ?? "").Trim(), (right ?? "").Trim(), StringComparison.OrdinalIgnoreCase);

    bool ProfileMatchesStation(string? profileStation, string station)
        => IsGlobalStationName(station) || IsGlobalStationName(profileStation) || StationNamesEqual(profileStation, station);

    // 1.4.60: jingleplanning is deliberately stricter than other reusable profile types.
    // A legacy profile with Station=Alle may be inspected under "Alle zenders", but it
    // must never silently leak imaging into a concrete station.
    bool JingleProfileMatchesStationView(JinglePlanningProfile profile, string station)
        => IsGlobalStationName(station)
           ? true
           : !IsGlobalStationName(profile.Station) && StationNamesEqual(profile.Station, station);

    bool JingleProfileBelongsToHour(JinglePlanningProfile profile, HourBlock hour)
        => !IsGlobalStationName(profile.Station)
           && StationNamesEqual(profile.Station, hour.Station)
           && profile.Applies(hour.HourStart, hour.Station, hour.TemplateName, hour.MusicTemplateName);

    bool MusicBlockMatchesStation(MusicBlockTemplate block, string station)
    {
        if (IsGlobalStationName(station)) return true;
        if (ProfileMatchesStation(block.StationName, station)) return true;
        if (!block.StationName.Equals("mAirList", StringComparison.OrdinalIgnoreCase)) return false;
        return _assignments.Any(a => StationNamesEqual(a.StationName, station) && a.MusicTemplate.Equals(block.Name, StringComparison.OrdinalIgnoreCase));
    }

    bool HourTemplateMatchesStation(HourTemplateModel template, string station)
    {
        if (IsGlobalStationName(station)) return true;
        if (ProfileMatchesStation(template.StationName, station)) return true;
        if (!template.StationName.Equals("mAirList", StringComparison.OrdinalIgnoreCase)) return false;
        return _assignments.Any(a => StationNamesEqual(a.StationName, station) && a.PlaylistTemplate.Equals(template.Name, StringComparison.OrdinalIgnoreCase));
    }

    void SaveActiveStationPlanningContext()
    {
        if (string.IsNullOrWhiteSpace(_activeStationContext)) return;
        if (_hours.Count > 0 && _hours.All(h => StationNamesEqual(h.Station, _activeStationContext)))
            _periodPlans[PlanningDate.Date] = _hours.Select(CloneHour).ToList();
        _periodPlansByStation[_activeStationContext] = _periodPlans.ToDictionary(
            pair => pair.Key,
            pair => pair.Value.Where(h => StationNamesEqual(h.Station, _activeStationContext)).Select(CloneHour).ToList());
        RefreshPlaylistCoverage196();
    }

    void RestoreStationPlanningContext(string station)
    {
        _periodPlans.Clear();
        if (!_periodPlansByStation.TryGetValue(station, out var saved)) return;
        foreach (var pair in saved)
            _periodPlans[pair.Key] = pair.Value.Where(h => StationNamesEqual(h.Station, station)).Select(CloneHour).ToList();
    }

    void RefreshStationScopedViews()
    {
        _musicBlocksStationView?.Refresh();
        _hourTemplatesStationView?.Refresh();
        _tothProfilesStationView?.Refresh();
        _tuneProfilesStationView?.Refresh();
        _jingleProfilesStationView?.Refresh();
        RefreshAssignmentsViewSafe();
    }

    void ClearStationDependentSelections()
    {
        PlaylistGrid.ItemsSource = null;
        MixPlaylistGrid.ItemsSource = null;
        DjPlaylistGrid.ItemsSource = null;
        // Templates zijn vanaf 1.4.6 gedeelde bibliotheekobjecten en worden bij een stationswissel bewust niet gewist.
        TothProfilesList.SelectedItem = null;
        TuneProfilesList.SelectedItem = null;
        JingleProfilesList.SelectedItem = null;
        SelectedHourTitle.Text = $"Geen uur geselecteerd • {CurrentStation}";
        HourSummaryText.Text = "Kies een uur van de actieve zender.";
        PlaylistSelectionAnalysisBox.Text = $"Stationcontext: {CurrentStation}. Selecteer een playlistitem voor analyse.";
        _mixScopeItems.Clear();
        _mixSelectedItem = null;
        DrawMixTimeline();
    }

    void SwitchStationContext(string station)
    {
        station = string.IsNullOrWhiteSpace(station) ? "Alle zenders" : station.Trim();
        _switchingStationContext = true;
        try
        {
            SaveActiveStationPlanningContext();
            _activeStationContext = station;
            RestoreStationPlanningContext(station);
            ClearStationDependentSelections();

            if (AssignmentStationBox is not null)
            {
                var match = AssignmentStationBox.Items.Cast<object>().FirstOrDefault(x => StationNamesEqual(x?.ToString(), station));
                if (match is not null) AssignmentStationBox.SelectedItem = match;
            }
            if (TothStationBox is not null && !IsGlobalStationName(station)) TothStationBox.SelectedItem = station;
            if (TuneStationBox is not null && !IsGlobalStationName(station)) TuneStationBox.SelectedItem = station;
            if (JingleStationBox is not null && !IsGlobalStationName(station)) JingleStationBox.SelectedItem = station;

            RefreshStationScopedViews();
            RefreshTransitionTemplates();
            RefreshTemplateChoices();
            SelectRulesStationFilter170(station);
            RefreshRulesTree();
            BuildDay();
            RefreshStationProfiles();
            RefreshAdvertisingStationUi();
            RefreshTrafficGridForStation();
            RefreshReports();
            UpdateJingleStationContextUi();
            RefreshExternalItemsUi1504();
            StatusText.Text = $"Station '{station}' actief • playlists en stationsdata zijn strikt gescheiden • templates blijven beschikbaar als gedeelde bibliotheek.";
        }
        finally { _switchingStationContext = false; }
    }
    void HoursGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (HoursGrid.SelectedItem is not HourBlock h) return; SelectedHourTitle.Text = $"{PlanningDate:dddd dd MMMM} • {h.HourText} • {CurrentStation}"; HourSummaryText.Text = $"{h.Items.Count} items • uurtemplate {h.TemplateName} • muziekblok {h.MusicTemplateName}"; PlaylistGrid.ItemsSource = h.Items;
        MixPlaylistGrid.ItemsSource = h.Items;
        MixHourBox.SelectedItem = h;
        DjHourBox.SelectedItem = h;
        DjPlaylistGrid.ItemsSource = h.Items;
        DrawMixTimeline();
        PlaylistMusicBlockBox.ItemsSource = _musicBlocks.OrderByDescending(x => StationNamesEqual(x.StationName, h.Station)).ThenBy(x => x.Name).ToList();
        PlaylistMusicBlockBox.SelectedItem = _musicBlocks.FirstOrDefault(x => x.Name.Equals(h.MusicTemplateName, StringComparison.OrdinalIgnoreCase));
    }
    async void PlanSelectedHour_Click(object sender, RoutedEventArgs e)
    {
        PrepareTemplateEditorsForPlanning();
        if (HoursGrid.SelectedItem is not HourBlock h) return;
        if (await QueueServerPlanning1516Async("Hour", h.HourStart.Date, h.HourStart.Date, h.HourStart.Hour, h.HourStart.Hour)) return;
        try
        {
            await PrepareHookCacheForHoursAsync(new[] { h }, CancellationToken.None, $"Uur {h.HourText}");
            PlanHour(h);
            await PrepareComingUpHooksForPlannedHoursAsync(new[] { h }, CancellationToken.None, $"Uur {h.HourText} • coming up");
            FinalizeComingUpHooksInHour171(h);
            if (HoursGrid.SelectedItem == h)
            {
                PlaylistGrid.ItemsSource = h.Items;
                PlaylistGrid.Items.Refresh();
            }
            RefreshPlaylistCoverage196();
            AutoCommitRemotePlanning1507("uurplanning");
        }
        catch (Exception ex)
        {
            WpfMessageBox.Show(ex.Message, "Uurplanning", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
    async void PlanWholeDay_Click(object sender, RoutedEventArgs e)
    {
        if (_planningCts is not null) return;
        PrepareTemplateEditorsForPlanning();
        if (await QueueServerPlanning1516Async("Day", PlanningDate.Date, PlanningDate.Date)) return;
        BeginHighPerformancePlanning193();
        BeginPlanningProgress($"Dag plannen • {PlanningDate:dd/MM/yyyy}");
        try
        {
            await PrepareHookCacheForHoursAsync(_hours, _planningCts!.Token, $"Dag {PlanningDate:dd/MM/yyyy}");
            var totalSteps = Math.Max(1, Math.Clamp(_settings.PlanningVariants, 1, 50) * Math.Max(1, _hours.Count));
            await PlanCurrentDayVariantsAsync(true, _planningCts.Token, 0, totalSteps, $"{PlanningDate:dd/MM/yyyy}");
            AutoCommitRemotePlanning1507("dagplanning");
        }
        catch (OperationCanceledException)
        {
            StatusText.Text = "Dagplanning geannuleerd. De laatst volledig afgewerkte variant blijft behouden.";
        }
        catch (Exception ex)
        {
            WpfMessageBox.Show(ex.Message, "Planningsfout", MessageBoxButton.OK, MessageBoxImage.Error);
            StatusText.Text = "Planning gestopt door een fout.";
        }
        finally
        {
            var perf193 = EndHighPerformancePlanning193();
            if (!string.IsNullOrWhiteSpace(perf193)) AppendPlanningLog(perf193 + "\n");
            EndPlanningProgress();
        }
    }

    async Task<double> PlanCurrentDayVariantsAsync(bool updateUi, CancellationToken token, int completedSteps, int totalSteps, string dayLabel)
    {
        var variants = Math.Clamp(_settings.PlanningVariants, 1, 50);
        var orderedHours = _hours.OrderBy(x => x.HourStart).ToList();
        var stepsPerVariant = Math.Max(1, orderedHours.Count);
        List<List<PlaylistItem>>? best = null;
        var bestScore = double.PositiveInfinity;
        var scores = new List<double>();
        var deferComingUpHooks193 = _settings.TurboPlanning && _planningFastCacheEnabled193 && variants > 1;
        var uiYieldInterval193 = PlanningUiYieldInterval193();

        // Geef WPF eerst de kans om de progressbar en annuleerknop werkelijk te tekenen.
        await Dispatcher.Yield(DispatcherPriority.Render);

        for (var variant = 1; variant <= variants; variant++)
        {
            token.ThrowIfCancellationRequested();
            var hourIndex = 0;
            foreach (var h in orderedHours)
            {
                token.ThrowIfCancellationRequested();

                // Toon al vóór de zware uurcalculatie welk uur werkelijk gestart is.
                // Zo lijkt weekplanning niet meer op 0% vast te hangen wanneer één uur veel regels heeft.
                var beforeStep = completedSteps + (variant - 1) * stepsPerVariant + hourIndex;
                UpdatePlanningProgress(beforeStep, totalSteps,
                    $"{dayLabel} • variant {variant}/{variants} • uur {h.HourText} starten ({hourIndex + 1}/{stepsPerVariant})");
                if (!deferComingUpHooks193 || hourIndex % uiYieldInterval193 == 0)
                    await Dispatcher.Yield(DispatcherPriority.Background);

                var started = DateTime.UtcNow;
                PlanHour(h, false);
                // 1.4.93: Coming Up-hookaudio verandert de kandidaatkeuze niet. De placeholder
                // reserveert al tijd in het uur. In Turbo renderen/finaliseren we deze dure audio
                // daarom slechts één keer, nadat de beste dagvariant gekozen is.
                if (!deferComingUpHooks193)
                {
                    await PrepareComingUpHooksForPlannedHoursAsync(new[] { h }, token, $"{dayLabel} • {h.HourText} • coming up");
                    FinalizeComingUpHooksInHour171(h);
                }
                hourIndex++;

                var localStep = (variant - 1) * stepsPerVariant + hourIndex;
                var step = completedSteps + localStep;
                var elapsedHour = DateTime.UtcNow - started;
                UpdatePlanningProgress(step, totalSteps,
                    $"{dayLabel} • variant {variant}/{variants} • uur {h.HourText} ({hourIndex}/{stepsPerVariant}) • {h.Items.Count} items • laatste uur {elapsedHour.TotalSeconds:0.0}s");

                // Turbo laat WPF nog steeds regelmatig tekenen, maar vermijdt twee context
                // switches per uur. Annuleren wordt aan iedere uurgrens gecontroleerd.
                if (!deferComingUpHooks193 || hourIndex % uiYieldInterval193 == 0 || hourIndex == stepsPerVariant)
                    await Dispatcher.Yield(DispatcherPriority.Background);
            }

            var score = ScorePlannedDay();
            scores.Add(score);
            if (score < bestScore)
            {
                bestScore = score;
                best = _hours.Select(h => h.Items.Select(Clone).ToList()).ToList();
            }
            UpdatePlanningProgress(completedSteps + variant * stepsPerVariant, totalSteps,
                $"{dayLabel} • variant {variant}/{variants} voltooid • score {score:0.0} • beste {bestScore:0.0}");
            await Dispatcher.Yield(DispatcherPriority.Background);
        }

        if (best is not null)
            for (var i = 0; i < Math.Min(best.Count, _hours.Count); i++)
            {
                _hours[i].Items.Clear();
                foreach (var item in best[i]) _hours[i].Items.Add(item);
            }
        if (deferComingUpHooks193)
        {
            token.ThrowIfCancellationRequested();
            UpdatePlanningProgress(completedSteps + variants * stepsPerVariant, totalSteps,
                $"{dayLabel} • beste variant gekozen • Coming Up-hooks éénmalig finaliseren");
            await PrepareComingUpHooksForPlannedHoursAsync(_hours, token, $"{dayLabel} • definitieve coming up");
            foreach (var hour in _hours) FinalizeComingUpHooksInHour171(hour);
        }

        // 1.4.91: ook de uiteindelijke gekozen variant krijgt nog een deterministische
        // herstelpass. Zo kan geen herstelbare FOUT uit een variantselectie ontsnappen.
        foreach (var hour in _hours) AutoRepairPlanningErrorsInHour190(hour, rebuildImaging: true);

        if (updateUi && HoursGrid.SelectedItem is HourBlock selected) PlaylistGrid.ItemsSource = selected.Items;
        if (updateUi)
        {
            StatusText.Text = $"Beste van {variants} dagvarianten gekozen • score {bestScore:0.0} • {_hours.Sum(x => x.Items.Count)} items";
            AppendPlanningLog($"Dagvarianten: {string.Join(", ", scores.Select((x,i)=>$"V{i+1}={x:0.0}"))}; gekozen={bestScore:0.0}\n");
        }
        RefreshPlaylistCoverage196();
        return bestScore;
    }

    void DeleteCurrentDayPlaylists_Click(object sender, RoutedEventArgs e)
    {
        var date = PlanningDate.Date;
        var result = WpfMessageBox.Show(
            $"Alle geplande playlistitems van {date:dd/MM/yyyy} verwijderen?\n\nDe 24 uurblokken, uurtemplates en muziektemplatekoppelingen blijven behouden. Daarna kan de dag volledig opnieuw worden gepland.",
            "Dagplaylists verwijderen", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (result != MessageBoxResult.Yes) return;

        foreach (var hour in _hours.Where(x => x.HourStart.Date == date)) hour.Items.Clear();
        if (_periodPlans.TryGetValue(date, out var stored))
            foreach (var hour in stored) hour.Items.Clear();

        PlaylistGrid.ItemsSource = HoursGrid.SelectedItem is HourBlock selected ? selected.Items : null;
        PlaylistGrid.Items.Refresh();
        AppendPlanningLog($"Dagplaylists verwijderd: {date:dd/MM/yyyy}. Uurindeling en templatekoppelingen behouden.\n");
        StatusText.Text = $"Dagplaylists {date:dd/MM/yyyy} verwijderd • klaar om volledig opnieuw te plannen.";
        RefreshPlaylistCoverage196();
    }

    void DeletePeriodPlaylists_Click(object sender, RoutedEventArgs e)
    {
        var start = (PeriodStartPicker.SelectedDate ?? PlanningDate.Date).Date;
        var end = (PeriodEndPicker.SelectedDate ?? start).Date;
        if (end < start) (start, end) = (end, start);
        var result = WpfMessageBox.Show(
            $"Alle geplande playlistitems van {start:dd/MM/yyyy} t.e.m. {end:dd/MM/yyyy} verwijderen?\n\nUurindelingen en templatekoppelingen blijven behouden.",
            "Periodeplaylists verwijderen", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (result != MessageBoxResult.Yes) return;

        var removedDays = 0;
        for (var date = start; date <= end; date = date.AddDays(1))
        {
            if (_periodPlans.TryGetValue(date, out var stored))
            {
                foreach (var hour in stored) hour.Items.Clear();
                removedDays++;
            }
            if (date == PlanningDate.Date)
                foreach (var hour in _hours.Where(x => x.HourStart.Date == date)) hour.Items.Clear();
        }

        PlaylistGrid.ItemsSource = HoursGrid.SelectedItem is HourBlock selected ? selected.Items : null;
        PlaylistGrid.Items.Refresh();
        AppendPlanningLog($"Periodeplaylists verwijderd: {start:dd/MM/yyyy} t.e.m. {end:dd/MM/yyyy}.\n");
        StatusText.Text = $"Periodeplaylists verwijderd • {removedDays} opgebouwde dagen leeggemaakt • klaar voor herplanning.";
        RefreshPlaylistCoverage196();
    }

    void BuildPeriod_Click(object sender, RoutedEventArgs e)
    {
        PrepareTemplateEditorsForPlanning();
        var start = PeriodStartPicker.SelectedDate ?? PlanningDate.Date;
        var end = PeriodEndPicker.SelectedDate ?? start;
        if (end < start) (start, end) = (end, start);
        _periodPlans.Clear();
        for (var date = start.Date; date <= end.Date; date = date.AddDays(1)) _periodPlans[date] = BuildHoursForDate(date);
        StatusText.Text = $"Periode opgebouwd: {start:dd/MM/yyyy} t.e.m. {end:dd/MM/yyyy} • {_periodPlans.Count} dagen";
    }

    async void PlanPeriod_Click(object sender, RoutedEventArgs e)
    {
        if (_planningCts is not null)
        {
            StatusText.Text = "Er loopt al een planning. Annuleer die eerst of wacht tot ze klaar is.";
            return;
        }
        PrepareTemplateEditorsForPlanning();
        var start = PeriodStartPicker.SelectedDate ?? PlanningDate.Date;
        var end = PeriodEndPicker.SelectedDate ?? start;
        if (end < start) (start, end) = (end, start);
        if (await QueueServerPlanning1516Async("Period", start, end)) return;
        var dayCountTotal = (end.Date - start.Date).Days + 1;
        var variants = Math.Clamp(_settings.PlanningVariants, 1, 50);
        var totalSteps = Math.Max(1, dayCountTotal * variants * 24);
        var periodStarted193 = DateTime.UtcNow;
        _periodPlans.Clear();
        BeginHighPerformancePlanning193();
        _buildingPeriod = true;
        BeginBulkPlanningLog();
        BeginPlanningProgress($"Periode plannen • {start:dd/MM/yyyy}–{end:dd/MM/yyyy}");
        UpdatePlanningProgress(0, totalSteps, $"Voorbereiden • {dayCountTotal} dagen × {variants} varianten × 24 uur • {(_settings.TurboPlanning ? $"TURBO {_settings.MaxCpuCores} CPU-kernen" : "standaardmodus")}");
        await Dispatcher.Yield(DispatcherPriority.Render);
        try
        {
            var totalScore = 0.0;
            var dayIndex = 0;
            for (var date = start.Date; date <= end.Date; date = date.AddDays(1))
            {
                _planningCts!.Token.ThrowIfCancellationRequested();
                _hours.Clear();
                foreach (var hour in BuildHoursForDate(date)) _hours.Add(hour);
                await PrepareHookCacheForHoursAsync(_hours, _planningCts.Token, $"Periode {date:dd/MM/yyyy}");
                PreparePeriodHistoryCache(date);
                totalScore += await PlanCurrentDayVariantsAsync(false, _planningCts.Token, dayIndex * variants * 24, totalSteps, $"{date:dd/MM/yyyy} ({dayIndex + 1}/{dayCountTotal})");
                _periodPlans[date] = _hours.Select(CloneHour).ToList();
                dayIndex++;
                await Dispatcher.Yield(DispatcherPriority.Background);
            }
            PlanningDatePicker.SelectedDate = start;
            _hours.Clear();
            foreach (var hour in _periodPlans[start.Date]) _hours.Add(CloneHour(hour));
            HoursGrid.SelectedIndex = 0;
            var elapsed193 = DateTime.UtcNow - periodStarted193;
            StatusText.Text = $"Periode gepland: {start:dd/MM/yyyy} t.e.m. {end:dd/MM/yyyy} • {dayIndex} dagen • totaalscore {totalScore:0.0} • tijd {FormatPlanningElapsed193(elapsed193)} • {(_settings.TurboPlanning ? "TURBO" : "standaard")}";
            AppendPlanningLog($"PERFORMANCE 1.4.94: periode klaar in {FormatPlanningElapsed193(elapsed193)} • turbo={_settings.TurboPlanning} • cores={_settings.MaxCpuCores} • varianten={variants}.\n");
            AutoCommitRemotePlanning1507("periodeplanning");
        }
        catch (OperationCanceledException)
        {
            StatusText.Text = $"Periodeplanning geannuleerd • {_periodPlans.Count}/{dayCountTotal} volledige dagen bewaard.";
            if (_periodPlans.Count > 0)
            {
                var first = _periodPlans.Keys.OrderBy(x => x).First();
                PlanningDatePicker.SelectedDate = first;
                _hours.Clear();
                foreach (var hour in _periodPlans[first]) _hours.Add(CloneHour(hour));
                HoursGrid.SelectedIndex = 0;
            }
        }
        catch (Exception ex)
        {
            WpfMessageBox.Show(ex.Message, "Planningsfout", MessageBoxButton.OK, MessageBoxImage.Error);
            StatusText.Text = $"Periodeplanning gestopt • {_periodPlans.Count} volledige dagen bewaard.";
        }
        finally
        {
            _buildingPeriod = false;
            ClearPeriodHistoryCache();
            var perf193 = EndHighPerformancePlanning193();
            if (!string.IsNullOrWhiteSpace(perf193)) AppendPlanningLog(perf193 + "\n");
            EndPlanningProgress();
            EndBulkPlanningLog();
            RefreshPlaylistCoverage196();
        }
    }

    void BeginBulkPlanningLog()
    {
        _bulkPlanningLogBuffer.Clear();
        _bulkPlanningLogEnabled = true;
        _bulkPlanningLogTruncated = false;
    }

    void AppendPlanningLog(string text)
    {
        if (!_bulkPlanningLogEnabled)
        {
            PlanningLogBox.AppendText(text);
            return;
        }

        // Een TextBox na elk gepland item bijwerken maakt een volledige week exponentieel
        // trager. Tijdens periodeplanning bufferen we het log en schrijven we één keer.
        const int maxBufferedCharacters = 400_000;
        if (_bulkPlanningLogBuffer.Length < maxBufferedCharacters)
        {
            var remaining = maxBufferedCharacters - _bulkPlanningLogBuffer.Length;
            if (text.Length <= remaining) _bulkPlanningLogBuffer.Append(text);
            else
            {
                _bulkPlanningLogBuffer.Append(text.AsSpan(0, remaining));
                _bulkPlanningLogTruncated = true;
            }
        }
        else _bulkPlanningLogTruncated = true;
    }

    void EndBulkPlanningLog()
    {
        _bulkPlanningLogEnabled = false;
        if (_bulkPlanningLogBuffer.Length > 0)
            PlanningLogBox.AppendText(_bulkPlanningLogBuffer.ToString());
        if (_bulkPlanningLogTruncated)
            PlanningLogBox.AppendText("\n[Weekplanning-log ingekort om de planner snel en responsief te houden.]\n");
        _bulkPlanningLogBuffer.Clear();
        _bulkPlanningLogTruncated = false;
    }

    void BeginPlanningProgress(string message)
    {
        _planningCts?.Dispose();
        _planningCts = new CancellationTokenSource();
        _planningStartedAt = DateTime.Now;
        _lastPlanningUiRefreshUtc = DateTime.MinValue;

        // Maximum-prestatiemodus: zorg dat PLINQ/ThreadPool onmiddellijk alle ingestelde
        // CPU-kernen kan benutten. AboveNormal houdt Windows en audio/UI nog responsief.
        try
        {
            var process = System.Diagnostics.Process.GetCurrentProcess();
            _previousPlanningPriority = process.PriorityClass;
            // Planning krijgt voorrang, maar nooit Windows HIGH: dat kan Kestrel/audio en
            // de OS memory/stack manager uithongeren. AboveNormal is de veilige bovengrens.
            process.PriorityClass = System.Diagnostics.ProcessPriorityClass.AboveNormal;
            var workers = _buildingPeriod
                ? Math.Max(1, Environment.ProcessorCount)
                : Math.Clamp(_settings.MaxCpuCores, 1, Environment.ProcessorCount);
            ThreadPool.GetMinThreads(out var currentWorkers, out var currentIo);
            var desiredPlanningWorkers = Math.Min(64, Math.Max(8, workers * 2));
            var desiredPlanningIo = Math.Min(32, Math.Max(4, Environment.ProcessorCount));
            ThreadPool.SetMinThreads(Math.Max(currentWorkers, desiredPlanningWorkers), Math.Max(currentIo, desiredPlanningIo));
        }
        catch { /* prioriteit is een optimalisatie, nooit een planningsvereiste */ }

        PlanningProgressBar.Value = 0;
        PlanningProgressBar.Visibility = Visibility.Visible;
        CancelPlanningButton.Visibility = Visibility.Visible;
        StatusText.Text = message;
    }

    void UpdatePlanningProgress(int completed, int total, string detail)
    {
        var safeTotal = Math.Max(1, total);
        var percent = Math.Clamp(completed * 100.0 / safeTotal, 0, 100);
        PlanningProgressBar.Value = percent;
        var elapsed = DateTime.Now - _planningStartedAt;
        var etaText = "ETA berekenen…";
        if (completed > 0 && completed < safeTotal)
        {
            var secondsPerStep = elapsed.TotalSeconds / completed;
            var remaining = TimeSpan.FromSeconds(Math.Max(0, secondsPerStep * (safeTotal - completed)));
            etaText = $"nog ± {remaining:hh\\:mm\\:ss}";
        }
        else if (completed >= safeTotal) etaText = "bijna klaar";
        StatusText.Text = $"{percent:0}% • {detail} • {etaText} • verstreken {elapsed:hh\\:mm\\:ss}";
    }

    void CancelPlanning_Click(object sender, RoutedEventArgs e)
    {
        if (_planningCts is null) return;
        CancelPlanningButton.IsEnabled = false;
        StatusText.Text = "Annuleren aangevraagd… de huidige berekeningsstap wordt veilig afgerond.";
        _planningCts.Cancel();
    }

    void EndPlanningProgress()
    {
        PlanningProgressBar.Visibility = Visibility.Collapsed;
        CancelPlanningButton.Visibility = Visibility.Collapsed;
        CancelPlanningButton.IsEnabled = true;
        _planningCts?.Dispose();
        _planningCts = null;
        try
        {
            if (_previousPlanningPriority.HasValue)
                System.Diagnostics.Process.GetCurrentProcess().PriorityClass = _previousPlanningPriority.Value;
        }
        catch { }
        _previousPlanningPriority = null;
    }

    double ScorePlannedDay()
    {
        double score = _hours.Sum(CountRuleViolations) * 1000.0;
        foreach (var h in _hours)
        {
            // Een playlistvariant met lege verplichte muziekposities mag nooit winnen van
            // een volledig planbare variant, ongeacht zachte scores.
            score += h.Items.Count(x => IsMusicBlockPlanningError188(x)) * 1_000_000.0;
            var ordered = h.Items.OrderBy(x => x.Start).ToList();
            for (var i = 1; i < ordered.Count; i++)
            {
                if (ordered[i].Start < ordered[i-1].Start) score += 500;
                if (ordered[i].SongId.HasValue && ordered[i-1].SongId == ordered[i].SongId) score += 2000;
            }
            var boundary = h.HourStart.AddMinutes(h.BoundaryMinute);
            var lastAudio = ordered.Where(x => x.Duration > TimeSpan.Zero && x.Start <= boundary).OrderBy(x => x.Start).LastOrDefault();
            if (lastAudio is not null) score += Math.Abs((boundary - (lastAudio.Start + lastAudio.Duration)).TotalSeconds) / 10.0;
        }
        return score;
    }

    static bool IsTothSlotType(string? type)
    {
        var normalized = (type ?? "").Trim().Replace("_", "-").Replace(" ", "-");
        return normalized.Equals("TOTH", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals("TOTH-slot", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals("TOTHslot", StringComparison.OrdinalIgnoreCase);
    }

    void PlanHour(HourBlock h, bool status = true)
    {
        h.Items.Clear();

        // TPI/Regional-items worden niet vooraf op hun nominale kloktijd in het uur gezet.
        // Ze worden pas ingevoegd wanneer het uurtemplate een Advertising- of Regional-element bereikt.
        // De tijd uit het TPI-bestand dient alleen om het juiste blok aan het juiste uur/slot te koppelen.
        var hourTemplate = _hourTemplates.FirstOrDefault(x => x.Name.Equals(h.TemplateName, StringComparison.OrdinalIgnoreCase));
        var musicTemplate = _musicBlocks.FirstOrDefault(x => x.Name.Equals(h.MusicTemplateName, StringComparison.OrdinalIgnoreCase));
        var cursor = h.HourStart;
        var hasTothSlot = hourTemplate?.Elements.Any(x => IsTothSlotType(x.Type)) == true;
        if (!hasTothSlot) ExecuteTothProfiles(h, ref cursor);

        if (hourTemplate is not null)
        {
            foreach (var element in hourTemplate.Elements.OrderBy(x => x.Order))
                ExecuteHourTemplateElement(h, element, musicTemplate, ref cursor);

            // Veiligheidscontrole voor oude projecten/typenamen: wanneer er een expliciet
            // TOTH-slot bestaat, mag een automatisch TOTH-profiel niet vóór de positie van
            // dat slot terechtkomen. De eigenlijke slotuitvoering hierboven blijft behouden.
            if (hasTothSlot)
            {
                var firstSlotToth = h.Items
                    .Where(x => x.Type.Equals("TOTH", StringComparison.OrdinalIgnoreCase)
                                && x.Source.StartsWith("TOTH", StringComparison.OrdinalIgnoreCase))
                    .OrderBy(x => x.Start)
                    .FirstOrDefault();
                if (firstSlotToth is not null && firstSlotToth.Start < h.HourStart)
                    firstSlotToth.Start = h.HourStart;
            }
        }
        else if (musicTemplate is not null)
        {
            // Veilige fallback voor oude projecten zonder gekoppeld uurtemplate.
            GenerateBlockIntoHour(h, musicTemplate, 1, ref cursor, h.HourStart.AddMinutes(h.BoundaryMinute));
        }

        EnsureHourTargetDuration(h, hourTemplate, musicTemplate, ref cursor);

        // 1.4.91: een uur mag niet doorgaan naar Tune/imaging zolang een FOUT-item
        // automatisch invulbaar is. Dit is dezelfde herstelroute als de handmatige knop.
        AutoRepairPlanningErrorsInHour190(h, rebuildImaging: false);

        ApplyTuneOfWeek(h);
        ApplyStationJinglePlanning(h);
        EnsureTuneOfWeekPair(h);
        // 1.4.66: laatste integriteitscontrole nadat Tune- en stationimaging zijn ingevoegd.
        // Nummerjingles mogen nooit achter hun hitlijsttrack terechtkomen.
        RepairListNumberJingleTimingAfterImaging(h);

        var commandMoment = h.HourStart.AddMinutes(Math.Clamp(hourTemplate?.TargetDurationMinutes ?? 60, 1, 120));
        if (h.ForceNextHour && !h.Items.Any(x => x.Type == "Commando" && x.Start == commandMoment))
            h.Items.Add(new PlaylistItem { Start = commandMoment, Type = "Commando", Title = _settings.BoundaryCommand, Duration = TimeSpan.Zero, Locked = true, Source = "Uurgrens" });

        // 1.4.86: finale beschermingslaag nadat ALLE uurcontent is toegevoegd.
        // Optionele nummerjingle -> TOTW-jingle -> TOTW-song. Tussen TOTW-jingle en song staat letterlijk niets.
        ProtectTuneOfWeekPair186(h);
        SortHour(h);
        if (status)
        {
            if (HoursGrid.SelectedItem == h) PlaylistGrid.ItemsSource = h.Items;
            StatusText.Text = $"Uur {h.HourText} gegenereerd • {h.Items.Count} items • {CountRuleViolations(h)} waarschuwingen";
        }
    }

    void EnsureHourTargetDuration(HourBlock h, HourTemplateModel? hourTemplate, MusicBlockTemplate? rosterTemplate, ref DateTime cursor)
    {
        if (hourTemplate is null || !hourTemplate.FillToTargetDuration) return;
        var target = h.HourStart.AddMinutes(Math.Clamp(hourTemplate.TargetDurationMinutes, 1, 120));
        var currentEnd = h.Items.Where(x => x.Duration > TimeSpan.Zero).Select(x => x.Start + x.Duration).DefaultIfEmpty(cursor).Max();
        if (currentEnd > cursor) cursor = currentEnd;
        if (cursor >= target.AddSeconds(-2)) return;

        var lastMusicElement = hourTemplate.Elements
            .Where(x => x.Type.Equals("Muziekblok", StringComparison.OrdinalIgnoreCase))
            .OrderBy(x => x.Order)
            .LastOrDefault();
        if (lastMusicElement is null || !hourTemplate.RepeatLastMusicBlock) return;

        var useRosterTemplate = lastMusicElement.UseRosterMusicTemplate == true
            || (lastMusicElement.UseRosterMusicTemplate is null && string.IsNullOrWhiteSpace(lastMusicElement.MusicTemplateName));
        var requestedTemplateName = useRosterTemplate
            ? h.MusicTemplateName
            : (!string.IsNullOrWhiteSpace(lastMusicElement.MusicTemplateName) ? lastMusicElement.MusicTemplateName : h.MusicTemplateName);
        var selectedTemplate = ResolveMusicBlocksForStation(h.Station)
            .FirstOrDefault(x => x.Name.Equals(requestedTemplateName, StringComparison.OrdinalIgnoreCase))
            ?? rosterTemplate;
        if (selectedTemplate is null) return;

        var blockNumber = ResolveHourMusicBlockNumber(lastMusicElement);
        var safety = 0;
        while (cursor < target.AddSeconds(-2) && safety++ < 20)
        {
            var before = cursor;
            GenerateBlockIntoHour(h, selectedTemplate, blockNumber, ref cursor, target, fillerMode: true);
            if (cursor <= before.AddMilliseconds(10)) break;
        }

        var finalEnd = h.Items.Where(x => x.Duration > TimeSpan.Zero).Select(x => x.Start + x.Duration).DefaultIfEmpty(cursor).Max();
        AppendPlanningLog($"Uurvulling: {h.HourStart:dd/MM/yyyy HH:00} gevuld tot {finalEnd:HH:mm:ss} met {selectedTemplate.Name} blok {blockNumber}.\n");
    }

    void ExecuteHourTemplateElement(HourBlock h, HourTemplateElement element, MusicBlockTemplate? musicTemplate, ref DateTime cursor)
    {
        AdvanceCursorPastLockedTraffic(h, ref cursor);
        var type = element.Type.Trim();
        var target = element.TargetMinute > 0 ? h.HourStart.AddMinutes(element.TargetMinute) : cursor;
        if (element.Timing.Equals("Hard", StringComparison.OrdinalIgnoreCase) && target > cursor) cursor = target;

        if (type is "Begin uur" or "Start of Hour")
        {
            AddReferencedItem(h, element, ref cursor, "TOTH");
            return;
        }

        if (IsTothSlotType(type))
        {
            ExecuteTothProfiles(h, ref cursor, cursor);
            return;
        }

        if (type == "Muziekblok")
        {
            var useRosterTemplate = element.UseRosterMusicTemplate == true
                || (element.UseRosterMusicTemplate is null && string.IsNullOrWhiteSpace(element.MusicTemplateName));
            var requestedTemplateName = useRosterTemplate
                ? h.MusicTemplateName
                : (!string.IsNullOrWhiteSpace(element.MusicTemplateName)
                    ? element.MusicTemplateName
                    : (_musicBlocks.Any(x => x.Name.Equals(element.Reference, StringComparison.OrdinalIgnoreCase)) ? element.Reference : h.MusicTemplateName));
            var selectedTemplate = ResolveMusicBlocksForStation(h.Station)
                .FirstOrDefault(x => x.Name.Equals(requestedTemplateName, StringComparison.OrdinalIgnoreCase))
                ?? musicTemplate;
            if (selectedTemplate is null) return;
            var blockNumber = ResolveHourMusicBlockNumber(element);
            var positionsForBlock = selectedTemplate.Positions
                .Where(x => x.BlockNumber == blockNumber)
                .OrderBy(x => x.Order)
                .ToList();
            if (positionsForBlock.Count == 0)
            {
                var message = $"Muziektemplate {selectedTemplate.Name} bevat geen posities in muziekblok {blockNumber}. " +
                              "Rotation One gebruikt niet stilzwijgend blok 1.";
                AppendPlanningLog($"FOUT: Playlist {h.HourStart:dd/MM/yyyy HH:00} • station {h.Station} • uurtemplate {h.TemplateName} • muziektemplate {selectedTemplate.Name} • blok {blockNumber}\nWaarom: {message}\n\n");
                h.Items.Add(new PlaylistItem
                {
                    Start = cursor,
                    Type = "FOUT",
                    Title = $"Leeg muziekblok: {selectedTemplate.Name} blok {blockNumber}",
                    Category = selectedTemplate.Name,
                    Duration = TimeSpan.Zero,
                    Locked = false,
                    Source = "Uurtemplate muziekblokcontrole",
                    Notes = message
                });
                return;
            }
            var endLimit = FindNextAnchor(h, cursor, element, h.HourStart.AddMinutes(h.BoundaryMinute));
            GenerateBlockIntoHour(h, selectedTemplate, blockNumber, ref cursor, endLimit);
            return;
        }

        if (IsRandomFolderElementType(type))
        {
            AddRandomFolderItem(h, element, ref cursor);
            return;
        }

        if (type.Equals("Lijstpositie", StringComparison.OrdinalIgnoreCase))
        {
            AddWeeklyListPosition(h, element, ref cursor);
            return;
        }

        if (type.Equals("Hookoverzicht", StringComparison.OrdinalIgnoreCase))
        {
            AddHookOverviewTemplateElement(h, element, ref cursor);
            return;
        }

        if (type.Equals("Advertising", StringComparison.OrdinalIgnoreCase))
        {
            // Advertising wordt bij het genereren van een playlist bewust NIET gevuld,
            // ook niet wanneer er al een advertentie-TPI in de projectcache zit.
            // De planner bewaart alleen de exacte positie en het bloknummer. Pas via
            // "Advertenties inlezen + playlists bijwerken" worden de echte spots toegevoegd.
            var blockNumber = ResolveAdvertisingBlockNumber(element);
            element.AdvertisingBlock = blockNumber;
            element.Reference = $"Advertising blok {blockNumber}";

            h.Items.Add(new PlaylistItem
            {
                Start = cursor,
                Type = "Advertising",
                Title = $"Advertising blok {blockNumber}",
                Category = "Advertising",
                Duration = TimeSpan.Zero,
                Locked = true,
                Station = h.Station,
                Source = "Advertising placeholder – wacht op TPI-import",
                TrafficBlockNumber = blockNumber,
                TemplateAdvertisingBlockNumber = blockNumber,
                TrafficBlockStart = h.HourStart,
                Notes = $"AdvertisingBlock={blockNumber}"
            });
            AppendPlanningLog($"Advertising blok {blockNumber}: lege placeholder gepland; spots worden pas achteraf via Advertising synchroniseren toegevoegd.\n");
            return;
        }

        if (type == "Regional")
        {
            // Regionale TPI-blokken blijven inhoudsbronnen.
            // Zodra het template dit element bereikt, wordt het eerstvolgende nog niet gebruikte
            // blok voor dit uur ingevoegd op de actuele playlistcursor.
            var trafficBlock = FindTrafficBlockForTemplateElement(h, element, type);
            if (trafficBlock.Count > 0)
            {
                // Soft timing is uitsluitend een streefpositie. Indien er nog ruimte is, mag het
                // voorafgaande muziekblok tot ongeveer die minuut vullen, maar reclame start nooit
                // kunstmatig exact op xx:20/xx:45 enkel omdat het TPI-bestand dat vermeldt.
                if (element.Timing.Equals("Soft", StringComparison.OrdinalIgnoreCase)
                    && element.TargetMinute > 0
                    && musicTemplate is not null)
                {
                    var softTarget = h.HourStart.AddMinutes(element.TargetMinute);
                    if (cursor < softTarget.AddSeconds(-20))
                    {
                        var blockNumber = ParseBlockNumber(element.Reference);
                        GenerateBlockIntoHour(h, musicTemplate, blockNumber, ref cursor, softTarget);
                    }
                }

                var blockStart = cursor;
                foreach (var sourceItem in trafficBlock)
                {
                    var item = Clone(sourceItem);
                    item.Start = cursor;
                    item.Locked = true;
                    item.Notes = string.IsNullOrWhiteSpace(item.Notes)
                        ? $"Ingevoegd via {type}-element"
                        : item.Notes + $" • Ingevoegd via {type}-element";
                    h.Items.Add(item);
                    cursor += item.Duration;
                }

                AppendPlanningLog($"{type}-blok ingevoegd om {blockStart:HH:mm:ss} via template '{h.TemplateName}'.\n");
                return;
            }

            // Geen passend blok gevonden. Een optioneel element wordt stil overgeslagen;
            // anders blijft een zichtbare waarschuwing in de playlist staan.
            if (element.Optional) return;
            h.Items.Add(new PlaylistItem
            {
                Start = cursor,
                Type = type,
                Title = element.Reference,
                Duration = TimeSpan.Zero,
                Locked = true,
                Source = "Template – bron ontbreekt",
                Notes = "Geen nog niet gebruikt TPI/Regional-blok voor dit uur gevonden."
            });
            return;
        }

        if (type.Equals("Coming up hook", StringComparison.OrdinalIgnoreCase))
        {
            AddComingUpHookTemplateElement(h, element, ref cursor);
            return;
        }

        if (IsExternalTemplateElementType1504(type))
        {
            AddExternalTemplateItem1504(h, element, ref cursor);
            return;
        }

        if (type is "Specifiek item" or "Jingle" or "Promo" or "Voicetrack" or "Nieuws" or "Commando" or "Einde uur" or "Wachttijd" or "Subplaylist")
        {
            AddReferencedItem(h, element, ref cursor, type);
            return;
        }
    }

    static bool IsRandomFolderElementType(string? type)
    {
        var value = (type ?? "").Trim();
        return value.Equals("Random uit map", StringComparison.OrdinalIgnoreCase)
            || value.Equals("Willekeurige map", StringComparison.OrdinalIgnoreCase)
            || value.Equals("Map", StringComparison.OrdinalIgnoreCase);
    }

    Song? SelectRandomRuleAwareCandidate(IReadOnlyList<Song> candidates)
    {
        if (candidates.Count == 0) return null;
        if (candidates.Count == 1) return candidates[0];

        // BuildCandidatePool heeft harde regels al afgefilterd en sorteert op de volledige
        // Rotation One-score (zachte regels, rotatie, flow, metadata, enz.). Voor dit
        // uurtemplate-element willen we bewust géén vaste #1 kiezen: iedere geldige kandidaat
        // houdt een kans, maar hoger scorende songs krijgen meer gewicht.
        var totalWeight = 0.0;
        var weights = new double[candidates.Count];
        for (var i = 0; i < candidates.Count; i++)
        {
            // Langzame rank-afbouw: ook lager gerangschikte geldige songs blijven meedoen,
            // terwijl zachte regels zichtbaar invloed houden op de uiteindelijke keuze.
            var weight = 1.0 / Math.Sqrt(1.0 + (i * 0.35));
            weights[i] = weight;
            totalWeight += weight;
        }

        var roll = Random.Shared.NextDouble() * totalWeight;
        for (var i = 0; i < candidates.Count; i++)
        {
            roll -= weights[i];
            if (roll <= 0) return candidates[i];
        }
        return candidates[^1];
    }

    void AddRandomFolderItem(HourBlock h, HourTemplateElement element, ref DateTime cursor)
    {
        var folderPath = (element.Reference ?? "").Trim();
        var folderDisplay = IsVirtualDatabaseReference169(folderPath) ? VirtualReferenceDisplay169(folderPath) : folderPath;
        var planningContext = NextMusicPlanningContext(h);
        var endLimit = FindNextAnchor(h, cursor, element, h.HourStart.AddMinutes(h.BoundaryMinute));

        if (string.IsNullOrWhiteSpace(folderPath))
        {
            var message = "Er is nog geen bibliotheekmap gekozen voor 'Random uit map'.";
            AppendPlanningLog($"FOUT: Playlist {h.HourStart:dd/MM/yyyy HH:00} • {message}\n");
            if (!element.Optional)
            {
                h.Items.Add(new PlaylistItem
                {
                    Start = cursor, Type = "FOUT", Title = "Random uit map: geen map gekozen",
                    Category = "Random uit map", Station = h.Station, Duration = TimeSpan.Zero,
                    Locked = false, Source = "Plannerfout", IsPlanningError = true,
                    ErrorReason = message, ErrorLocation = $"Uurtemplate {h.TemplateName} • positie {element.Order}",
                    PlanningBlockName = "Random uit map", PlanningPositionOrder = element.Order,
                    PlanningIncludeFolders = "", PlanningContext = planningContext
                });
            }
            return;
        }

        var position = new MusicBlockPosition
        {
            BlockNumber = 1,
            Order = Math.Max(1, element.Order),
            IncludeFolders = folderPath,
            MinEnergy = 1,
            MaxEnergy = 5,
            MaxDurationSeconds = 24 * 60 * 60,
            Optional = element.Optional,
            Notes = "Uurtemplate: Random uit map"
        };

        var candidates = BuildRandomFolderCandidatePool(folderPath, cursor, h.Station, h);
        var ruleValidCount = candidates.Count;
        if (endLimit > cursor)
        {
            // cursor is a ref-parameter and may not be captured by a LINQ lambda (CS1628).
            // Take a local snapshot for the duration-fit filter.
            var cursorSnapshot = cursor;
            candidates = candidates.Where(song => cursorSnapshot + song.Duration <= endLimit).ToList();
        }

        var song = SelectRandomRuleAwareCandidate(candidates);
        if (song is null)
        {
            var folderItems = CandidateItemsInExactFolder(folderPath).ToList();
            string baseReason;
            if (folderItems.Count == 0)
                baseReason = $"De gekozen bron bevat geen actieve items met een geldige duur (bron: {folderDisplay}).";
            else if (ruleValidCount == 0)
            {
                var types = string.Join(", ", folderItems.GroupBy(x => string.IsNullOrWhiteSpace(x.ItemType) ? "Muziek" : x.ItemType)
                    .OrderByDescending(g => g.Count()).Take(6).Select(g => $"{g.Key} {g.Count()}"));
                baseReason = $"Er zijn {folderItems.Count} item(s) in de map ({types}), maar geen kandidaat voldoet aan de actieve regels op {cursor:HH:mm:ss}.";
            }
            else
                baseReason = $"Er zijn {folderItems.Count} mapitems en {ruleValidCount} regelgeldige kandidaten, maar geen item past binnen de resterende tijd.";
            var reason = endLimit > cursor
                ? baseReason + $" Het item moet vóór het volgende anker om {endLimit:HH:mm:ss} passen."
                : baseReason;
            AppendPlanningLog($"FOUT: Playlist {h.HourStart:dd/MM/yyyy HH:00} • random uit bron '{folderDisplay}'\nWaarom: {reason}\n\n");
            if (!element.Optional)
            {
                h.Items.Add(new PlaylistItem
                {
                    Start = cursor,
                    Type = "FOUT",
                    Title = $"Geen geldig item uit bron: {folderDisplay}",
                    Category = folderDisplay,
                    Station = h.Station,
                    Duration = TimeSpan.Zero,
                    Locked = false,
                    Source = "Plannerfout – random uit map",
                    IsPlanningError = true,
                    ErrorReason = reason,
                    ErrorLocation = $"Playlist {h.HourStart:dd/MM/yyyy HH:00} • uurtemplate {h.TemplateName} • positie {element.Order}",
                    PlanningBlockName = "Random uit map",
                    PlanningPositionOrder = element.Order,
                    PlanningIncludeFolders = folderPath,
                    PlanningContext = planningContext
                });
            }
            return;
        }

        h.Items.Add(new PlaylistItem
        {
            SongId = song.Id,
            Start = cursor,
            Type = string.IsNullOrWhiteSpace(song.ItemType) ? "Muziek" : song.ItemType,
            Artist = song.Artist,
            Title = song.Title,
            Category = song.Category,
            Duration = song.Duration,
            Station = h.Station,
            Source = $"Random uit map – {folderDisplay}",
            FileName = ResolveSongAudioPath(song),
            Locked = element.Locked,
            Notes = $"Willekeurig gekozen uit dynamische bron '{folderDisplay}' met itemtype-profiel en regels actief.",
            PlanningBlockName = "Random uit map",
            PlanningPositionOrder = element.Order,
            PlanningIncludeFolders = folderPath,
            PlanningContext = planningContext
        });
        cursor += song.Duration;
        AppendPlanningLog($"Random uit map: [{song.ItemType}] {song.Artist} – {song.Title} gekozen uit '{folderDisplay}' met itemtype-profiel en regels actief.\n");
    }

    List<PlaylistItem> FindTrafficBlockForTemplateElement(HourBlock h, HourTemplateElement element, string type)
    {
        bool IsRightSource(PlaylistItem x) => type == "Advertising"
            ? x.Source.Contains("Advert", StringComparison.OrdinalIgnoreCase)
              || x.Type.Contains("Advert", StringComparison.OrdinalIgnoreCase)
              || x.Type.Contains("Commercial", StringComparison.OrdinalIgnoreCase)
            : x.Source.Contains("Regional", StringComparison.OrdinalIgnoreCase)
              || x.Type.Contains("Regional", StringComparison.OrdinalIgnoreCase);

        static int BlockNumberOf(PlaylistItem x)
        {
            if (x.TrafficBlockNumber > 0) return x.TrafficBlockNumber;
            var block = System.Text.RegularExpressions.Regex.Match(x.Notes ?? "", @"(?:TPI\s*blok|AdvertisingBlock=)\s*(\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            return block.Success && int.TryParse(block.Groups[1].Value, out var n) ? n : 0;
        }

        string BlockKey(PlaylistItem x)
        {
            var number = BlockNumberOf(x);
            var slot = x.TrafficBlockStart ?? x.Start;
            var sourceFile = string.IsNullOrWhiteSpace(x.TrafficSourceFile) ? x.Source : x.TrafficSourceFile;
            return $"{sourceFile}|{slot:yyyyMMddHHmmss}|{number}";
        }

        var requestedBlock = type == "Advertising"
            ? ResolveAdvertisingBlockNumber(element)
            : ParseBlockNumber(element.Reference);

        var alreadyUsed = h.Items.Where(IsRightSource).Select(BlockKey).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var allCandidates = _traffic
            .Where(x => x.Start.Date == h.HourStart.Date
                        && (x.TrafficBlockStart ?? x.Start).Hour == h.HourStart.Hour
                        && IsRightSource(x)
                        && (type != "Advertising"
                            || string.IsNullOrWhiteSpace(x.Station)
                            || StationNamesEqual(x.Station, h.Station)))
            .OrderBy(x => x.TrafficBlockStart ?? x.Start)
            .ThenBy(x => x.Start)
            .ToList();

        if (allCandidates.Count == 0) return new List<PlaylistItem>();

        var groups = allCandidates.GroupBy(BlockKey).ToList();

        // Advertising is STRIKT op het B-nummer uit de externe advertentie-TPI gekoppeld.
        // B 1 mag alleen Advertising blok 1 vervangen, B 2 alleen blok 2, enzovoort.
        // Er is bewust geen chronologische fallback: een verkeerd blok is gevaarlijker
        // dan een zichtbare lege placeholder die de gebruiker kan corrigeren.
        if (type == "Advertising")
        {
            if (requestedBlock <= 0) return new List<PlaylistItem>();
            var exactAdvertising = groups.FirstOrDefault(g => !alreadyUsed.Contains(g.Key)
                && g.Any(x => BlockNumberOf(x) == requestedBlock));
            return exactAdvertising is null
                ? new List<PlaylistItem>()
                : exactAdvertising.OrderBy(x => x.Start).ToList();
        }

        // Regional blijft op volgorde werken, omdat dat bronformaat niet noodzakelijk
        // dezelfde bloknummer-semantiek als de advertentie-TPI gebruikt.
        var selected = groups.FirstOrDefault(g => !alreadyUsed.Contains(g.Key)
            && (requestedBlock <= 0 || g.Any(x => BlockNumberOf(x) == requestedBlock)));
        selected ??= groups.FirstOrDefault(g => !alreadyUsed.Contains(g.Key));
        return selected is null ? new List<PlaylistItem>() : selected.OrderBy(x => x.Start).ToList();
    }

    static void AdvanceCursorPastLockedTraffic(HourBlock h, ref DateTime cursor)
    {
        // A ref-parameter cannot be captured by a LINQ lambda. Work with a local snapshot,
        // then write the final value back to cursor below.
        var cursorSnapshot = cursor;
        var traffic = h.Items.Where(x => x.Locked && x.Start <= cursorSnapshot.AddSeconds(1)
            && x.Start + x.Duration > cursorSnapshot
            && (x.Category.Equals("Traffic", StringComparison.OrdinalIgnoreCase)
                || x.Source.Contains("Advert", StringComparison.OrdinalIgnoreCase)
                || x.Source.Contains("Regional", StringComparison.OrdinalIgnoreCase)
                || x.Type.Contains("Commercial", StringComparison.OrdinalIgnoreCase)))
            .OrderBy(x => x.Start).ToList();
        if (traffic.Count == 0) return;

        var end = traffic.Max(x => x.Start + x.Duration);
        while (true)
        {
            var next = h.Items.Where(x => x.Locked && x.Start >= end && x.Start <= end.AddSeconds(3)
                && (x.Category.Equals("Traffic", StringComparison.OrdinalIgnoreCase)
                    || x.Source.Contains("Advert", StringComparison.OrdinalIgnoreCase)
                    || x.Source.Contains("Regional", StringComparison.OrdinalIgnoreCase)
                    || x.Type.Contains("Commercial", StringComparison.OrdinalIgnoreCase)))
                .OrderBy(x => x.Start).FirstOrDefault();
            if (next is null) break;
            var nextEnd = next.Start + next.Duration;
            if (nextEnd <= end) break;
            end = nextEnd;
        }
        cursor = end;
    }

    static int ResolveHourMusicBlockNumber(HourTemplateElement element)
    {
        // Oudere .vmp-bestanden bevatten MusicBlockNumber nog niet. Door de property-initializer
        // komt die na deserialisatie dan als 1 binnen, ook wanneer Reference "Muziekblok 2/3/4" zegt.
        // De zichtbare referentie is daarom leidend wanneer ze expliciet een bloknummer bevat.
        var referenceBlock = ParseBlockNumber(element.Reference);
        if (referenceBlock > 0 && element.Reference.Trim().StartsWith("Muziekblok", StringComparison.OrdinalIgnoreCase))
            return Math.Clamp(referenceBlock, 1, 20);
        return Math.Clamp(element.MusicBlockNumber <= 0 ? 1 : element.MusicBlockNumber, 1, 20);
    }

    static int ParseExplicitBlockNumber(string reference)
    {
        var m = System.Text.RegularExpressions.Regex.Match(reference ?? "", @"(?:blok|block)\s*(\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return m.Success && int.TryParse(m.Groups[1].Value, out var n) ? Math.Clamp(n, 1, 20) : 0;
    }

    static int ParseBlockNumber(string reference)
    {
        var parsed = ParseExplicitBlockNumber(reference);
        return parsed > 0 ? parsed : 1;
    }

    static int ResolveAdvertisingBlockNumber(HourTemplateElement element)
    {
        var fromReference = ParseExplicitBlockNumber(element.Reference);
        if (fromReference > 0 && (element.Reference.Contains("advert", StringComparison.OrdinalIgnoreCase)
            || element.Reference.Contains("reclame", StringComparison.OrdinalIgnoreCase)
            || element.Reference.Contains("blok", StringComparison.OrdinalIgnoreCase)
            || element.Reference.Contains("block", StringComparison.OrdinalIgnoreCase)))
            return fromReference;
        return Math.Clamp(element.AdvertisingBlock <= 0 ? 1 : element.AdvertisingBlock, 1, 20);
    }

    DateTime FindNextAnchor(HourBlock h, DateTime cursor, HourTemplateElement current, DateTime boundary)
    {
        var fixedItem = h.Items.Where(x => x.Locked && x.Start > cursor).OrderBy(x => x.Start).FirstOrDefault();
        var template = _hourTemplates.FirstOrDefault(x => x.Name.Equals(h.TemplateName, StringComparison.OrdinalIgnoreCase));
        var nextTemplateMinute = template?.Elements.Where(x => x.Order > current.Order && x.TargetMinute > 0).OrderBy(x => x.Order).Select(x => (int?)x.TargetMinute).FirstOrDefault();
        var limit = boundary;
        if (fixedItem is not null && fixedItem.Start < limit) limit = fixedItem.Start;
        if (nextTemplateMinute.HasValue)
        {
            var t = h.HourStart.AddMinutes(nextTemplateMinute.Value);
            if (t > cursor && t < limit) limit = t;
        }
        return limit;
    }

    RankedList? ResolveListEdition(string listName, DateTime playlistDate)
    {
        var family = (listName ?? "").Trim();
        if (string.IsNullOrWhiteSpace(family)) return null;

        var date = playlistDate.Date;
        var weeklyFamily = _rankedLists
            .Where(x => x.IsWeeklyChart && x.ChartName.Equals(family, StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (weeklyFamily.Count > 0)
        {
            // 1.4.94: expliciete geldigheidsperiode wint altijd van ISO-week.
            // Daardoor kan bv. de zaterdagse Top 50 ook op de woensdag erna nog dezelfde editie gebruiken.
            var ranged = weeklyFamily
                .Where(x => x.BroadcastDate.HasValue && x.BroadcastEndDate.HasValue)
                .Where(x =>
                {
                    var from = x.BroadcastDate!.Value.Date;
                    var until = x.BroadcastEndDate!.Value.Date;
                    if (until < from) (from, until) = (until, from);
                    return date >= from && date <= until;
                })
                .OrderByDescending(x => x.BroadcastDate)
                .ThenByDescending(x => x.ImportedAt)
                .FirstOrDefault();
            if (ranged is not null) return ranged;

            // Achterwaartse compatibiliteit: oude projecten hadden alleen BroadcastDate en
            // gebruikten de volledige ISO-week. Zolang geen einddatum werd opgeslagen blijft
            // die oude editie dus exact hetzelfde werken.
            var isoYear = ISOWeek.GetYear(date);
            var isoWeek = ISOWeek.GetWeekOfYear(date);
            var legacy = weeklyFamily
                .Where(x => !x.BroadcastEndDate.HasValue
                    && x.ChartYear == isoYear
                    && x.ChartWeek == isoWeek)
                .OrderByDescending(x => x.ImportedAt)
                .FirstOrDefault();
            return legacy; // bewust géén oudere editie buiten range/week als fallback
        }

        return _rankedLists.Where(x => !x.IsWeeklyChart && x.Name.Equals(family, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(x => x.ImportedAt).FirstOrDefault();
    }

    static TimeSpan EstimatedMissingListSongDuration() => TimeSpan.FromSeconds(210);

    PlaylistItem BuildListPositionItem(string listName, int listPosition, DateTime start, string station, out string message)
    {
        var family = string.IsNullOrWhiteSpace(listName) ? "Top 50" : listName.Trim();
        var position = Math.Clamp(listPosition, 1, 500);
        var isoYear = ISOWeek.GetYear(start.Date);
        var isoWeek = ISOWeek.GetWeekOfYear(start.Date);
        var edition = ResolveListEdition(family, start.Date);
        if (edition is null)
        {
            message = $"{family} #{position}: week {isoWeek:00}/{isoYear} is nog niet beschikbaar.";
            return new PlaylistItem
            {
                Start = start, Type = "Lijstpositie", Title = $"{family} #{position} – week {isoWeek:00}/{isoYear} nog niet geladen",
                Category = family, Duration = EstimatedMissingListSongDuration(), Station = station, Locked = true,
                Source = "Lijstpositie – wacht op weekeditie", Notes = $"ListFamily={family} • ISOWeek={isoWeek:00}/{isoYear} • geschatte duur 03:30; rechtermuisknop om later opnieuw in te laden.",
                ListName = family, ListKey = position, ListOrder = position, IsListItem = true, PlanningContext = "ListPositionPlaceholder"
            };
        }

        var entry = edition.Entries.FirstOrDefault(x => x.Key == position);
        if (entry is null)
        {
            message = $"{family} #{position}: positie ontbreekt in week {isoWeek:00}/{isoYear}.";
            return new PlaylistItem
            {
                Start = start, Type = "Lijstpositie", Title = $"{family} #{position} – positie ontbreekt",
                Category = family, Duration = EstimatedMissingListSongDuration(), Station = station, Locked = true,
                Source = "Lijstpositie – positie ontbreekt", Notes = $"ListFamily={family} • ISOWeek={isoWeek:00}/{isoYear} • geschatte duur 03:30.",
                ListName = family, ListKey = position, ListOrder = position, IsListItem = true, PlanningContext = "ListPositionPlaceholder"
            };
        }

        var song = ResolveRankingEntrySong(entry, true);
        if (song is null)
        {
            var display = string.Join(" – ", new[] { entry.Artist, entry.Title }.Where(x => !string.IsNullOrWhiteSpace(x)));
            message = $"{family} #{position}: week {isoWeek:00}/{isoYear} bestaat, maar deze positie is nog niet aan een bibliotheeksong gekoppeld.";
            return new PlaylistItem
            {
                Start = start, Type = "Lijstpositie", Artist = entry.Artist, Title = string.IsNullOrWhiteSpace(entry.Title) ? (string.IsNullOrWhiteSpace(display) ? $"{family} #{position} – nog niet gekoppeld" : display) : entry.Title,
                Category = string.IsNullOrWhiteSpace(entry.Category) ? family : entry.Category,
                Duration = EstimatedMissingListSongDuration(), Station = station, Locked = true,
                Source = "Lijstpositie – song nog niet gekoppeld", Notes = $"ListFamily={family} • editie {edition.Name} • ISOWeek={isoWeek:00}/{isoYear} • geschatte duur 03:30.",
                ListName = family, ListKey = position, ListOrder = entry.Order, IsListItem = true, PlanningContext = "ListPositionPlaceholder"
            };
        }

        message = $"{family} #{position}: {song.Artist} – {song.Title} uit week {isoWeek:00}/{isoYear}.";
        return new PlaylistItem
        {
            SongId = song.Id, Start = start, Type = "Muziek", Artist = song.Artist, Title = song.Title,
            FileName = ResolveSongAudioPath(song),
            Category = string.IsNullOrWhiteSpace(song.Category) ? family : song.Category, Duration = song.Duration,
            Station = station, Locked = true, Source = $"Wekelijkse lijst – {family} week {isoWeek:00}/{isoYear}",
            Notes = $"ListFamily={family} • editie {edition.Name} • positie #{position}", ListName = family,
            ListKey = position, ListOrder = entry.Order, IsListItem = true, PlanningContext = "ListPosition"
        };
    }

    void AddWeeklyListPosition(HourBlock h, HourTemplateElement element, ref DateTime cursor)
    {
        var family = string.IsNullOrWhiteSpace(element.ListName) ? (string.IsNullOrWhiteSpace(element.Reference) ? "Top 50" : element.Reference.Trim()) : element.ListName.Trim();
        var position = Math.Clamp(element.ListPosition <= 0 ? 1 : element.ListPosition, 1, 500);
        element.ListName = family;
        element.ListPosition = position;
        element.Reference = family;
        element.Locked = true;

        // 1.4.37: als de weekeditie een nummerjingle-map heeft, zet automatisch
        // de jingle voor deze positie vóór de lijstsong. De lookup gebruikt alleen
        // de titel van het item in die map (bv. "Nummer 39"), nooit de artiest.
        var previewItem = BuildListPositionItem(family, position, cursor, h.Station, out var message);
        if (previewItem.PlanningContext.Equals("ListPosition", StringComparison.OrdinalIgnoreCase))
            TryAddNumberJingleBeforeTemplateListPosition(h, family, position, ref cursor);

        previewItem.Start = cursor;
        h.Items.Add(previewItem);
        cursor += previewItem.Duration;
        AppendPlanningLog($"Lijstpositie: {message}\n");
    }

    static bool IsReloadableListPosition(PlaylistItem item)
        => item.IsListItem
           && item.ListKey.HasValue
           && !string.IsNullOrWhiteSpace(item.ListName)
           && (item.Type.Equals("Muziek", StringComparison.OrdinalIgnoreCase)
               || item.Type.Equals("Lijstpositie", StringComparison.OrdinalIgnoreCase)
               || item.PlanningContext.Equals("ListPosition", StringComparison.OrdinalIgnoreCase)
               || item.PlanningContext.Equals("ListPositionPlaceholder", StringComparison.OrdinalIgnoreCase));

    static bool IsMovableListSequenceItem(PlaylistItem item) => !IsHardClockAnchorItem(item);

    void ReplaceListPositionInHour(HourBlock hour, PlaylistItem oldItem, bool showStatus)
    {
        if (!IsReloadableListPosition(oldItem))
        {
            if (showStatus) WpfMessageBox.Show("Selecteer eerst een muzieksong/lijstpositie uit een Top/Hitlijst. Nummerjingles worden bewust niet als lijstpositie vervangen.", "Lijstpositie opnieuw inladen", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var replacement = BuildListPositionItem(oldItem.ListName, oldItem.ListKey.Value, oldItem.Start, hour.Station, out var message);
        replacement.PresenterText = oldItem.PresenterText;
        replacement.DjNotes = oldItem.DjNotes;
        replacement.IntroText = oldItem.IntroText;
        replacement.OutroText = oldItem.OutroText;
        var oldDuration = oldItem.Duration;
        var index = hour.Items.IndexOf(oldItem);
        if (index < 0) return;
        hour.Items[index] = replacement;
        var delta = replacement.Duration - oldDuration;

        // De playliststructuur blijft intact: alleen timing ná deze positie schuift mee.
        // Een echte vaste TOTH/nieuws-anker stopt het schuiven; Advertising is juist deel
        // van de normale sequentie en mag dus mee opschuiven.
        for (var i = index + 1; i < hour.Items.Count; i++)
        {
            var item = hour.Items[i];
            if (!IsMovableListSequenceItem(item)) break;
            item.Start = item.Start.Add(delta);
        }
        SortHour(hour);
        if (showStatus)
        {
            StatusText.Text = message;
            PlaylistGrid.Items.Refresh();
            DjPlaylistGrid.Items.Refresh();
        }
    }

    (HourBlock? Hour, PlaylistItem? Item) ResolvePlaylistContextFromMenu(object sender)
    {
        if (sender is MenuItem menu)
        {
            var context = menu.Parent as ContextMenu ?? ItemsControl.ItemsControlFromItemContainer(menu) as ContextMenu;
            if (context?.PlacementTarget is DataGrid grid)
            {
                if (ReferenceEquals(grid, PlaylistGrid)) return (HoursGrid.SelectedItem as HourBlock, grid.SelectedItem as PlaylistItem);
                if (ReferenceEquals(grid, DjPlaylistGrid)) return (DjHourBox.SelectedItem as HourBlock, grid.SelectedItem as PlaylistItem);
            }
        }
        return (HoursGrid.SelectedItem as HourBlock ?? DjHourBox.SelectedItem as HourBlock,
                PlaylistGrid.SelectedItem as PlaylistItem ?? DjPlaylistGrid.SelectedItem as PlaylistItem);
    }

    void ReloadSelectedWeeklyListPosition_Click(object sender, RoutedEventArgs e)
    {
        var context = ResolvePlaylistContextFromMenu(sender);
        if (context.Hour is null || context.Item is null)
        {
            WpfMessageBox.Show("Selecteer eerst een lijstpositie in de playlist.", "Lijst opnieuw inladen", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        ReplaceListPositionInHour(context.Hour, context.Item, true);
        if (!string.IsNullOrWhiteSpace(_currentProjectPath))
        {
            try { SaveProjectToPath(_currentProjectPath, false); } catch { }
        }
    }

    void ReloadWeeklyListPositionsForHour_Click(object sender, RoutedEventArgs e)
    {
        var context = ResolvePlaylistContextFromMenu(sender);
        var hour = context.Hour;
        if (hour is null)
        {
            WpfMessageBox.Show("Selecteer eerst een uur.", "Lijsten opnieuw inladen", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var listItems = hour.Items.Where(IsReloadableListPosition).OrderBy(x => x.Start).ToList();
        if (listItems.Count == 0)
        {
            WpfMessageBox.Show("Dit uur bevat geen lijstposities.", "Lijsten opnieuw inladen", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var reloaded = 0;
        foreach (var item in listItems)
        {
            if (!hour.Items.Contains(item)) continue;
            ReplaceListPositionInHour(hour, item, false);
            reloaded++;
        }
        PlaylistGrid.Items.Refresh();
        DjPlaylistGrid.Items.Refresh();
        StatusText.Text = $"{reloaded} lijstpositie(s) opnieuw ingeladen voor {hour.HourStart:dd/MM HH}:00. Muziek, jingles en reclame zijn niet opnieuw gepland.";
        if (!string.IsNullOrWhiteSpace(_currentProjectPath))
        {
            try { SaveProjectToPath(_currentProjectPath, false); } catch { }
        }
    }

    void ReloadWeeklyListPositionsForDay_Click(object sender, RoutedEventArgs e)
    {
        var context = ResolvePlaylistContextFromMenu(sender);
        var selectedHour = context.Hour;
        if (selectedHour is null)
        {
            WpfMessageBox.Show("Selecteer eerst een uur van de playlistdag.", "Lijsten opnieuw inladen", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var day = selectedHour.HourStart.Date;
        var station = selectedHour.Station;
        var hours = _hours.Where(x => x.HourStart.Date == day && StationNamesEqual(x.Station, station)).OrderBy(x => x.HourStart).ToList();
        var reloaded = 0;
        foreach (var hour in hours)
        {
            var listItems = hour.Items.Where(IsReloadableListPosition).OrderBy(x => x.Start).ToList();
            foreach (var item in listItems)
            {
                if (!hour.Items.Contains(item)) continue;
                ReplaceListPositionInHour(hour, item, false);
                reloaded++;
            }
        }
        if (!string.IsNullOrWhiteSpace(_currentProjectPath))
        {
            try { SaveProjectToPath(_currentProjectPath, false); } catch { }
        }
        PlaylistGrid.Items.Refresh();
        DjPlaylistGrid.Items.Refresh();
        StatusText.Text = $"{reloaded} lijstpositie(s) opnieuw ingeladen voor {day:dd/MM/yyyy} ({station}). Andere playlistitems zijn niet opnieuw gepland.";
    }

    Song? ResolveHourTemplateReferencedSong(string? reference)
    {
        var value = (reference ?? "").Trim();
        if (string.IsNullOrWhiteSpace(value)) return null;

        // 1.4.66: zowel mAirList-ID's als negatieve Rotation One Local-ID's ondersteunen.
        // Oudere templates konden een kaal nummer ("123") bewaren; nieuwere gebruiken
        // "Item-ID 123". Beide vormen blijven bewust geldig.
        long parsedId;
        if (long.TryParse(value, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out parsedId))
        {
            var byRawId = _songs.FirstOrDefault(x => x.Id == parsedId);
            if (byRawId is not null) return byRawId;
        }

        var idMatch = System.Text.RegularExpressions.Regex.Match(
            value,
            @"(?:Item-ID|Item|Local-ID|SongId)\s*[:=#]?\s*(-?\d+)",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (idMatch.Success && long.TryParse(idMatch.Groups[1].Value, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out parsedId))
        {
            var byId = _songs.FirstOrDefault(x => x.Id == parsedId);
            if (byId is not null) return byId;
        }

        // Legacy/fallback: zichtbare songtekst of een opgeslagen bestandspad.
        return _songs.FirstOrDefault(x => x.Display.Equals(value, StringComparison.OrdinalIgnoreCase))
            ?? _songs.FirstOrDefault(x => x.Title.Equals(value, StringComparison.OrdinalIgnoreCase))
            ?? _songs.FirstOrDefault(x => $"{x.Artist} – {x.Title}".Equals(value, StringComparison.OrdinalIgnoreCase))
            ?? _songs.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x.FileName) && x.FileName.Equals(value, StringComparison.OrdinalIgnoreCase))
            ?? _songs.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x.LocalFileName) && x.LocalFileName.Equals(value, StringComparison.OrdinalIgnoreCase));
    }

    void AddReferencedItem(HourBlock h, HourTemplateElement element, ref DateTime cursor, string displayType)
    {
        var reference = element.Reference ?? "";
        var item = ResolveHourTemplateReferencedSong(reference);

        var start = element.TargetMinute > 0 && element.Timing.Equals("Hard", StringComparison.OrdinalIgnoreCase)
            ? h.HourStart.AddMinutes(element.TargetMinute) : cursor;
        if (item is not null)
        {
            var audioPath = ResolveSongAudioPath(item);
            h.Items.Add(new PlaylistItem
            {
                SongId = item.Id,
                Start = start,
                Type = displayType,
                Artist = item.Artist,
                Title = item.Title,
                Category = item.Category,
                Duration = item.Duration,
                Station = h.Station,
                Source = item.Id < 0 ? "Uurtemplate – Rotation One lokaal item" : "Uurtemplate – mAirList item",
                FileName = audioPath,
                Locked = element.Locked || displayType is "TOTH" or "Jingle" or "Nieuws",
                Notes = $"Specifieke itemreferentie: Item-ID {item.Id}"
            });
            cursor = start + item.Duration;
        }
        else
        {
            var title = string.IsNullOrWhiteSpace(reference) ? displayType : reference;
            if (displayType.Equals("Specifiek item", StringComparison.OrdinalIgnoreCase))
            {
                h.Items.Add(new PlaylistItem
                {
                    Start = start, Type = "FOUT", Title = $"Specifiek item: {title}", Duration = TimeSpan.Zero, Station = h.Station,
                    Source = "Uurtemplate – item niet gevonden", Locked = element.Locked, IsPlanningError = true,
                    ErrorReason = $"Referentie '{reference}' kon niet aan een mAirList- of Rotation One-item worden gekoppeld.",
                    ErrorLocation = $"Uurtemplate {h.TemplateName} • positie {element.Order}",
                    Notes = "Kies het specifieke item opnieuw. Zowel positieve mAirList-ID's als negatieve Rotation One Local-ID's worden ondersteund."
                });
            }
            else
            {
                // Commando/Wachttijd/Subplaylist en legacy imagingreferenties mogen ook
                // niet-database tekstwaarden zijn. Behoud daarvoor het bestaande gedrag.
                h.Items.Add(new PlaylistItem
                {
                    Start = start, Type = displayType, Title = title, Duration = TimeSpan.Zero, Station = h.Station,
                    Source = "Uurtemplate – tekst/legacy referentie", Locked = element.Locked,
                    Notes = "Referentie is geen gekoppeld database-item; als tekstwaarde behouden."
                });
            }
            cursor = start;
        }
    }


    static double StablePlanningFraction(long songId, DateTime date, string station, int salt)
    {
        unchecked
        {
            ulong hash = 1469598103934665603UL;
            void Mix(long value) { hash ^= (ulong)value; hash *= 1099511628211UL; }
            Mix(songId); Mix(date.Date.Ticks); Mix(salt);
            foreach (var ch in station ?? "") Mix(ch);
            return (hash % 100000UL) / 99999.0;
        }
    }

    static bool IsAdvertisingPositionItem(PlaylistItem item) =>
        item.Type.Equals("Advertising", StringComparison.OrdinalIgnoreCase)
        || item.Type.Contains("Commercial", StringComparison.OrdinalIgnoreCase)
        || item.Source.Contains("Advertising", StringComparison.OrdinalIgnoreCase)
        || item.Source.StartsWith("Advertising Pub In", StringComparison.OrdinalIgnoreCase)
        || item.Source.StartsWith("Advertising Pub Out", StringComparison.OrdinalIgnoreCase)
        || item.TemplateAdvertisingBlockNumber > 0
        || item.TrafficBlockNumber > 0 && item.Category.Equals("Advertising", StringComparison.OrdinalIgnoreCase);

    static string NextMusicPlanningContext(HourBlock hour)
    {
        var last = hour.Items.LastOrDefault(x => !x.IsPlanningError);
        if (last is not null && IsAdvertisingPositionItem(last)) return "AfterAdvertising";
        if (!hour.Items.Any(x => x.Type.Equals("Muziek", StringComparison.OrdinalIgnoreCase) && x.SongId.HasValue)) return "FirstMusic";
        return "Normal";
    }

    static bool IsHardClockAnchorItem(PlaylistItem item) =>
        item.Type.Equals("TOTH", StringComparison.OrdinalIgnoreCase)
        || item.Type.Equals("Nieuws", StringComparison.OrdinalIgnoreCase)
        || item.Type.Equals("Nieuws extern", StringComparison.OrdinalIgnoreCase)
        || item.Type.Equals("Opgenomen show", StringComparison.OrdinalIgnoreCase)
        || item.Source.Contains("Uurgrens", StringComparison.OrdinalIgnoreCase)
        || item.Notes.Contains("hard", StringComparison.OrdinalIgnoreCase)
        || item.Notes.Contains("fixed", StringComparison.OrdinalIgnoreCase);

    static bool IsImmediatelyAfterAdvertising(HourBlock hour, PlaylistItem candidate)
    {
        var index = hour.Items.IndexOf(candidate);
        if (index <= 0) return false;
        for (var i = index - 1; i >= 0; i--)
        {
            var previous = hour.Items[i];
            if (previous.IsPlanningError) continue;
            return IsAdvertisingPositionItem(previous);
        }
        return false;
    }

    bool TuneRotationIsDue(Song tune, DateTime when, string stationName, HourBlock currentHour)
    {
        if (!PassesHardRules(tune, when, stationName, currentHour)) return false;
        var station = StationSettings(stationName);
        var songProfile = tune.GetProfile(stationName);
        var target = Math.Max(15, songProfile.TargetRotationMinutes > 0 ? songProfile.TargetRotationMinutes : station.DefaultTargetRotationMinutes);
        var minimum = Math.Max(0, songProfile.MinimumRotationMinutes > 0 ? songProfile.MinimumRotationMinutes : station.DefaultMinimumRotationMinutes);

        var historyLast = tune.Occurrences
            .Where(x => x.Kind == OccurrenceKind.History && (stationName == "Alle zenders" || x.Station == stationName) && x.When < when)
            .OrderByDescending(x => x.When).Select(x => (DateTime?)x.When).FirstOrDefault();
        var plannedLast = PlannedItemsBefore(when, stationName, currentHour)
            .Where(x => x.SongId == tune.Id).OrderByDescending(x => x.Start).Select(x => (DateTime?)x.Start).FirstOrDefault();
        var last = new[] { historyLast, plannedLast }.Where(x => x.HasValue).Select(x => x!.Value).OrderByDescending(x => x).FirstOrDefault();
        var hasLast = historyLast.HasValue || plannedLast.HasValue;

        if (!hasLast)
        {
            // Geen kunstmatige 'eerste song van de dag': de eerste mogelijke inzet krijgt
            // per Tune/dag/station een andere fase tussen ongeveer 07:00 en 13:00.
            var firstGateMinutes = 7 * 60 + (int)Math.Round(StablePlanningFraction(tune.Id, when.Date, stationName, 41) * 6 * 60);
            return when.TimeOfDay.TotalMinutes >= firstGateMinutes;
        }

        var restMinutes = Math.Max(0, (when - last).TotalMinutes);
        var variation = 0.86 + StablePlanningFraction(tune.Id, last.Date, stationName, last.Hour + 97) * 0.28; // 86–114% van doelrotatie
        var dueAfter = Math.Max(minimum, target * variation);
        return restMinutes >= dueAfter;
    }

    PlaylistItem? ChooseTuneReplacementSlot(HourBlock h, Song tune, long? sourceFolderId)
    {
        var candidates = h.Items.Where(x => x.Type == "Muziek" && !x.Locked && x.SongId.HasValue && x.SongId != tune.Id)
            .Select(x => new { Item = x, Song = _songs.FirstOrDefault(s => s.Id == x.SongId!.Value) })
            .Where(x => x.Song is not null && (!sourceFolderId.HasValue || SongIsInFolder(x.Song!, sourceFolderId.Value)))
            .Select(x => x.Item).ToList();
        if (candidates.Count == 0) return null;

        var previousTune = PlannedItemsBefore(h.HourStart, h.Station, h)
            .Where(x => x.SongId == tune.Id).OrderByDescending(x => x.Start).Take(20).ToList();
        var musicSlots = h.Items.Where(x => x.Type == "Muziek" && x.SongId.HasValue).ToList();
        var preferred = (int)Math.Floor(StablePlanningFraction(tune.Id, h.HourStart.Date, h.Station, h.HourStart.Hour + 211) * candidates.Count);
        preferred = Math.Clamp(preferred, 0, Math.Max(0, candidates.Count - 1));

        return candidates.Select((item, index) =>
        {
            double score = 100;
            if (IsImmediatelyAfterAdvertising(h, item)) score -= 160;
            var musicIndex = musicSlots.IndexOf(item);
            if (musicIndex == 0) score -= 45; // niet telkens vooraan in het uur
            if (musicIndex == musicSlots.Count - 1 && musicSlots.Count > 2) score -= 12;
            if (item.PlanningPositionOrder > 0)
            {
                var sameTemplatePosition = previousTune.Count(x => x.PlanningBlockNumber == item.PlanningBlockNumber && x.PlanningPositionOrder == item.PlanningPositionOrder);
                score -= sameTemplatePosition * 55;
            }
            var sameContext = previousTune.Count(x => !string.IsNullOrWhiteSpace(item.PlanningContext) && x.PlanningContext.Equals(item.PlanningContext, StringComparison.OrdinalIgnoreCase));
            score -= sameContext * 28;
            score -= Math.Abs(index - preferred) * 3;
            score += StablePlanningFraction(tune.Id, h.HourStart.Date, h.Station, item.PlanningPositionOrder + index + 307) * 8;
            return new { Item = item, Score = score };
        }).OrderByDescending(x => x.Score).Select(x => x.Item).FirstOrDefault();
    }

    void ApplyTuneOfWeek(HourBlock h)
    {
        var profile = _tuneProfiles.FirstOrDefault(x => x.Applies(h.HourStart, h.Station));
        if (profile is null) return;
        var tune = ResolveSongReference(profile.SongReference);
        var jingle = ResolveSongReference(profile.JingleReference, preferJingle: true);
        if (tune is null || jingle is null)
        {
            AppendPlanningLog($"Tune of the Week ontbreekt in {h.HourStart:dd/MM HH}: song={(tune is null ? "niet gevonden" : "ok")}, jingle={(jingle is null ? "niet gevonden" : "ok")}\n");
            return;
        }
        if (h.Items.Any(x => x.Source.StartsWith("Tune of the Week", StringComparison.OrdinalIgnoreCase))) return;

        // Als de Tune als gewone hit al door de normale muziekrotatie gekozen werd, wordt
        // die positie behouden. Alleen de Tune-markering/jingle worden toegevoegd; er komt
        // dus nooit een tweede geforceerde Tune in hetzelfde uur.
        var alreadyPlanned = h.Items.FirstOrDefault(x => x.Type == "Muziek" && x.SongId == tune.Id);
        if (alreadyPlanned is not null)
        {
            alreadyPlanned.Source = "Tune of the Week – song";
            alreadyPlanned.Locked = profile.Locked;
            alreadyPlanned.Notes = $"Normaal door songrotatie gekozen • Bronmap: {profile.SourceFolderReference}";
            return;
        }

        var sourceFolderId = ParseFolderId(profile.SourceFolderReference);
        var replace = ChooseTuneReplacementSlot(h, tune, sourceFolderId);
        if (replace is null)
        {
            var sourceText = sourceFolderId.HasValue ? $" uit bronmap {profile.SourceFolderReference}" : "";
            AppendPlanningLog($"Geen vrije muziekpositie{sourceText} beschikbaar voor Tune of the Week in {h.HourStart:HH}:00.\n");
            return;
        }

        // Geen apart 'x plays per dag' meer: minimum- en doelrotatie van de Tune-song
        // bepalen of hij op dit moment werkelijk aan de beurt is.
        if (!TuneRotationIsDue(tune, replace.Start, h.Station, h)) return;

        var start = replace.Start;
        var originalDuration = replace.Duration;
        var delta = jingle.Duration + tune.Duration - originalDuration;
        var nextAnchor = h.Items.Where(x => x.Locked && x.Start > start && IsHardClockAnchorItem(x)).OrderBy(x => x.Start).FirstOrDefault();
        if (nextAnchor is not null && start + jingle.Duration + tune.Duration > nextAnchor.Start)
        {
            AppendPlanningLog($"Tune of the Week past niet vóór vast item om {nextAnchor.Start:HH:mm:ss}.\n");
            return;
        }

        var replacementIndex = h.Items.IndexOf(replace);
        h.Items.Remove(replace);
        foreach (var item in h.Items.Where(x => x.Start > start && (nextAnchor is null || x.Start < nextAnchor.Start)).ToList()) item.Start = item.Start.Add(delta);
        var tuneContext = string.IsNullOrWhiteSpace(replace.PlanningContext) ? "TuneOfWeek" : $"TuneOfWeek/{replace.PlanningContext}";
        var tuneJingle = new PlaylistItem
        {
            SongId = jingle.Id, Start = start, Type = "Jingle", Artist = jingle.Artist, Title = jingle.Title, Category = jingle.Category,
            Duration = jingle.Duration, Station = h.Station, Source = "Tune of the Week – jingle", Locked = profile.Locked,
            Notes = "Exclusieve Tune-jingle; gewone jingleplanning overslaan.", PlanningContext = tuneContext
        };
        var tuneItem = new PlaylistItem
        {
            SongId = tune.Id, Start = start + jingle.Duration, Type = "Muziek", Artist = tune.Artist, Title = tune.Title, Category = tune.Category,
            Duration = tune.Duration, Station = h.Station, Source = "Tune of the Week – song", Locked = profile.Locked,
            Notes = $"Bronmap: {profile.SourceFolderReference} • positie automatisch gevarieerd",
            PlanningBlockName = replace.PlanningBlockName, PlanningBlockNumber = replace.PlanningBlockNumber,
            PlanningPositionOrder = replace.PlanningPositionOrder, PlanningIncludeFolders = replace.PlanningIncludeFolders,
            PlanningContext = tuneContext
        };
        if (replacementIndex < 0 || replacementIndex > h.Items.Count)
        {
            h.Items.Add(tuneJingle); h.Items.Add(tuneItem);
        }
        else
        {
            h.Items.Insert(Math.Min(replacementIndex, h.Items.Count), tuneJingle);
            h.Items.Insert(Math.Min(replacementIndex + 1, h.Items.Count), tuneItem);
        }
        SortHour(h);
    }

    static bool IsChartSequenceItemForImaging(PlaylistItem item)
    {
        if (item.IsListItem) return true;
        var context = item.PlanningContext ?? "";
        return context.Equals("ListNumberJingle", StringComparison.OrdinalIgnoreCase)
            || context.Equals("ListPosition", StringComparison.OrdinalIgnoreCase)
            || context.Equals("DirectListSong", StringComparison.OrdinalIgnoreCase)
            || context.StartsWith("ListHook", StringComparison.OrdinalIgnoreCase)
            || item.Source.StartsWith("Hitlijst nummerjingle", StringComparison.OrdinalIgnoreCase)
            || item.Source.StartsWith("Lijstplanner", StringComparison.OrdinalIgnoreCase);
    }

    PlaylistItem? FindNumberJingleForListSong(HourBlock h, PlaylistItem song)
    {
        if (!song.ListKey.HasValue) return null;
        return h.Items
            .Where(x => !ReferenceEquals(x, song)
                        && x.PlanningContext.Equals("ListNumberJingle", StringComparison.OrdinalIgnoreCase)
                        && x.ListKey == song.ListKey
                        && (string.IsNullOrWhiteSpace(song.ListName)
                            || string.IsNullOrWhiteSpace(x.ListName)
                            || x.ListName.Equals(song.ListName, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(x => Math.Abs((song.Start - x.Start).TotalSeconds))
            .FirstOrDefault();
    }

    DateTime ImagingInsertionStartForSong(HourBlock h, PlaylistItem song)
    {
        var number = FindNumberJingleForListSong(h, song);
        return number is not null && number.Start <= song.Start ? number.Start : song.Start;
    }

    static bool CanShiftForInsertedImaging(PlaylistItem item)
        => !item.Locked || IsChartSequenceItemForImaging(item);

    void RepairListNumberJingleTimingAfterImaging(HourBlock h)
    {
        // 1.4.66: nummerjingle + hitlijsttrack is één ondeelbare groep. Vooral Tune of the Week-
        // imaging kon vroeger alleen de niet-vergrendelde nummerjingles opschuiven, terwijl de
        // vergrendelde lijsttracks bleven staan. Dan belandde "Nummer 6" na song #6. Herstel hier
        // als laatste stap de echte timing, zonder de lijsttrack zelf te verplaatsen.
        var listSongs = h.Items
            .Where(x => x.IsListItem && x.ListKey.HasValue
                        && (x.Type.Equals("Muziek", StringComparison.OrdinalIgnoreCase)
                            || x.Type.Equals("Lijstpositie", StringComparison.OrdinalIgnoreCase)))
            .OrderBy(x => x.Start)
            .ToList();

        foreach (var song in listSongs)
        {
            var number = FindNumberJingleForListSong(h, song);
            if (number is null || number.Duration <= TimeSpan.Zero) continue;

            var numberSeconds = Math.Max(0, number.Duration.TotalSeconds - number.OverlapSeconds);

            // 1.4.86: als de Tune of the Week óók een hitlijsttrack is, moet de exclusieve
            // Tune-jingle letterlijk DIRECT voor de song staan. De nummerjingle verhuist daarom
            // vóór de Tune-jingle: nummerjingle -> TOTW-jingle -> TOTW-song.
            if (song.Source.Equals("Tune of the Week – song", StringComparison.OrdinalIgnoreCase))
            {
                var tuneJingle = h.Items.FirstOrDefault(x => x.Source.Equals("Tune of the Week – jingle", StringComparison.OrdinalIgnoreCase));
                if (tuneJingle is not null && tuneJingle.Duration > TimeSpan.Zero)
                {
                    var tuneSeconds = Math.Max(0, tuneJingle.Duration.TotalSeconds - tuneJingle.OverlapSeconds);
                    tuneJingle.Start = song.Start.AddSeconds(-tuneSeconds);
                    number.Start = tuneJingle.Start.AddSeconds(-numberSeconds);
                    continue;
                }
            }

            var targetNumberStart = song.Start.AddSeconds(-numberSeconds);
            var numberEnd = number.Start.AddSeconds(numberSeconds);
            if (number.Start >= song.Start || Math.Abs((numberEnd - song.Start).TotalMilliseconds) > 150)
                number.Start = targetNumberStart;
        }
        SortHour(h);
    }

    void EnsureTuneOfWeekPair(HourBlock h)
    {
        var profile = _tuneProfiles.FirstOrDefault(x => x.Applies(h.HourStart, h.Station));
        if (profile is null) return;
        var tune = ResolveSongReference(profile.SongReference);
        var jingle = ResolveSongReference(profile.JingleReference, preferJingle: true);
        if (tune is null || jingle is null || jingle.Duration <= TimeSpan.Zero) return;

        var tuneItem = h.Items.FirstOrDefault(x => x.SongId == tune.Id);
        if (tuneItem is null) return;
        tuneItem.Source = "Tune of the Week – song";
        tuneItem.Locked = profile.Locked;
        tuneItem.Notes = $"Bronmap: {profile.SourceFolderReference} • protected pre-roll";

        var existingTuneJingle = h.Items.FirstOrDefault(x => x.Source.Equals("Tune of the Week – jingle", StringComparison.OrdinalIgnoreCase));
        if (existingTuneJingle is null)
        {
            existingTuneJingle = new PlaylistItem
            {
                SongId = jingle.Id,
                Type = "Jingle",
                Artist = jingle.Artist,
                Title = jingle.Title,
                Category = jingle.Category,
                Duration = jingle.Duration,
                Station = h.Station,
                Source = "Tune of the Week – jingle",
                Locked = profile.Locked,
                Notes = "PROTECTED PAIR: exclusieve Tune-jingle; staat direct vóór de gekoppelde Tune-song."
            };
            h.Items.Add(existingTuneJingle);
        }
        else
        {
            existingTuneJingle.SongId = jingle.Id;
            existingTuneJingle.Type = "Jingle";
            existingTuneJingle.Artist = jingle.Artist;
            existingTuneJingle.Title = jingle.Title;
            existingTuneJingle.Category = jingle.Category;
            existingTuneJingle.Duration = jingle.Duration;
            existingTuneJingle.Station = h.Station;
            existingTuneJingle.Source = "Tune of the Week – jingle";
            existingTuneJingle.Locked = profile.Locked;
            existingTuneJingle.Notes = "PROTECTED PAIR: exclusieve Tune-jingle; staat direct vóór de gekoppelde Tune-song.";
        }

        // 1.4.86: één centrale invariant bepaalt de timing. De oude code die de Tune-jingle
        // vóór een volledige hitlijstgroep plaatste is bewust verwijderd. Is de Tune een
        // hitlijsttrack, dan wordt de volgorde: nummerjingle -> TOTW-jingle -> TOTW-song.
        // Reclame/TOTH/andere vaste inhoud kan het paar alleen als geheel verschuiven.
        ProtectTuneOfWeekPair186(h);
    }

    static long? ParseFolderId(string? reference)
    {
        // Rotation One-lokale mappen hebben negatieve ID's. Die moeten net als
        // mAirList-map-ID's bruikbaar zijn in Tune/Jingle-profielen.
        var match = System.Text.RegularExpressions.Regex.Match(reference ?? "", @"(?:Map-ID|Folder|ID)\s*[:#]?\s*(-?\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return match.Success && long.TryParse(match.Groups[1].Value, out var id) ? id : null;
    }

    static bool SongIsInFolder(Song song, long folderId) =>
        (song.FolderIdsCsv ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(x => long.TryParse(x, out var id) && id == folderId);

    Song? ResolveSongReference(string reference, bool preferJingle = false)
    {
        var value = (reference ?? "").Trim();
        if (string.IsNullOrWhiteSpace(value)) return null;
        // Positieve ID = mAirList-item. Negatieve ID = lokaal in Rotation One geïmporteerd item.
        // Oudere projecten gebruikten ook voor lokale songs de tekst "Item-ID -1", dus
        // zowel Item-ID als Local-ID blijven bewust ondersteund.
        var idMatch = System.Text.RegularExpressions.Regex.Match(value, @"(?:Local-ID|Item-ID|Item|ID)\s*[:#]?\s*(-?\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (idMatch.Success && long.TryParse(idMatch.Groups[1].Value, out var id)) return _songs.FirstOrDefault(x => x.Id == id);

        var exact = _songs.FirstOrDefault(x => x.Display.Equals(value, StringComparison.OrdinalIgnoreCase)
            || x.Title.Equals(value, StringComparison.OrdinalIgnoreCase)
            || x.FileName.Equals(value, StringComparison.OrdinalIgnoreCase)
            || x.LocalFileName.Equals(value, StringComparison.OrdinalIgnoreCase));
        if (exact is not null) return exact;

        var tokens = value.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(x => !x.Equals("jingle", StringComparison.OrdinalIgnoreCase) && !x.Equals("item", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        return _songs
            .Where(x => tokens.Length > 0 && tokens.All(token => $"{x.Artist} {x.Title} {x.Display} {x.AllFolders} {x.FileName} {x.LocalFileName}".Contains(token, StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(x => preferJingle && IsLikelyTothJingle(x))
            .ThenByDescending(x => x.Active)
            .ThenBy(x => x.Title.Length)
            .FirstOrDefault();
    }

    void AddTuneProfile_Click(object sender, RoutedEventArgs e)
    {
        var p = new TuneOfWeekProfile { Station = CurrentStation, StartDate = PlanningDate.Date, EndDate = PlanningDate.Date.AddDays(6) };
        _tuneProfiles.Add(p); TuneProfilesList.SelectedItem = p;
    }
    void DeleteTuneProfile_Click(object sender, RoutedEventArgs e) { if (TuneProfilesList.SelectedItem is TuneOfWeekProfile p) _tuneProfiles.Remove(p); }
    void TuneProfilesList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (TuneProfilesList.SelectedItem is not TuneOfWeekProfile p) return;
        TuneNameEdit.Text = p.Name; TuneStationBox.ItemsSource = _stations.Select(x => x.Name).Prepend("Alle").ToList(); TuneStationBox.Text = p.Station;
        TuneStartDatePicker.SelectedDate = p.StartDate; TuneEndDatePicker.SelectedDate = p.EndDate; TuneDaysEdit.Text = p.DaysCsv; TuneEnabledCheck.IsChecked = p.Enabled; TuneLockedCheck.IsChecked = p.Locked;
        TuneSongSearchBox.Text = p.SongReference; TuneJingleSearchBox.Text = p.JingleReference;
        TuneSourceFolderBox.ItemsSource = _folders.OrderBy(x => x.FullPath).Select(x => $"Map-ID {x.Id} • {x.FullPath}").ToList(); TuneSourceFolderBox.Text = p.SourceFolderReference;
    }
    void SaveTuneProfile_Click(object sender, RoutedEventArgs e)
    {
        if (TuneProfilesList.SelectedItem is not TuneOfWeekProfile p) return;
        p.Name = TuneNameEdit.Text.Trim(); p.Station = TuneStationBox.Text.Trim(); p.StartDate = TuneStartDatePicker.SelectedDate ?? PlanningDate.Date; p.EndDate = TuneEndDatePicker.SelectedDate ?? p.StartDate.AddDays(6); p.DaysCsv = TuneDaysEdit.Text.Trim(); p.Enabled = TuneEnabledCheck.IsChecked == true; p.Locked = TuneLockedCheck.IsChecked == true; p.SongReference = TuneSongSearchBox.Text.Trim(); p.JingleReference = TuneJingleSearchBox.Text.Trim(); p.SourceFolderReference = TuneSourceFolderBox.Text.Trim(); TuneProfilesList.Items.Refresh();
    }
    List<TemplateReferenceChoice> GetTuneChoices(string query, bool jinglesOnly)
    {
        var q = (query ?? "").Trim();
        var tokens = q.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        bool Matches(Song x)
        {
            if (tokens.Length == 0) return true;
            var haystack = string.Join(" ", new[]
            {
                x.Artist, x.Title, x.Display, x.Category, x.AllFolders,
                x.FileName, x.LocalFileName, x.Genre, x.SoundCode, x.Id.ToString()
            }.Where(v => !string.IsNullOrWhiteSpace(v)));
            return tokens.All(token => haystack.Contains(token, StringComparison.OrdinalIgnoreCase));
        }

        // Voor de jinglezoeker wordt de volledige database doorzocht. Jingle-/imagingitems
        // komen bovenaan, maar een verkeerd of ontbrekend typeveld mag een geldige Tune-
        // jingle nooit meer onvindbaar maken.
        var source = _songs.Where(Matches)
            .OrderByDescending(x => jinglesOnly && IsLikelyTothJingle(x))
            .ThenByDescending(x => x.Active)
            .ThenBy(x => x.Artist)
            .ThenBy(x => x.Title);

        return source.Take(500).Select(x => new TemplateReferenceChoice
        {
            Display = $"{(IsLikelyTothJingle(x) ? "Jingle/imaging" : x.Id < 0 ? "Rotation One-song" : "mAirList database-item")} • {x.Artist} – {x.Title} • {x.AllFolders} [{(x.Id < 0 ? "Local-ID" : "ID")} {x.Id}]",
            Value = x.Id < 0 ? $"Local-ID {x.Id}" : $"Item-ID {x.Id}",
            SearchText = $"{x.Artist} {x.Title} {x.AllFolders} {x.FileName} {x.LocalFileName} {x.Id}"
        }).ToList();
    }
    void TuneSongSearchBox_TextChanged(object sender, TextChangedEventArgs e) => TuneSongResults.ItemsSource = GetTuneChoices(TuneSongSearchBox.Text, false);
    void TuneJingleSearchBox_TextChanged(object sender, TextChangedEventArgs e) => TuneJingleResults.ItemsSource = GetTuneChoices(TuneJingleSearchBox.Text, true);
    void ApplyTuneSong_Click(object sender, RoutedEventArgs e) { if (TuneSongResults.SelectedItem is TemplateReferenceChoice c) TuneSongSearchBox.Text = c.Value; }
    void ApplyTuneJingle_Click(object sender, RoutedEventArgs e) { if (TuneJingleResults.SelectedItem is TemplateReferenceChoice c) TuneJingleSearchBox.Text = c.Value; }

    void ApplyStationJinglePlanning(HourBlock h)
    {
        // Meerdere profielen mogen tegelijk actief zijn. Profielen in de nieuwe
        // "Automatisch volgens itemregels"-modus worden samengevoegd tot één laag:
        // als meerdere lagen dezelfde overgang vragen, komt er dus één gewogen-random
        // jingle uit alle database-items die op dat moment volgens hun eigen regels geldig zijn.
        var profiles = _jingleProfiles
            .Where(x => JingleProfileBelongsToHour(x, h))
            .OrderBy(x => string.IsNullOrWhiteSpace(x.ProgramOrTemplate) || x.ProgramOrTemplate.Equals("Alle", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(x => x.Name)
            .ToList();
        if (profiles.Count == 0) return;

        var ruleBased = profiles.Where(IsRuleBasedJingleProfile).ToList();
        if (ruleBased.Count > 0) ApplyRuleBasedJingleProfiles(h, ruleBased);

        foreach (var profile in profiles.Where(x => !IsRuleBasedJingleProfile(x)))
            ApplySingleJingleProfile(h, profile);

        SortHour(h);
    }

    static bool IsRuleBasedJingleProfile(JinglePlanningProfile profile) =>
        profile.SelectionMode.Equals("Automatisch volgens itemregels", StringComparison.OrdinalIgnoreCase)
        || profile.SelectionMode.Equals("Itemregels", StringComparison.OrdinalIgnoreCase);

    void ApplyRuleBasedJingleProfiles(HourBlock h, IReadOnlyList<JinglePlanningProfile> profiles)
    {
        if (h.Items.Any(x => x.Source.StartsWith("Rule-based jingleplanning", StringComparison.OrdinalIgnoreCase))) return;

        var songs = h.Items.Where(x => x.Type == "Muziek" && x.SongId.HasValue).OrderBy(x => x.Start).ToList();
        if (songs.Count < 2) return;

        // Unie van alle gewenste overgangsposities. Voorbeeld: twee actieve profielen die
        // allebei 'na elke song' vragen leveren niet twee jingles op dezelfde overgang op.
        var wantedIndexes = new SortedSet<int>();
        foreach (var profile in profiles)
        {
            var every = Math.Clamp(profile.EveryNSongs, 1, 20);
            for (var index = every; index < songs.Count; index += every) wantedIndexes.Add(index);
        }

        var inserted = 0;
        foreach (var index in wantedIndexes)
        {
            PlaylistItem? nextSong = null;
            for (var probe = index; probe < songs.Count; probe++)
            {
                var candidate = songs[probe];
                if (candidate.Source.StartsWith("Tune of the Week", StringComparison.OrdinalIgnoreCase)) continue;
                if (!CanPlaceOrdinaryJingleBefore(h, candidate)) continue;
                nextSong = candidate;
                break;
            }
            if (nextSong is null) continue;

            var jingle = ResolveRuleBasedJingle(nextSong.Start, h, profiles);
            if (jingle is null || jingle.Duration <= TimeSpan.Zero) continue;

            // 1.4.66: bij een hitlijsttrack hoort een bestaande nummerjingle bij dezelfde groep.
            // Gewone imaging wordt vóór de nummerjingle geplaatst en de volledige lijstgroep
            // schuift samen op, ook wanneer de lijsttrack zelf locked is.
            var start = ImagingInsertionStartForSong(h, nextSong);
            var nextAnchor = h.Items
                .Where(x => x.Locked && !IsChartSequenceItemForImaging(x) && x.Start > start)
                .OrderBy(x => x.Start)
                .FirstOrDefault();
            if (nextAnchor is not null && start + jingle.Duration > nextAnchor.Start) continue;

            foreach (var item in h.Items.Where(x => CanShiftForInsertedImaging(x) && x.Start >= start && (nextAnchor is null || x.Start < nextAnchor.Start)).ToList())
                item.Start = item.Start.Add(jingle.Duration);

            h.Items.Add(new PlaylistItem
            {
                SongId = jingle.Id, Start = start,
                Type = jingle.ItemType.Equals("Promo", StringComparison.OrdinalIgnoreCase) ? "Promo" : "Jingle",
                Artist = jingle.Artist, Title = jingle.Title, Category = jingle.Category, Duration = jingle.Duration,
                Station = h.Station, Source = $"Rule-based jingleplanning • {jingle.ItemType}",
                Locked = profiles.Any(x => x.Locked),
                Notes = $"Itemregels • {jingle.PlanningRuleSummary}"
            });
            inserted++;
        }

        if (inserted > 0)
            AppendPlanningLog($"Rule-based jingleplanning: {inserted} item(s) ingevoegd in {h.HourStart:HH}:00 uit {profiles.Count} actieve laag/lagen.\n");
    }

    Song? ResolveRuleBasedJingle(DateTime when, HourBlock h, IReadOnlyList<JinglePlanningProfile> profiles)
    {
        var profileRest = profiles.Count == 0 ? 0 : profiles.Max(x => Math.Max(0, x.MinimumRestMinutes));
        var candidates = _songs.Where(x => x.Active
                && IsJinglePlannerItemType(x.ItemType)
                && x.IsAllowedByItemPlanning(when, h.Station, h.TemplateName, h.MusicTemplateName)
                && JingleItemRulesAllow(x, when, h, profileRest))
            .ToList();
        return SelectWeightedJingleCandidate(candidates);
    }

    static bool IsJinglePlannerItemType(string? type) => type is not null &&
        (type.Equals("Jingle", StringComparison.OrdinalIgnoreCase)
         || type.Equals("Sweeper", StringComparison.OrdinalIgnoreCase)
         || type.Equals("Promo", StringComparison.OrdinalIgnoreCase)
         || type.Equals("Imaging", StringComparison.OrdinalIgnoreCase));

    bool JingleItemRulesAllow(Song song, DateTime when, HourBlock h, int profileMinimumRest)
    {
        var rest = Math.Max(profileMinimumRest, Math.Max(0, song.PlanningMinimumRestMinutes));
        if (rest > 0)
        {
            var last = PlannedItemsBefore(when, h.Station, h).Where(x => x.SongId == song.Id).OrderByDescending(x => x.Start).FirstOrDefault();
            if (last is not null && (when - last.Start).TotalMinutes < rest) return false;
            var history = song.Occurrences.Where(x => x.Kind == OccurrenceKind.History && (x.Station == h.Station || string.IsNullOrWhiteSpace(x.Station)) && x.When < when).OrderByDescending(x => x.When).FirstOrDefault();
            if (history is not null && (when - history.When).TotalMinutes < rest) return false;
        }
        if (song.PlanningMaxPerHour > 0)
        {
            var hourStart = h.HourStart;
            var count = h.Items.Count(x => x.SongId == song.Id && x.Start >= hourStart && x.Start < hourStart.AddHours(1));
            if (count >= song.PlanningMaxPerHour) return false;
        }
        return true;
    }

    static Song? SelectWeightedJingleCandidate(IReadOnlyList<Song> candidates)
    {
        if (candidates.Count == 0) return null;
        var weighted = candidates.Select(x => new
        {
            Song = x,
            Weight = Math.Max(1.0, Math.Clamp(x.PlanningWeight, 0, 1000)) * (0.60 + Math.Clamp(x.Priority, 0, 100) / 100.0)
        }).ToList();
        var total = weighted.Sum(x => x.Weight);
        var pick = Random.Shared.NextDouble() * total;
        foreach (var row in weighted)
        {
            pick -= row.Weight;
            if (pick <= 0) return row.Song;
        }
        return weighted[^1].Song;
    }

    void ApplySingleJingleProfile(HourBlock h, JinglePlanningProfile profile)
    {
        // Replan/repair mag een reeds geplande laag niet nogmaals dupliceren.
        var profileToken = $"JingleProfileId={profile.Id:N}";
        if (h.Items.Any(x => x.Source.StartsWith("Station jingleplanning", StringComparison.OrdinalIgnoreCase)
                             && x.Notes.Contains(profileToken, StringComparison.OrdinalIgnoreCase)))
            return;

        var every = Math.Clamp(profile.EveryNSongs, 1, 20);
        var songs = h.Items.Where(x => x.Type == "Muziek" && x.SongId.HasValue).OrderBy(x => x.Start).ToList();
        if (songs.Count < every + 1) return;

        var inserted = 0;
        for (var index = every; index < songs.Count; index += every)
        {
            // Wanneer twee lagen op dezelfde overgang uitkomen, mag de tweede laag
            // doorschuiven naar de eerstvolgende geldige song in plaats van volledig te verdwijnen.
            PlaylistItem? nextSong = null;
            for (var probe = index; probe < songs.Count; probe++)
            {
                var candidate = songs[probe];
                if (candidate.Source.StartsWith("Tune of the Week", StringComparison.OrdinalIgnoreCase)) continue;
                if (!CanPlaceOrdinaryJingleBefore(h, candidate)) continue;
                nextSong = candidate;
                break;
            }
            if (nextSong is null) continue;

            var jingle = ResolveJingleForProfile(profile, nextSong.Start, h);
            if (jingle is null || jingle.Duration <= TimeSpan.Zero) continue;
            // 1.4.66: bij een hitlijsttrack hoort een bestaande nummerjingle bij dezelfde groep.
            // Gewone imaging wordt vóór de nummerjingle geplaatst en de volledige lijstgroep
            // schuift samen op, ook wanneer de lijsttrack zelf locked is.
            var start = ImagingInsertionStartForSong(h, nextSong);
            var nextAnchor = h.Items
                .Where(x => x.Locked && !IsChartSequenceItemForImaging(x) && x.Start > start)
                .OrderBy(x => x.Start)
                .FirstOrDefault();
            if (nextAnchor is not null && start + jingle.Duration > nextAnchor.Start) continue;

            foreach (var item in h.Items.Where(x => CanShiftForInsertedImaging(x) && x.Start >= start && (nextAnchor is null || x.Start < nextAnchor.Start)).ToList())
                item.Start = item.Start.Add(jingle.Duration);

            h.Items.Add(new PlaylistItem
            {
                SongId = jingle.Id,
                Start = start,
                Type = "Jingle",
                Artist = jingle.Artist,
                Title = jingle.Title,
                Category = jingle.Category,
                Duration = jingle.Duration,
                Station = h.Station,
                Source = $"Station jingleplanning • {profile.Name}",
                Locked = profile.Locked,
                Notes = $"{profile.Name} • {profileToken}"
            });
            inserted++;
        }

        if (inserted > 0)
            AppendPlanningLog($"Jinglelaag '{profile.Name}' ({(string.IsNullOrWhiteSpace(profile.ProgramOrTemplate) ? "Alle" : profile.ProgramOrTemplate)}): {inserted} jingle(s) ingevoegd in {h.HourStart:HH}:00.\n");
    }

    bool CanPlaceOrdinaryJingleBefore(HourBlock h, PlaylistItem nextSong)
    {
        // Tune of the Week-imaging wordt door de Tune-engine zelf geplaatst en is de enige
        // jingle die direct na een reclameblok mag staan.
        if (nextSong.Source.StartsWith("Tune of the Week", StringComparison.OrdinalIgnoreCase)) return false;

        var previous = h.Items
            .Where(x => !ReferenceEquals(x, nextSong) && x.Start <= nextSong.Start)
            .OrderBy(x => x.Start)
            .ThenBy(x => h.Items.IndexOf(x))
            .LastOrDefault();

        if (previous is null) return true;
        if (previous.Type is "Jingle" or "TOTH" or "Promo") return false;
        if (previous.Type.Equals("Advertising", StringComparison.OrdinalIgnoreCase)) return false;
        if (previous.Source.StartsWith("Advertising Pub Out", StringComparison.OrdinalIgnoreCase)) return false;
        return true;
    }

    Song? ResolveJingleForProfile(JinglePlanningProfile profile, DateTime when, HourBlock h)
    {
        if (profile.SelectionMode.Equals("Willekeurig uit map", StringComparison.OrdinalIgnoreCase))
        {
            var folderId = ParseFolderId(profile.Reference);
            if (!folderId.HasValue) return null;

            // Kies meteen uit jingles die hun minimumrust gehaald hebben. In oudere
            // versies werd eerst altijd dezelfde beste kandidaat gekozen en pas daarna
            // afgekeurd. Daardoor bleef vooral tussen song 1 en song 2 vaak een gat,
            // terwijl er in dezelfde map nog andere beschikbare jingles stonden.
            var folderCandidates = _songs
                .Where(x => x.Active && SongIsInFolder(x, folderId.Value) && IsLikelyTothJingle(x))
                .Where(x => x.IsAllowedByItemPlanning(when, h.Station, h.TemplateName, h.MusicTemplateName))
                .Where(x => JingleHasRest(x.Id, when, Math.Max(profile.MinimumRestMinutes, x.PlanningMinimumRestMinutes), h.Station))
                .Where(x => x.PlanningMaxPerHour <= 0 || h.Items.Count(i => i.SongId == x.Id) < x.PlanningMaxPerHour)
                .ToList();

            return folderCandidates.Count == 0 ? null : SelectWeightedJingleCandidate(folderCandidates);
        }

        var references = (profile.References ?? new List<string>())
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Concat(string.IsNullOrWhiteSpace(profile.Reference) ? Array.Empty<string>() : new[] { profile.Reference })
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var candidates = references
            .Select(x => ResolveSongReference(x))
            .Where(x => x is not null)
            .Cast<Song>()
            .Where(x => x.Active && x.IsAllowedByItemPlanning(when, h.Station, h.TemplateName, h.MusicTemplateName))
            .Where(x => JingleHasRest(x.Id, when, Math.Max(profile.MinimumRestMinutes, x.PlanningMinimumRestMinutes), h.Station))
            .Where(x => x.PlanningMaxPerHour <= 0 || h.Items.Count(i => i.SongId == x.Id) < x.PlanningMaxPerHour)
            .ToList();
        return candidates.Count == 0 ? null : SelectWeightedJingleCandidate(candidates);
    }

    bool JingleHasRest(long songId, DateTime when, int minimumRestMinutes, string? station)
    {
        if (minimumRestMinutes <= 0) return true;
        var lastSame = _hours
            .Where(hour => string.IsNullOrWhiteSpace(station) || StationNamesEqual(hour.Station, station))
            .SelectMany(hour => hour.Items)
            .Where(item => item.SongId == songId && item.Start < when)
            .OrderByDescending(item => item.Start)
            .FirstOrDefault();
        return lastSame is null || (when - lastSame.Start).TotalMinutes >= minimumRestMinutes;
    }

    void AddJingleProfile_Click(object sender, RoutedEventArgs e)
    {
        if (IsGlobalStationName(CurrentStation))
        {
            MessageBox.Show("Kies bovenaan eerst het station waarvoor je de jingleplanning wilt maken. Nieuwe jingleprofielen zijn stationgebonden.", "Jingleplanning", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var profile = new JinglePlanningProfile { Station = CurrentStation };
        _jingleProfiles.Add(profile);
        _jingleProfilesStationView?.Refresh();
        JingleProfilesList.SelectedItem = profile;
        UpdateJingleStationContextUi();
    }
    void DeleteJingleProfile_Click(object sender, RoutedEventArgs e)
    {
        if (JingleProfilesList.SelectedItem is JinglePlanningProfile profile) _jingleProfiles.Remove(profile);
    }
    void JingleProfilesList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (JingleProfilesList.SelectedItem is not JinglePlanningProfile p) return;
        JingleNameEdit.Text = p.Name;
        var jingleStations = _stations.Select(x => x.Name).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList();
        if (IsGlobalStationName(p.Station)) jingleStations.Insert(0, "Alle"); // alleen voor bestaande legacy-profielen
        JingleStationBox.ItemsSource = jingleStations;
        var stationMatch = jingleStations.FirstOrDefault(x => StationNamesEqual(x, p.Station));
        JingleStationBox.SelectedItem = stationMatch ?? jingleStations.FirstOrDefault(x => StationNamesEqual(x, CurrentStation));
        var jingleChoiceStation = IsGlobalStationName(p.Station) ? CurrentStation : p.Station;
        var programChoices = new[] { "Alle" }.Concat(ResolveHourTemplatesForStation(jingleChoiceStation).Select(x => x.Name)).Concat(ResolveMusicBlocksForStation(jingleChoiceStation).Select(x => x.Name)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        JingleProgramBox.ItemsSource = programChoices; JingleProgramBox.Text = string.IsNullOrWhiteSpace(p.ProgramOrTemplate) ? "Alle" : p.ProgramOrTemplate;
        JingleDaysEdit.Text = p.DaysCsv; JingleStartHourEdit.Text = p.StartHour.ToString(); JingleEndHourEdit.Text = p.EndHour.ToString();
        JingleEveryEdit.Text = p.EveryNSongs.ToString(); JingleRestEdit.Text = p.MinimumRestMinutes.ToString(); JingleModeBox.Text = p.SelectionMode;
        JingleEnabledCheck.IsChecked = p.Enabled; JingleLockedCheck.IsChecked = p.Locked; JingleReferenceSearchBox.Text = p.Reference;
        _jingleSelectedChoices.Clear();
        foreach (var reference in (p.References ?? new List<string>()).Concat(string.IsNullOrWhiteSpace(p.Reference) ? Array.Empty<string>() : new[] { p.Reference }).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var song = ResolveSongReference(reference);
            _jingleSelectedChoices.Add(new TemplateReferenceChoice { Value = reference, Type = "Jingle", Display = song is null ? reference : $"Jingle • {song.Artist} – {song.Title} [ID {song.Id}]" });
        }
        JingleSelectedReferencesList.ItemsSource = _jingleSelectedChoices;
        if (p.SelectionMode.Equals("Willekeurig uit map", StringComparison.OrdinalIgnoreCase)) SelectJingleFolderFromReference(p.Reference);
        ApplyJingleFolderFilter();
        UpdateJingleStationContextUi();
    }
    bool CommitJingleProfileEditor(JinglePlanningProfile p, bool showFeedback)
    {
        var selectedStation = (JingleStationBox.SelectedItem?.ToString() ?? JingleStationBox.Text).Trim();
        if (string.IsNullOrWhiteSpace(selectedStation))
        {
            if (!IsGlobalStationName(CurrentStation)) selectedStation = CurrentStation;
            else
            {
                if (showFeedback)
                    MessageBox.Show("Kies een station voor dit jingleprofiel.", "Jingleplanning", MessageBoxButton.OK, MessageBoxImage.Information);
                return false;
            }
        }

        // Nieuwe/gewijzigde profielen mogen niet meer ongemerkt globaal worden.
        if (IsGlobalStationName(selectedStation) && !IsGlobalStationName(CurrentStation))
            selectedStation = CurrentStation;

        p.Name = JingleNameEdit.Text.Trim();
        p.Station = selectedStation;
        p.ProgramOrTemplate = string.IsNullOrWhiteSpace(JingleProgramBox.Text) ? "Alle" : JingleProgramBox.Text.Trim();
        p.DaysCsv = JingleDaysEdit.Text.Trim();
        p.StartHour = int.TryParse(JingleStartHourEdit.Text, out var sh) ? Math.Clamp(sh, 0, 23) : 0;
        p.EndHour = int.TryParse(JingleEndHourEdit.Text, out var eh) ? Math.Clamp(eh, 0, 24) : 24;
        p.EveryNSongs = int.TryParse(JingleEveryEdit.Text, out var n) ? Math.Clamp(n, 1, 20) : 2;
        p.MinimumRestMinutes = int.TryParse(JingleRestEdit.Text, out var rest) ? Math.Clamp(rest, 0, 1440) : 45;
        p.SelectionMode = (JingleModeBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? JingleModeBox.Text;
        p.Reference = JingleReferenceSearchBox.Text.Trim();
        p.References = _jingleSelectedChoices.Select(x => x.Value)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (p.SelectionMode.Equals("Specifieke jingle", StringComparison.OrdinalIgnoreCase)
            && p.References.Count == 0 && !string.IsNullOrWhiteSpace(p.Reference))
            p.References.Add(p.Reference);
        p.Enabled = JingleEnabledCheck.IsChecked == true;
        p.Locked = JingleLockedCheck.IsChecked == true;

        if (showFeedback)
        {
            _jingleProfilesStationView?.Refresh();
            JingleProfilesList.Items.Refresh();
            JingleHelpText.Text = $"Opgeslagen voor station {p.Station}: {p.Name} – laag {p.ProgramOrTemplate}, {p.References.Count} jingle(s), {p.StartHour:00}:00–{p.EndHour:00}:00, elke {p.EveryNSongs} songs.";
            UpdateJingleStationContextUi();
        }
        return true;
    }

    void SaveJingleProfile_Click(object sender, RoutedEventArgs e)
    {
        if (JingleProfilesList.SelectedItem is not JinglePlanningProfile p) return;
        CommitJingleProfileEditor(p, true);
    }

    void BindJingleProfileToCurrentStation_Click(object sender, RoutedEventArgs e)
    {
        if (IsGlobalStationName(CurrentStation))
        {
            MessageBox.Show("Kies bovenaan eerst één concreet station.", "Jingleplanning", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var stations = _stations.Select(x => x.Name).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList();
        JingleStationBox.ItemsSource = stations;
        JingleStationBox.SelectedItem = stations.FirstOrDefault(x => StationNamesEqual(x, CurrentStation));
        if (JingleProfilesList.SelectedItem is JinglePlanningProfile profile)
        {
            profile.Station = CurrentStation;
            _jingleProfilesStationView?.Refresh();
        }
        UpdateJingleProgramChoicesForStation(CurrentStation);
        UpdateJingleStationContextUi();
        JingleHelpText.Text = $"Dit profiel is gekoppeld aan station {CurrentStation}. Klik Daypartprofiel opslaan of Alles opslaan om dit blijvend in het project te bewaren.";
    }

    void JingleStationBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded) return;
        var station = JingleStationBox.SelectedItem?.ToString() ?? JingleStationBox.Text;
        UpdateJingleProgramChoicesForStation(IsGlobalStationName(station) ? CurrentStation : station);
        UpdateJingleStationContextUi();
    }

    void UpdateJingleProgramChoicesForStation(string? station)
    {
        station = string.IsNullOrWhiteSpace(station) || IsGlobalStationName(station) ? CurrentStation : station.Trim();
        if (string.IsNullOrWhiteSpace(station)) return;
        var current = string.IsNullOrWhiteSpace(JingleProgramBox.Text) ? "Alle" : JingleProgramBox.Text.Trim();
        var choices = new[] { "Alle" }
            .Concat(ResolveHourTemplatesForStation(station).Select(x => x.Name))
            .Concat(ResolveMusicBlocksForStation(station).Select(x => x.Name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        JingleProgramBox.ItemsSource = choices;
        JingleProgramBox.Text = choices.Contains(current, StringComparer.OrdinalIgnoreCase) ? current : "Alle";
    }

    void UpdateJingleStationContextUi()
    {
        if (JingleProfilesStationText is null || JingleStationContextText is null) return;
        var active = CurrentStation;
        if (IsGlobalStationName(active))
            JingleProfilesStationText.Text = "Actieve context: Alle zenders • kies bovenaan één station om een nieuw stationgebonden profiel te maken.";
        else
            JingleProfilesStationText.Text = $"Actief station: {active} • hier zie je de profielen die voor {active} gelden.";

        var profileStation = JingleProfilesList?.SelectedItem is JinglePlanningProfile selected
            ? selected.Station
            : (JingleStationBox?.SelectedItem?.ToString() ?? JingleStationBox?.Text ?? "");
        if (IsGlobalStationName(profileStation))
            JingleStationContextText.Text = "LET OP: dit is een bestaand globaal profiel (Alle stations). Gebruik ‘Koppel aan actief station’ als het alleen voor de huidige zender moet gelden.";
        else if (!string.IsNullOrWhiteSpace(profileStation))
            JingleStationContextText.Text = $"Stationkoppeling: {profileStation} • deze jingleplanning wordt alleen toegepast wanneer {profileStation} wordt gepland.";
        else
            JingleStationContextText.Text = "Stationkoppeling: kies een station. Een jingleprofiel hoort bij één station.";
    }
    void JingleModeBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded) RefreshJingleReferenceResults();
    }
    void JingleReferenceSearchBox_TextChanged(object sender, TextChangedEventArgs e) => RefreshJingleReferenceResults();
    void RefreshJingleReferenceResults()
    {
        var query = JingleReferenceSearchBox.Text.Trim();
        var mode = (JingleModeBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? JingleModeBox.Text;
        if (mode.Equals("Automatisch volgens itemregels", StringComparison.OrdinalIgnoreCase) || mode.Equals("Itemregels", StringComparison.OrdinalIgnoreCase))
        {
            var preview = _songs.Where(x => x.Active && IsJinglePlannerItemType(x.ItemType)
                    && (string.IsNullOrWhiteSpace(query) || x.Artist.Contains(query, StringComparison.OrdinalIgnoreCase) || x.Title.Contains(query, StringComparison.OrdinalIgnoreCase) || x.AllFolders.Contains(query, StringComparison.OrdinalIgnoreCase)))
                .Take(250).Select(x => new TemplateReferenceChoice { Type = x.ItemType, Display = $"{x.ItemType} • {x.Artist} – {x.Title} • {x.PlanningRuleSummary}", Value = x.Id < 0 ? $"Local-ID {x.Id}" : $"Item-ID {x.Id}", SearchText = $"{x.Artist} {x.Title} {x.AllFolders} {x.Id}" }).ToList();
            JingleReferenceResults.ItemsSource = preview;
            JingleHelpText.Text = $"Rule-based modus: {preview.Count} database-items in de preview. De planner kiest automatisch alleen items waarvan station, dagen, uurvensters, programma, geldigheidsdatum, rust en max/uur kloppen.";
        }
        else if (mode.Equals("Willekeurig uit map", StringComparison.OrdinalIgnoreCase))
        {
            JingleReferenceResults.ItemsSource = _folders.Where(x => string.IsNullOrWhiteSpace(query) || x.FullPath.Contains(query, StringComparison.OrdinalIgnoreCase) || x.Id.ToString() == query)
                .Take(250).Select(x => new TemplateReferenceChoice { Type = "Folder", Display = $"Imagingmap • {x.FullPath} [Map-ID {x.Id}]", Value = $"Map-ID {x.Id} • {x.FullPath}", SearchText = $"{x.FullPath} {x.Id}" }).ToList();
        }
        else JingleReferenceResults.ItemsSource = GetTothJingleChoices(query);
    }
    void ApplyJingleReference_Click(object sender, RoutedEventArgs e)
    {
        var modeNow = (JingleModeBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? JingleModeBox.Text;
        if (modeNow.Equals("Automatisch volgens itemregels", StringComparison.OrdinalIgnoreCase) || modeNow.Equals("Itemregels", StringComparison.OrdinalIgnoreCase))
        {
            _jingleSelectedChoices.Clear(); JingleReferenceSearchBox.Text = "";
            JingleHelpText.Text = "Geen handmatige selectie nodig: de Jingle Planner gebruikt alle geldige Jingle/Sweeper/Promo/Imaging-items uit de database en respecteert hun itemregels.";
            return;
        }
        var selected = JingleReferenceResults.SelectedItems.Cast<TemplateReferenceChoice>().ToList();
        if (selected.Count == 0 && JingleReferenceResults.SelectedItem is TemplateReferenceChoice one) selected.Add(one);
        if (selected.Count == 0) { JingleHelpText.Text = "Selecteer eerst één of meerdere jingles of een imagingmap."; return; }
        var mode = (JingleModeBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? JingleModeBox.Text;
        if (mode.Equals("Willekeurig uit map", StringComparison.OrdinalIgnoreCase))
        {
            var choice = selected[0]; JingleReferenceSearchBox.Text = choice.Value;
            _jingleSelectedChoices.Clear();
            JingleHelpText.Text = $"Map gekozen: {choice.Display}";
            return;
        }
        foreach (var choice in selected)
            if (!_jingleSelectedChoices.Any(x => string.Equals(x.Value, choice.Value, StringComparison.OrdinalIgnoreCase))) _jingleSelectedChoices.Add(choice);
        JingleSelectedReferencesList.ItemsSource = _jingleSelectedChoices;
        JingleHelpText.Text = $"{selected.Count} toegevoegd; totaal {_jingleSelectedChoices.Count} jingles in dit daypart.";
    }
    void AddSelectedJingleFoldersToDaypart_Click(object sender, RoutedEventArgs e)
    {
        var folders = JingleReferenceResults.SelectedItems.Cast<TemplateReferenceChoice>().Where(x => x.Type.Equals("Folder", StringComparison.OrdinalIgnoreCase) || x.Value.Contains("Map-ID", StringComparison.OrdinalIgnoreCase)).ToList();
        if (folders.Count == 0 && JingleReferenceResults.SelectedItem is TemplateReferenceChoice single) folders.Add(single);
        if (folders.Count == 0) { JingleHelpText.Text = "Kies eerst één of meerdere imagingmappen in de resultatenlijst."; return; }

        var added = 0;
        foreach (var folderChoice in folders)
        {
            var match = System.Text.RegularExpressions.Regex.Match(folderChoice.Value, @"Map-ID\s*(\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            var folderId = match.Success ? match.Groups[1].Value : "";
            var folderPath = folderChoice.Display.Replace("Imagingmap • ", "", StringComparison.OrdinalIgnoreCase).Split("[Map-ID", StringSplitOptions.TrimEntries)[0].Trim();
            var songs = _songs.Where(s => IsLikelyTothJingle(s) && ((!string.IsNullOrWhiteSpace(folderId) && s.FolderIdsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Contains(folderId, StringComparer.OrdinalIgnoreCase)) || (!string.IsNullOrWhiteSpace(folderPath) && s.AllFolders.Contains(folderPath, StringComparison.OrdinalIgnoreCase))));
            foreach (var song in songs)
            {
                var choice = new TemplateReferenceChoice { Type = "Jingle", Value = $"Item-ID {song.Id}", Display = $"Jingle • {song.Artist} – {song.Title} • {song.AllFolders} [ID {song.Id}]", SearchText = $"{song.Artist} {song.Title} {song.AllFolders} {song.Id}" };
                if (_jingleSelectedChoices.Any(x => x.Value.Equals(choice.Value, StringComparison.OrdinalIgnoreCase))) continue;
                _jingleSelectedChoices.Add(choice); added++;
            }
        }
        JingleModeBox.SelectedIndex = 1;
        JingleSelectedReferencesList.ItemsSource = null;
        JingleSelectedReferencesList.ItemsSource = _jingleSelectedChoices;
        JingleHelpText.Text = $"{added} jingles uit {folders.Count} map(pen) toegevoegd; totaal {_jingleSelectedChoices.Count} in dit daypart.";
    }

    void RemoveSelectedJingleReferences_Click(object sender, RoutedEventArgs e)
    {
        foreach (var choice in JingleSelectedReferencesList.SelectedItems.Cast<TemplateReferenceChoice>().ToList()) _jingleSelectedChoices.Remove(choice);
        JingleHelpText.Text = $"Nog {_jingleSelectedChoices.Count} geselecteerde jingles.";
    }
    void ClearSelectedJingleReferences_Click(object sender, RoutedEventArgs e)
    {
        _jingleSelectedChoices.Clear();
        JingleHelpText.Text = "Jingleselectie leeggemaakt.";
    }

    void ExecuteTothProfiles(HourBlock h, ref DateTime cursor, DateTime? slotStart = null)
    {
        var applicable = _tothProfiles.Where(x => x.Applies(h.HourStart, h.Station, h.TemplateName)).OrderByDescending(x => x.IsLastMinute).ToList();
        if (applicable.Any(x => x.IsLastMinute && x.OverrideNormal)) applicable = applicable.Where(x => x.IsLastMinute).ToList();
        foreach (var profile in applicable)
        {
            if (h.Items.Any(x => x.Source.StartsWith("TOTH", StringComparison.OrdinalIgnoreCase) && x.Notes.Contains(profile.Id.ToString(), StringComparison.OrdinalIgnoreCase))) continue;
            // Een profiel dat via een expliciet TOTH-slot wordt uitgevoerd mag nooit terug
            // vóór dat slot springen. Een positieve offset blijft toegestaan; een negatieve
            // offset wordt bij een slot op nul begrensd. Zonder slot blijft het bestaande
            // uurprofielgedrag behouden.
            var baseStart = slotStart ?? h.HourStart;
            var effectiveOffset = slotStart.HasValue ? Math.Max(0, profile.OffsetSeconds) : profile.OffsetSeconds;
            var start = baseStart.AddSeconds(effectiveOffset);
            if (slotStart.HasValue && start < cursor) start = cursor;
            cursor = start;
            if (profile.ItemType.Equals("Willekeurige map", StringComparison.OrdinalIgnoreCase))
            {
                var idMatch = System.Text.RegularExpressions.Regex.Match(profile.Reference ?? "", @"(?:ID|Map-ID|Folder)\s*[:#]?\s*(\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                var folderId = idMatch.Success ? idMatch.Groups[1].Value : "";
                var candidates = _songs.Where(x => x.Active && (
                    (!string.IsNullOrWhiteSpace(folderId) && x.FolderIdsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Contains(folderId, StringComparer.OrdinalIgnoreCase)) ||
                    x.AllFolders.Contains(profile.Reference ?? "", StringComparison.OrdinalIgnoreCase))).ToList();
                var song = candidates.Count == 0 ? null : SelectBestCandidate(candidates, cursor, h.Station, h);
                if (song is not null)
                {
                    h.Items.Add(new PlaylistItem { SongId=song.Id, Start=start, Type="TOTH", Artist=song.Artist, Title=song.Title, Category=song.Category, Duration=song.Duration, Station=h.Station, Source="TOTH – willekeurige map", Locked=profile.Locked, Notes=profile.Id.ToString() });
                    cursor=start+song.Duration;
                }
                continue;
            }
            var element = new HourTemplateElement { Type = profile.ItemType, Reference = profile.Reference, TargetMinute = 0, Timing = "Hard", Locked = profile.Locked };
            AddReferencedItem(h, element, ref cursor, "TOTH");
            var added = h.Items.OrderByDescending(x => x.Start).FirstOrDefault(x => x.Type == "TOTH");
            if (added is not null) added.Notes = profile.Id.ToString();
        }
    }

    void AddTothProfile_Click(object sender, RoutedEventArgs e)
    {
        var p = new TothProfile { Station = CurrentStation, ProgramOrTemplate = "Alle", ItemType = "Jingle" };
        _tothProfiles.Add(p); TothProfilesList.SelectedItem = p;
    }
    void AddLastMinuteToth_Click(object sender, RoutedEventArgs e)
    {
        var p = new TothProfile { Name = "Last-minute TOTH", Station = CurrentStation, ProgramOrTemplate = "Alle", ItemType = "Jingle", IsLastMinute = true, OverrideNormal = true, EffectiveDate = PlanningDate.Date, StartHour = 0, EndHour = 24 };
        _tothProfiles.Add(p); TothProfilesList.SelectedItem = p;
    }

    void InsertTothNow_Click(object sender, RoutedEventArgs e)
    {
        if (TothProfilesList.SelectedItem is not TothProfile p || HoursGrid.SelectedItem is not HourBlock h) { TothHelpText.Text = "Selecteer een TOTH-profiel en een uur in Playlists."; return; }
        SaveTothProfile_Click(sender, e);
        var cursor = h.HourStart.AddSeconds(p.OffsetSeconds);
        var element = new HourTemplateElement { Type = p.ItemType, Reference = p.Reference, Timing = "Hard", Locked = true };
        AddReferencedItem(h, element, ref cursor, "TOTH");
        SortHour(h); PlaylistGrid.Items.Refresh(); TothHelpText.Text = $"TOTH direct toegevoegd aan {h.HourText}.";
    }
    void DeleteTothProfile_Click(object sender, RoutedEventArgs e) { if (TothProfilesList.SelectedItem is TothProfile p) _tothProfiles.Remove(p); }
    void TothProfilesList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (TothProfilesList.SelectedItem is not TothProfile p) return;
        TothNameEdit.Text=p.Name; TothStationBox.ItemsSource=_stations.Select(x=>x.Name).Prepend("Alle").ToList(); TothStationBox.Text=p.Station;
        TothProgramBox.ItemsSource=new[] { "Alle" }; TothProgramBox.Text=string.IsNullOrWhiteSpace(p.ProgramOrTemplate) ? "Alle" : p.ProgramOrTemplate;
        TothDaysEdit.Text=p.DaysCsv; TothExactHoursEdit.Text=p.ExactHoursCsv; TothStartHourEdit.Text=p.StartHour.ToString(); TothEndHourEdit.Text=p.EndHour.ToString(); TothOffsetEdit.Text=p.OffsetSeconds.ToString(); TothStartDatePicker.SelectedDate=p.EffectiveDate; TothEndDatePicker.SelectedDate=p.EndDate;
        TothTypeBox.Text=p.ItemType; TothEnabledCheck.IsChecked=p.Enabled; TothLockedCheck.IsChecked=p.Locked; TothLastMinuteCheck.IsChecked=p.IsLastMinute; TothOverrideCheck.IsChecked=p.OverrideNormal; TothReferenceSearchBox.Text=p.Reference;
    }
    void SaveTothProfile_Click(object sender, RoutedEventArgs e)
    {
        if (TothProfilesList.SelectedItem is not TothProfile p) return;
        p.Name=TothNameEdit.Text.Trim(); p.Station=TothStationBox.Text.Trim(); p.ProgramOrTemplate=TothProgramBox.Text.Trim(); p.DaysCsv=TothDaysEdit.Text.Trim();
        p.ExactHoursCsv=TothExactHoursEdit.Text.Trim(); p.StartHour=int.TryParse(TothStartHourEdit.Text,out var sh)?Math.Clamp(sh,0,23):0; p.EndHour=int.TryParse(TothEndHourEdit.Text,out var eh)?Math.Clamp(eh,0,24):24;
        p.OffsetSeconds=int.TryParse(TothOffsetEdit.Text,out var os)?os:0; p.ItemType=(TothTypeBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? TothTypeBox.Text;
        p.Reference=TothReferenceSearchBox.Text.Trim(); p.Enabled=TothEnabledCheck.IsChecked==true; p.Locked=TothLockedCheck.IsChecked==true; p.IsLastMinute=TothLastMinuteCheck.IsChecked==true; p.OverrideNormal=TothOverrideCheck.IsChecked==true; p.EffectiveDate=TothStartDatePicker.SelectedDate ?? (p.IsLastMinute ? PlanningDate.Date : null); p.EndDate=TothEndDatePicker.SelectedDate; TothProfilesList.Items.Refresh();
    }
    bool IsLikelyTothJingle(Song song)
    {
        if (song.ItemType is "Jingle" or "Sweeper" or "Promo" or "Imaging") return true;
        var text = $"{song.Category} {song.AllFolders} {song.Artist} {song.Title}";
        var keywords = new[] { "jingle", "imaging", "toth", "top of the hour", "sweeper", "liner", "opener", "station id", "station-id" };
        return keywords.Any(k => text.Contains(k, StringComparison.OrdinalIgnoreCase));
    }

    List<TemplateReferenceChoice> GetTothJingleChoices(string query)
    {
        var q = (query ?? "").Trim();
        var likely = _songs.Where(IsLikelyTothJingle);
        if (!likely.Any()) likely = _songs.Where(s => !string.IsNullOrWhiteSpace(s.FileName));
        return likely
            .Where(s => string.IsNullOrWhiteSpace(q) || s.Display.Contains(q, StringComparison.OrdinalIgnoreCase) || s.AllFolders.Contains(q, StringComparison.OrdinalIgnoreCase) || s.Id.ToString().Contains(q, StringComparison.OrdinalIgnoreCase))
            .OrderBy(s => s.Artist).ThenBy(s => s.Title)
            .Take(500)
            .Select(s => new TemplateReferenceChoice
            {
                Type = "Jingle",
                Value = $"Item-ID {s.Id}",
                Display = $"Jingle • {s.Artist} – {s.Title} • {s.AllFolders} [ID {s.Id}]",
                SearchText = $"{s.Artist} {s.Title} {s.AllFolders} {s.Id}"
            }).ToList();
    }

    void TothReferenceSearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        TothReferenceResults.ItemsSource = GetTothJingleChoices(TothReferenceSearchBox.Text);
    }
    void ApplyTothReference_Click(object sender, RoutedEventArgs e)
    {
        if (TothReferenceResults.SelectedItem is not TemplateReferenceChoice c)
        {
            TothHelpText.Text = "Selecteer eerst een jingle uit de resultatenlijst.";
            return;
        }
        TothReferenceSearchBox.Text = c.Value;
        TothTypeBox.SelectedIndex = 0;
        SaveTothProfile_Click(sender,e);
        TothHelpText.Text = $"Gekozen TOTH-jingle: {c.Display}";
    }

    void MixHourBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (MixHourBox.SelectedItem is not HourBlock h) return;
        if (!_openingMixSelection)
        {
            _mixSelectionScope = false;
            _mixScopeItems.Clear();
            MixPlaylistGrid.ItemsSource = h.Items;
        }
        foreach (var item in GetMixItems(h)) ApplyImportedMixMetadata(item);
        ApplyCueDrivenMixLayout(h);
        MixTimelineSummary.Text = _mixSelectionScope
            ? $"{h.HourText} • selectie: {_mixScopeItems.Count} items • {h.TemplateName}"
            : $"{h.HourText} • {h.Items.Count} items • {h.TemplateName}";
        _mixTransitionIndex = 0;
        DrawMixTimeline();
        _ = EnsureHourWaveformsAsync(h);
    }

    IReadOnlyList<PlaylistItem> GetMixItems(HourBlock h)
    {
        var source = _mixSelectionScope && _mixScopeItems.Count > 0
            ? _mixScopeItems.ToList()
            : h.Items.ToList();
        return BuildMixDisplayOrder(source);
    }

    static IReadOnlyList<PlaylistItem> BuildMixDisplayOrder(IEnumerable<PlaylistItem> source)
    {
        // Een sweeper wordt hoorbaar pas na de start van de nieuwe song afgespeeld,
        // maar blijft in de editor logisch tussen de oude en de nieuwe song staan.
        // Sorteer daarom primaire items chronologisch en plaats iedere sweeper vlak
        // vóór de songintro waarbinnen zijn startpunt valt.
        var all = source.ToList();
        var primaries = all.Where(x => !(x.IsSweeper || x.Type == "Sweeper")).OrderBy(x => x.Start).ToList();
        var sweepers = all.Where(x => x.IsSweeper || x.Type == "Sweeper").OrderBy(x => x.Start).ToList();
        var result = new List<PlaylistItem>(all.Count);
        var assigned = new HashSet<PlaylistItem>();

        foreach (var primary in primaries)
        {
            var primaryEnd = primary.Start + primary.Duration;
            var attached = sweepers
                .Where(sw => !assigned.Contains(sw) && sw.Start >= primary.Start && sw.Start < primaryEnd)
                .OrderBy(sw => sw.Start)
                .ToList();
            result.AddRange(attached);
            foreach (var sw in attached) assigned.Add(sw);
            result.Add(primary);
        }

        // Losse imaging zonder geldige bed-song blijft op zijn echte tijd staan.
        foreach (var item in all.Where(x => !result.Contains(x)).OrderBy(x => x.Start))
            result.Add(item);
        return result;
    }

    double MixMediaDurationSeconds(PlaylistItem item, Song? song = null)
    {
        song ??= SongFor(item);
        var seconds = Math.Max(0.01, Math.Max(item.Duration.TotalSeconds, song?.Duration.TotalSeconds ?? 0));
        if (song is not null && song.CueMarkers.Count > 0)
        {
            // mAirList marker positions can be a little longer than the duration stored in
            // items.duration (encoder delay/padding or rounded database durations). Never
            // hide valid end markers merely because the playlist duration is rounded down.
            var lastMarker = song.CueMarkers.Max(x => Math.Max(0, x.Seconds));
            seconds = Math.Max(seconds, lastMarker + 0.001);
        }
        return seconds;
    }

    (double CueIn, double CueOut, double PlayDuration) GetEffectiveCueRange(PlaylistItem item, Song? song = null)
    {
        song ??= SongFor(item);
        var rawDuration = MixMediaDurationSeconds(item, song);
        var cueIn = song?.CueMarkers.FirstOrDefault(x => CanonicalMixMarkerName(x.Name) == "Cue In")?.Seconds ?? 0;
        var cueOut = song?.CueMarkers.FirstOrDefault(x => CanonicalMixMarkerName(x.Name) == "Cue Out")?.Seconds ?? rawDuration;
        cueIn = Math.Clamp(cueIn, 0, Math.Max(0, rawDuration - 0.01));
        cueOut = Math.Clamp(cueOut, cueIn + 0.01, rawDuration);
        return (cueIn, cueOut, Math.Max(0.01, cueOut - cueIn));
    }

    double EffectiveStartNextTimelineOffset(PlaylistItem item, Song? song)
    {
        var absolute = EffectiveStartNextSeconds(item, song);
        var range = GetEffectiveCueRange(item, song);
        return Math.Clamp(absolute - range.CueIn, 0, range.PlayDuration);
    }

    void ApplyImportedMixMetadata(PlaylistItem item)
    {
        var song = SongFor(item);
        if (song is null) return;
        var startNext = song.CueMarkers.FirstOrDefault(x => CanonicalMixMarkerName(x.Name) == "Start Next");
        var fadeIn = song.CueMarkers.FirstOrDefault(x => CanonicalMixMarkerName(x.Name) == "Fade In");
        var fadeOut = song.CueMarkers.FirstOrDefault(x => CanonicalMixMarkerName(x.Name) == "Fade Out");
        var cueOut = song.CueMarkers.FirstOrDefault(x => CanonicalMixMarkerName(x.Name) == "Cue Out");
        if (startNext is not null && item.StartNextOffsetSeconds <= 0)
        {
            var cueIn = song.CueMarkers.FirstOrDefault(x => CanonicalMixMarkerName(x.Name) == "Cue In")?.Seconds ?? 0;
            // PlaylistItem bewaart Start Next altijd relatief ten opzichte van Cue In.
            item.StartNextOffsetSeconds = Math.Max(0, startNext.Seconds - cueIn);
        }
        if (fadeIn is not null && item.FadeInSeconds <= 0) item.FadeInSeconds = Math.Max(0, fadeIn.Seconds);
        var mediaDuration = MixMediaDurationSeconds(item, song);
        var effectiveEnd = cueOut is not null && cueOut.Seconds > 0 ? Math.Min(mediaDuration, cueOut.Seconds) : mediaDuration;
        if (fadeOut is not null && item.FadeOutSeconds <= 0 && effectiveEnd > fadeOut.Seconds)
            item.FadeOutSeconds = Math.Max(0, effectiveEnd - fadeOut.Seconds);
    }

    void ApplyCueDrivenMixLayout(HourBlock hour)
    {
        var ordered = GetMixItems(hour).OrderBy(x => x.Start).ToList();
        if (ordered.Count < 2) return;
        for (var i = 0; i < ordered.Count - 1; i++)
        {
            var current = ordered[i];
            var next = ordered[i + 1];
            if (next.Locked) continue;
            ApplyImportedMixMetadata(current);
            var song = SongFor(current);
            var startNext = EffectiveStartNextTimelineOffset(current, song);
            if (startNext <= 0) continue;
            var cueRange = GetEffectiveCueRange(current, song);
            var sequential = current.Start.AddSeconds(cueRange.PlayDuration);
            var desired = current.Start.AddSeconds(startNext);
            // Preserve deliberate manual edits, but replace the normal dry/sequential layout
            // by the imported mAirList Start Next point automatically.
            if (Math.Abs((next.Start - sequential).TotalSeconds) <= 2.0 || next.OverlapSeconds <= 0.001)
                next.Start = desired;
        }
        RecalculateMixRelations(hour);
    }

    void MixPlaylistGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var selected = MixPlaylistGrid.SelectedItems.Cast<PlaylistItem>().OrderBy(x => x.Start).ToList();
        _mixSelectedItem = selected.FirstOrDefault();
        if (selected.Count >= 2)
        {
            _mixItemA = selected[0]; _mixItemB = selected[1];
        }
        else if (_mixSelectedItem is not null && MixHourBox.SelectedItem is HourBlock h)
        {
            var ordered = GetMixItems(h).ToList();
            var index = ordered.IndexOf(_mixSelectedItem);
            _mixItemA = _mixSelectedItem;
            _mixItemB = index >= 0 && index + 1 < ordered.Count ? ordered[index + 1] : null;
        }
        else { _mixItemA = _mixItemB = null; }
        LoadMixEditorValues();
        LoadMixMarkers();
        DrawMixTimeline();
        _ = EnsureMixWaveformAsync(_mixItemA);
        _ = EnsureMixWaveformAsync(_mixItemB);
    }

    void LoadMixEditorValues()
    {
        if (_mixItemA is null)
        {
            MixTitleText.Text = "Multitrack Mix Editor";
            return;
        }
        MixTitleText.Text = _mixItemB is null ? DisplayMixItem(_mixItemA) : $"{DisplayMixItem(_mixItemA)}  →  {DisplayMixItem(_mixItemB)}";
        MixFadeOutAEdit.Text = _mixItemA.FadeOutSeconds.ToString("0.###");
        MixStartNextEdit.Text = _mixItemA.StartNextOffsetSeconds.ToString("0.###");
        MixGainAEdit.Text = _mixItemA.GainDb.ToString("0.###");
        MixMuteACheck.IsChecked = _mixItemA.Muted; MixSoloACheck.IsChecked = _mixItemA.Solo;
        if (_mixItemB is not null)
        {
            MixFadeInBEdit.Text = _mixItemB.FadeInSeconds.ToString("0.###");
            MixOverlapEdit.Text = _mixItemB.OverlapSeconds.ToString("0.###");
            MixGainBEdit.Text = _mixItemB.GainDb.ToString("0.###");
            MixMuteBCheck.IsChecked = _mixItemB.Muted; MixSoloBCheck.IsChecked = _mixItemB.Solo;
            MixCurveBox.Text = string.IsNullOrWhiteSpace(_mixItemB.TransitionCurve) ? "Lineair" : _mixItemB.TransitionCurve;
        }
    }

    static string DisplayMixItem(PlaylistItem item) => string.IsNullOrWhiteSpace(item.Artist) ? item.Title : $"{item.Artist} – {item.Title}";

    static string CanonicalMixMarkerName(string? raw)
    {
        var key = new string((raw ?? "").Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
        if (key is "cuein" or "ptcuein" or "cur") return "Cue In";
        if (key is "fadein" or "ptfadein" or "fai") return "Fade In";
        if (key is "startnext" or "startnextauto" or "ptstartnext" or "next" or "mixpoint" or "startnextposition" or "stn" or "sta") return "Start Next";
        if (key is "fadeout" or "ptfadeout" or "fac" or "fao") return "Fade Out";
        if (key is "fadeend" or "ptfadeend") return "Fade End";
        if (key is "cueout" or "ptcueout" or "cuu") return "Cue Out";
        if (key.StartsWith("ramp1") || key.StartsWith("intro1")) return "Ramp 1 / Intro 1";
        if (key.StartsWith("ramp2") || key.StartsWith("intro2")) return "Ramp 2 / Intro 2";
        if (key.StartsWith("ramp3") || key.StartsWith("intro3")) return "Ramp 3 / Intro 3";
        if (key is "hookin" or "pthookin") return "Hook In";
        if (key is "hookfade" or "pthookfade") return "Hook Fade";
        if (key is "hookout" or "pthookout") return "Hook Out";
        if (key is "outro" or "ptoutro") return "Outro";
        return raw?.Trim() ?? "";
    }

    void LoadMixMarkers()
    {
        _mixMarkers.Clear();
        if (_mixSelectedItem?.SongId is not long id) return;
        var song = _songs.FirstOrDefault(x => x.Id == id);
        if (song is null) return;
        foreach (var m in song.CueMarkers.OrderBy(x => x.Seconds))
        {
            var canonical = CanonicalMixMarkerName(m.Name);
            _mixMarkers.Add(new MixMarkerRow { Name = string.IsNullOrWhiteSpace(canonical) ? m.Name : canonical, Seconds = m.Seconds, Source = m.Source });
        }
    }

    void MixImportSongMarkers_Click(object sender, RoutedEventArgs e) { LoadMixMarkers(); DrawMixTimeline(); MixStatusText.Text = "Cue- en mixpunten opnieuw uit mAirList/song geladen."; }

    void MixSetMarkerAtCursor_Click(object sender, RoutedEventArgs e)
    {
        if (MixMarkersGrid.SelectedItem is not MixMarkerRow marker || _mixSelectedItem is null) return;
        var itemOffset = Math.Max(0, (_mixSelectedItem.Start - GetMixHourStart()).TotalSeconds);
        marker.Seconds = Math.Max(0, _mixCursorSeconds - itemOffset);
        SaveMarkerToSong(marker);
        MixMarkersGrid.Items.Refresh(); DrawMixTimeline();
    }

    void MixClearMarker_Click(object sender, RoutedEventArgs e)
    {
        if (MixMarkersGrid.SelectedItem is not MixMarkerRow marker) return;
        marker.Seconds = 0; SaveMarkerToSong(marker); MixMarkersGrid.Items.Refresh(); DrawMixTimeline();
    }

    void MixMarkersGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (MixMarkersGrid.SelectedItem is not MixMarkerRow marker) return;
        MixMarkerTypeBox.Text = marker.Name;
        MixMarkerTimeEdit.Text = TimeSpan.FromSeconds(Math.Max(0, marker.Seconds)).ToString(@"mm\:ss\.fff");
    }

    void MixAddMarkerAtCursor_Click(object sender, RoutedEventArgs e)
    {
        if (_mixSelectedItem is null || SongFor(_mixSelectedItem) is not Song song) { MixStatusText.Text = "Selecteer eerst een song in de mixeditor."; return; }
        var name = string.IsNullOrWhiteSpace(MixMarkerTypeBox.Text) ? "Cue In" : MixMarkerTypeBox.Text.Trim();
        var itemOffset = Math.Max(0, (_mixSelectedItem.Start - GetMixHourStart()).TotalSeconds);
        var seconds = Math.Clamp(_mixCursorSeconds - itemOffset, 0, Math.Max(0, _mixSelectedItem.Duration.TotalSeconds));
        var existing = song.CueMarkers.FirstOrDefault(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (existing is null) song.CueMarkers.Add(new CueMarker { Name = name, Seconds = seconds, Source = "Mix Workbench" });
        else { existing.Seconds = seconds; existing.Source = "Mix Workbench"; }
        SyncMixItemOverrideFromMarker(name, seconds);
        QueueMmdSync(song);
        LoadMixMarkers();
        MixMarkersGrid.SelectedItem = _mixMarkers.FirstOrDefault(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        DrawMixTimeline(); MixStatusText.Text = $"{name} ingesteld op {TimeSpan.FromSeconds(seconds).ToString(@"mm\:ss\.fff")}.";
    }

    void MixApplyMarkerTime_Click(object sender, RoutedEventArgs e)
    {
        if (MixMarkersGrid.SelectedItem is not MixMarkerRow marker || _mixSelectedItem is null) { MixStatusText.Text = "Selecteer eerst een marker en een song."; return; }
        if (!TryParseMixTime(MixMarkerTimeEdit.Text, out var seconds)) { MixStatusText.Text = "Gebruik seconden of een tijd zoals 00:12.345."; return; }
        marker.Seconds = Math.Clamp(seconds, 0, Math.Max(0, _mixSelectedItem.Duration.TotalSeconds));
        SaveMarkerToSong(marker); MixMarkersGrid.Items.Refresh(); DrawMixTimeline();
        MixStatusText.Text = $"{marker.Name} gewijzigd naar {marker.TimeText}.";
    }

    void MixDeleteMarker_Click(object sender, RoutedEventArgs e)
    {
        if (MixMarkersGrid.SelectedItem is not MixMarkerRow marker || _mixSelectedItem is null || SongFor(_mixSelectedItem) is not Song song) return;
        var found = song.CueMarkers.FirstOrDefault(x => x.Name.Equals(marker.Name, StringComparison.OrdinalIgnoreCase));
        if (found is not null) song.CueMarkers.Remove(found);
        var canonical = CanonicalMixMarkerName(marker.Name);
        if (canonical == "Start Next") _mixSelectedItem.StartNextOffsetSeconds = 0;
        if (canonical == "Fade Out") _mixSelectedItem.FadeOutSeconds = 0;
        if (canonical == "Fade In") _mixSelectedItem.FadeInSeconds = 0;
        QueueMmdSync(song);
        LoadMixMarkers(); DrawMixTimeline(); MixStatusText.Text = $"Marker {marker.Name} verwijderd.";
    }

    void MixPreviousMarker_Click(object sender, RoutedEventArgs e) => JumpMixMarker(-1);
    void MixNextMarker_Click(object sender, RoutedEventArgs e) => JumpMixMarker(1);
    void JumpMixMarker(int direction)
    {
        if (_mixSelectedItem is null || _mixMarkers.Count == 0) return;
        var ordered = _mixMarkers.OrderBy(x => x.Seconds).ToList();
        var itemOffset = Math.Max(0, (_mixSelectedItem.Start - GetMixHourStart()).TotalSeconds);
        var relative = Math.Max(0, _mixCursorSeconds - itemOffset);
        MixMarkerRow target;
        if (direction > 0) target = ordered.FirstOrDefault(x => x.Seconds > relative + 0.001) ?? ordered[0];
        else target = ordered.LastOrDefault(x => x.Seconds < relative - 0.001) ?? ordered[^1];
        _mixCursorSeconds = itemOffset + target.Seconds; MixMarkersGrid.SelectedItem = target; UpdateMixCursorVisual(true);
        MixStatusText.Text = $"Cursor naar {target.Name} ({target.TimeText}).";
    }

    static bool TryParseMixTime(string? text, out double seconds)
    {
        seconds = 0; if (string.IsNullOrWhiteSpace(text)) return false;
        if (double.TryParse(text.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out seconds)) return true;
        if (TimeSpan.TryParse(text, out var ts)) { seconds = ts.TotalSeconds; return true; }
        return false;
    }

    void SaveMarkerToSong(MixMarkerRow row)
    {
        if (_mixSelectedItem?.SongId is not long id) return;
        var song = _songs.FirstOrDefault(x => x.Id == id); if (song is null) return;
        var marker = song.CueMarkers.FirstOrDefault(x => x.Name.Equals(row.Name, StringComparison.OrdinalIgnoreCase));
        if (marker is null) song.CueMarkers.Add(new CueMarker { Name = row.Name, Seconds = row.Seconds, Source = "Mix Editor" });
        else { marker.Seconds = row.Seconds; marker.Source = "Mix Editor"; }
        QueueMmdSync(song);
        SyncMixItemOverrideFromMarker(row.Name, row.Seconds);
    }

    void SyncMixItemOverrideFromMarker(string markerName, double markerSeconds)
    {
        if (_mixSelectedItem is null) return;
        var canonical = CanonicalMixMarkerName(markerName);
        var song = SongFor(_mixSelectedItem);
        var range = GetEffectiveCueRange(_mixSelectedItem, song);
        if (canonical == "Start Next")
            _mixSelectedItem.StartNextOffsetSeconds = Math.Max(0, markerSeconds - range.CueIn);
        else if (canonical == "Fade Out")
            _mixSelectedItem.FadeOutSeconds = Math.Max(0, range.CueOut - markerSeconds);
        else if (canonical == "Fade In")
            _mixSelectedItem.FadeInSeconds = Math.Max(0, markerSeconds - range.CueIn);
    }

    void ApplyMixTransition_Click(object sender, RoutedEventArgs e)
    {
        if (_mixItemA is null || _mixItemB is null) { MixStatusText.Text = "Selecteer twee opeenvolgende items."; return; }
        PushMixUndo();
        _mixItemA.FadeOutSeconds = ParseDouble(MixFadeOutAEdit.Text);
        _mixItemA.StartNextOffsetSeconds = ParseDouble(MixStartNextEdit.Text);
        _mixItemA.GainDb = ParseSignedDouble(MixGainAEdit.Text);
        _mixItemA.Muted = MixMuteACheck.IsChecked == true; _mixItemA.Solo = MixSoloACheck.IsChecked == true;
        _mixItemB.FadeInSeconds = ParseDouble(MixFadeInBEdit.Text);
        _mixItemB.OverlapSeconds = ParseDouble(MixOverlapEdit.Text);
        _mixItemB.GainDb = ParseSignedDouble(MixGainBEdit.Text);
        _mixItemB.Muted = MixMuteBCheck.IsChecked == true; _mixItemB.Solo = MixSoloBCheck.IsChecked == true;
        _mixItemB.TransitionCurve = (MixCurveBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? MixCurveBox.Text;
        var requestedOverlap = Math.Max(0, _mixItemB.OverlapSeconds);
        if (_mixItemA.Type is "Jingle" or "TOTH" or "Promo" && _mixItemB.SongId.HasValue)
        {
            var nextSong = SongFor(_mixItemB);
            var vocal = FirstVocalSeconds(nextSong);
            var vocalMargin186 = VocalProtectionMargin186(nextSong, _mixItemB.Start, _mixItemB.Station, MixHourBox.SelectedItem as HourBlock);
            var vocalLimit186 = Math.Max(0, vocal - vocalMargin186);
            if (vocalLimit186 > 0 && _mixItemA.Duration.TotalSeconds > vocalLimit186)
            {
                requestedOverlap = Math.Min(requestedOverlap, vocalLimit186);
                _mixItemB.OverlapSeconds = requestedOverlap;
                MixOverlapEdit.Text = requestedOverlap.ToString("0.###");
                MixStatusText.Text = $"Vocal protection: overlap begrensd tot {vocalLimit186:0.###} s (eerste vocal {vocal:0.###} s, marge {vocalMargin186:0.###} s).";
            }
        }
        _mixItemB.Start = _mixItemA.Start + _mixItemA.Duration - TimeSpan.FromSeconds(requestedOverlap);
        RecalculateFollowingMixItems(_mixItemB);
        MixStatusText.Text = "Overgang, gain, curve en timing toegepast.";
        RefreshMixViews();
    }

    static double ParseDouble(string value) => double.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) || double.TryParse(value, out v) ? Math.Max(0, v) : 0;
    static double ParseSignedDouble(string value) => double.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) || double.TryParse(value, out v) ? Math.Clamp(v, -60, 24) : 0;

    void RecalculateFollowingMixItems(PlaylistItem changed)
    {
        if (MixHourBox.SelectedItem is not HourBlock h) return;
        var ordered = h.Items.OrderBy(x => x.Start).ToList();
        var idx = ordered.IndexOf(changed);
        for (var i = Math.Max(1, idx + 1); i < ordered.Count; i++)
        {
            var previous = ordered[i - 1]; var current = ordered[i];
            if (current.Locked) continue;
            current.Start = previous.Start + previous.Duration - TimeSpan.FromSeconds(Math.Max(0, current.OverlapSeconds));
        }
    }

    void MixAutoSuggest_Click(object sender, RoutedEventArgs e)
    {
        if (_mixItemA is null || _mixItemB is null) return;
        var a = SongFor(_mixItemA); var b = SongFor(_mixItemB);
        var aStartNext = MarkerSeconds(a, "Start Next", Math.Max(0, _mixItemA.Duration.TotalSeconds - 3));
        var aFadeOut = MarkerSeconds(a, "Fade Out", Math.Max(0, _mixItemA.Duration.TotalSeconds - 2));
        var bFadeIn = MarkerSeconds(b, "Fade In", 0);
        var overlap = Math.Clamp(_mixItemA.Duration.TotalSeconds - Math.Min(aStartNext, aFadeOut), 0.5, 8);
        MixOverlapEdit.Text = overlap.ToString("0.###"); MixFadeOutAEdit.Text = Math.Max(1, overlap).ToString("0.###"); MixFadeInBEdit.Text = Math.Max(0.3, Math.Min(2, overlap / 2)).ToString("0.###"); MixStartNextEdit.Text = Math.Max(0, _mixItemA.Duration.TotalSeconds - aStartNext).ToString("0.###");
        MixStatusText.Text = $"Automixvoorstel op basis van Start Next/Fade Out/Fade In ({bFadeIn:0.###} s).";
    }

    static double MarkerSeconds(Song? song, string name, double fallback) => song?.CueMarkers.FirstOrDefault(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase))?.Seconds ?? fallback;
    static double FirstVocalSeconds(Song? song)
    {
        if (song is null) return 0;
        var marker = song.CueMarkers.FirstOrDefault(x => x.Name.Contains("Ramp", StringComparison.OrdinalIgnoreCase) || x.Name.Contains("Intro", StringComparison.OrdinalIgnoreCase) || x.Name.Contains("Vocal", StringComparison.OrdinalIgnoreCase));
        return marker?.Seconds ?? 0;
    }
    Song? SongFor(PlaylistItem? item) => item?.SongId is long id ? _songs.FirstOrDefault(x => x.Id == id) : null;

    void SaveMixAsTransition_Click(object sender, RoutedEventArgs e)
    {
        if (_mixItemA is null || _mixItemB is null) return;
        var name = $"{_mixItemA.Category} → {_mixItemB.Category}";
        var template = _templates.FirstOrDefault(x => x.Kind == TemplateKind.Transition && x.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (template is null) { template = new TemplateDefinition { Name = name, Kind = TemplateKind.Transition, SourceTable = "Versuz Mix Editor" }; _templates.Add(template); }
        template.Description = $"Overlap={_mixItemB.OverlapSeconds:0.###}; FadeOut={_mixItemA.FadeOutSeconds:0.###}; FadeIn={_mixItemB.FadeInSeconds:0.###}; Curve={_mixItemB.TransitionCurve}";
        MixStatusText.Text = $"Overgangsprofiel '{name}' opgeslagen."; RefreshTemplateChoices();
    }

    void MixPreviousTransition_Click(object sender, RoutedEventArgs e) => SelectMixTransition(-1);
    void MixNextTransition_Click(object sender, RoutedEventArgs e) => SelectMixTransition(1);
    void SelectMixTransition(int direction)
    {
        if (MixHourBox.SelectedItem is not HourBlock h || h.Items.Count < 2) return;
        var ordered = h.Items.OrderBy(x => x.Start).ToList();
        _mixTransitionIndex = Math.Clamp(_mixTransitionIndex + direction, 0, ordered.Count - 2);
        MixPlaylistGrid.SelectedItems.Clear(); MixPlaylistGrid.SelectedItems.Add(ordered[_mixTransitionIndex]); MixPlaylistGrid.SelectedItems.Add(ordered[_mixTransitionIndex + 1]); MixPlaylistGrid.ScrollIntoView(ordered[_mixTransitionIndex]);
    }

    void MixInsertJingle_Click(object sender, RoutedEventArgs e)
    {
        if (MixHourBox.SelectedItem is not HourBlock h) return;
        var reference = _templateReferenceChoices.FirstOrDefault(x => x.Type.Contains("Jingle", StringComparison.OrdinalIgnoreCase)) ?? _templateReferenceChoices.FirstOrDefault(x => x.Display.Contains("jingle", StringComparison.OrdinalIgnoreCase));
        if (reference is null) { MixStatusText.Text = "Geen jingle gevonden. Importeer of zoek eerst een jingle in de database."; return; }
        var selected = MixPlaylistGrid.SelectedItem as PlaylistItem;
        var start = selected?.Start ?? h.HourStart;
        var jingle = new PlaylistItem { Start = start, Type = "Jingle", Title = reference.Display, Category = "Imaging", Duration = TimeSpan.FromSeconds(5), Station = h.Station, Source = "Mix Editor" };
        PushMixUndo(); h.Items.Add(jingle); SortHour(h); RefreshMixViews(); MixStatusText.Text = "Jingle ingevoegd. Selecteer de omliggende items om hem af te mixen.";
    }

    void MixZoomIn_Click(object sender, RoutedEventArgs e) => SetMixTimelineZoom(Math.Min(160, _mixPixelsPerSecond * 1.5));
    void MixZoomOut_Click(object sender, RoutedEventArgs e) => SetMixTimelineZoom(Math.Max(1.5, _mixPixelsPerSecond / 1.5));
    void SetMixTimelineZoom(double newPixelsPerSecond)
    {
        var viewport = Math.Max(1, MixTimelineScroller.ViewportWidth);
        var anchorViewportX = Math.Clamp(50 + _mixCursorSeconds * _mixPixelsPerSecond - MixTimelineScroller.HorizontalOffset, 80, viewport - 80);
        _mixPixelsPerSecond = Math.Clamp(newPixelsPerSecond, 1.5, 160);
        DrawMixTimeline();
        var target = Math.Max(0, 50 + _mixCursorSeconds * _mixPixelsPerSecond - anchorViewportX);
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(() => MixTimelineScroller.ScrollToHorizontalOffset(target)));
        MixStatusText.Text = $"Zoom {_mixPixelsPerSecond:0.#} px/s – cursor blijft in beeld.";
    }
    void MixZoomAll_Click(object sender, RoutedEventArgs e)
    {
        if (MixHourBox.SelectedItem is HourBlock h && h.Items.Count > 0)
        {
            var span = Math.Max(60, (h.Items.Max(x => x.Start + x.Duration) - h.HourStart).TotalSeconds);
            _mixPixelsPerSecond = Math.Max(1.5, (Math.Max(700, MixTimelineScroller.ActualWidth) - 60) / span);
        }
        DrawMixTimeline();
    }

    void MixTimelineCanvas_SizeChanged(object sender, SizeChangedEventArgs e) => DrawMixTimeline();
    void MixTimelineCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left && e.ClickCount >= 2)
        {
            SetMixCursorFromPoint(e.GetPosition(MixTimelineCanvas), true);
            MixStatusText.Text = $"Cursor geplaatst op {TimeSpan.FromSeconds(Math.Max(0, _mixCursorSeconds)).ToString(@"mm\:ss\.fff")}.";
            e.Handled = true;
            return;
        }
        // Een gewone klik op de lege tijdlijn verplaatst de cursor niet meer.
        // Daardoor blijft klik + slepen exclusief beschikbaar voor songs, jingles
        // en cuepunten. De transportcursor wordt alleen via dubbelklik geplaatst.
    }

    void StartMixCursorAnimation(double startSeconds, double durationSeconds)
    {
        if (_mixCursorVisual is null || durationSeconds <= 0) return;
        var transform = _mixCursorVisual.RenderTransform as TranslateTransform;
        if (transform is null)
        {
            transform = new TranslateTransform();
            _mixCursorVisual.RenderTransform = transform;
        }

        transform.BeginAnimation(TranslateTransform.XProperty, null);
        var pixelsPerSecond = Math.Max(0.1, _mixPixelsPerSecond);
        var startX = 50 + Math.Max(0, startSeconds) * pixelsPerSecond;
        _mixCursorAnimationEndSeconds = Math.Max(startSeconds, startSeconds + durationSeconds);
        var endX = 50 + _mixCursorAnimationEndSeconds * pixelsPerSecond;
        transform.X = startX;

        var animation = new DoubleAnimation(startX, endX, TimeSpan.FromSeconds(durationSeconds))
        {
            FillBehavior = FillBehavior.HoldEnd,
            AccelerationRatio = 0,
            DecelerationRatio = 0
        };
        animation.Freeze();
        _mixCursorAnimationActive = true;
        transform.BeginAnimation(TranslateTransform.XProperty, animation, HandoffBehavior.SnapshotAndReplace);
    }

    void StopMixCursorAnimation()
    {
        if (_mixCursorVisual?.RenderTransform is TranslateTransform transform)
        {
            transform.BeginAnimation(TranslateTransform.XProperty, null);
            transform.X = 50 + Math.Max(0, _mixCursorSeconds) * Math.Max(0.1, _mixPixelsPerSecond);
        }
        _mixCursorAnimationActive = false;
    }

    void UpdateMixPlaybackCursor()
    {
        if (!_mixPreviewActive || _mixPreviewItem is null || MixHourBox.SelectedItem is not HourBlock h) return;
        var itemOffset = (_mixPreviewItem.Start - h.HourStart).TotalSeconds;
        _mixCursorSeconds = Math.Max(0, itemOffset + _player.Position.TotalSeconds);
        UpdateMixCursorVisual(true);
    }

    void UpdateMixCursorVisual(bool autoScroll)
    {
        var x = 50 + Math.Max(0, _mixCursorSeconds) * Math.Max(0.1, _mixPixelsPerSecond);

        // Alleen de verticale cursor zelf wordt ieder renderframe bijgewerkt.
        // Tekstvelden en scrollpositie veroorzaken layout-/bindingwerk en worden daarom
        // apart begrensd. Zo blijft de cursor vloeiend, ook bij twee lange songs.
        if (_mixCursorVisual is not null && !_mixCursorAnimationActive)
        {
            // Tijdens playback animeert alleen TranslateTransform.X op de compositor.
            // Geen enkele waveform-, titel-, marker- of sweeperlaag wordt per frame geraakt.
            if (_mixCursorVisual.RenderTransform is TranslateTransform transform) transform.X = x;
            else _mixCursorVisual.RenderTransform = new TranslateTransform(x, 0);
        }

        var now = DateTime.UtcNow;
        if ((now - _lastMixCursorUiUpdate).TotalMilliseconds >= 500)
        {
            // Houd de cursor zelf volledig licht: geen voortdurend wijzigend tijdlabel
            // naast de lijn. Alleen de onderste werkbalk wordt rustig bijgewerkt.
            if (_mixCursorHitVisual is not null) Canvas.SetLeft(_mixCursorHitVisual, x - 12);
            _lastMixCursorUiUpdate = now;
            UpdateMixWorkbenchPosition();
        }

        if (!autoScroll || MixTimelineScroller.ViewportWidth <= 0) return;
        if ((now - _lastMixCursorAutoScroll).TotalMilliseconds < 500) return;

        var left = MixTimelineScroller.HorizontalOffset;
        var right = left + MixTimelineScroller.ViewportWidth;
        double? target = null;
        // Scroll slechts wanneer de cursor bijna uit beeld loopt en zet hem daarna
        // terug op circa 20% van het venster. Zo volgt niet om de halve seconde een
        // zware ScrollViewer-layout die als een cursorhapering zichtbaar wordt.
        if (x > right - 8) target = Math.Max(0, x - MixTimelineScroller.ViewportWidth * 0.20);
        else if (x < left + 8) target = Math.Max(0, x - MixTimelineScroller.ViewportWidth * 0.20);

        if (target.HasValue)
        {
            _lastMixCursorAutoScroll = now;
            MixTimelineScroller.ScrollToHorizontalOffset(Math.Round(target.Value));
        }
    }

    void UpdateMixWorkbenchPosition()
    {
        if (MixCursorPositionText is null) return;
        var absolute = GetMixHourStart().AddSeconds(Math.Max(0, _mixCursorSeconds));
        var relative = _mixSelectedItem is null ? 0 : Math.Max(0, (absolute - _mixSelectedItem.Start).TotalSeconds);
        MixCursorPositionText.Text = $"Cursor: {absolute:HH:mm:ss.fff} • item: {TimeSpan.FromSeconds(relative).ToString(@"mm\:ss\.fff")}";
        if (!MixMarkerTimeEdit.IsKeyboardFocusWithin) MixMarkerTimeEdit.Text = TimeSpan.FromSeconds(relative).ToString(@"mm\:ss\.fff");
    }

    DateTime GetMixHourStart() => MixHourBox.SelectedItem is HourBlock h ? h.HourStart : PlanningDate.Date;

    async Task EnsureHourWaveformsAsync(HourBlock h)
    {
        foreach (var item in GetMixItems(h)) await EnsureMixWaveformAsync(item);
        DrawMixTimeline();
    }

    async Task EnsureMixWaveformAsync(PlaylistItem? item)
    {
        if (item is null) return;
        if (item.SongId is long existingId && _waveformCache.ContainsKey(existingId)) return;
        if (item.SongId is null && _mixDirectWaveform1544.ContainsKey(item)) return;
        var path = await ResolveMixItemAudioPath1544Async(item);
        if (!File.Exists(path)) return;
        try
        {
            var bins = Math.Clamp(_settings.WaveformCacheBins, 4000, 100000);
            var peaks = _settings.PersistWaveformCache
                ? await Task.Run(() => TryLoadWaveformDiskCache(path, bins, CancellationToken.None))
                : null;
            if (peaks is null)
            {
                peaks = await Task.Run(() => ReadWaveformPeaks(path, bins, CancellationToken.None));
                if (_settings.PersistWaveformCache) await Task.Run(() => SaveWaveformDiskCache(path, bins, peaks));
            }
            if (item.SongId is long id) _waveformCache[id] = peaks;
            else _mixDirectWaveform1544[item] = peaks;
            await Dispatcher.InvokeAsync(DrawMixTimeline);
        }
        catch (Exception ex) { MixStatusText.Text = "Waveformfout: " + ex.Message; }
    }

    void DrawMixTimeline()
    {
        if (MixTimelineCanvas is null) return;
        var restartCursorAnimation = _mixPreviewActive && _multitrackPreview.IsPlaying;
        if (_mixCursorAnimationActive) _mixCursorAnimationActive = false;
        MixTimelineCanvas.Children.Clear();
        if (MixHourBox.SelectedItem is not HourBlock h) return;
        var ordered = GetMixItems(h).ToList();
        var span = Math.Max(60, ordered.Count == 0 ? 3600 : ordered.Max(x => (x.Start - h.HourStart).TotalSeconds + GetEffectiveCueRange(x).PlayDuration));
        var surfaceWidth = Math.Max(900, 70 + span * _mixPixelsPerSecond);
        // Keep the actual timeline surface compact. A maximized window may provide a much
        // taller viewport, but that must not stretch the tracks, marker layers or cursor.
        // The ScrollViewer background fills the remaining window space.
        const double trackTop = 78;
        const double laneHeight = 112;
        const double trackHeight = 68;
        var surfaceHeight = Math.Max(150, trackTop + Math.Max(1, ordered.Count) * laneHeight + 10);
        MixTimelineCanvas.Width = surfaceWidth;
        MixTimelineCanvas.Height = surfaceHeight;
        MixTimelineSurface.Width = surfaceWidth;
        MixTimelineSurface.Height = surfaceHeight;
        MixCursorOverlayCanvas.Width = surfaceWidth;
        MixCursorOverlayCanvas.Height = surfaceHeight;
        MixCursorOverlayCanvas.Children.Clear();
        DrawMixRuler(span, h.HourStart);
        for (var lane = 0; lane < ordered.Count; lane++) DrawMixTrack(ordered[lane], lane, h.HourStart);
        var cursorX = 50 + _mixCursorSeconds * _mixPixelsPerSecond;
        _mixCursorVisual = new WpfLine { X1 = 0, X2 = 0, Y1 = 48, Y2 = surfaceHeight, Stroke = WpfBrushes.Orange, StrokeThickness = 2.5, IsHitTestVisible = false, RenderTransform = new TranslateTransform(cursorX, 0) };
        MixCursorOverlayCanvas.Children.Add(_mixCursorVisual);
        // De cursor heeft bewust geen hitbox meer. Hij kan dus nooit een sleepactie
        // van een song, jingle of cuepunt onderscheppen. Plaatsen/seeken gebeurt
        // uitsluitend met een dubbele klik op de mixeditor.
        _mixCursorHitVisual = null;
        // Geen tijdtekst naast de actuele cursor: dit voorkomt extra tekstmeting,
        // layout en compositor-updates tijdens playback. De exacte positie blijft
        // beschikbaar in de cue- en mixpuntwerkbalk onder de tijdlijn.
        _mixCursorLabel = null;
        UpdateMixWorkbenchPosition();
        if (restartCursorAnimation)
        {
            _mixCursorSeconds = _multitrackPreview.TimelinePositionSeconds;
            var remaining = Math.Max(0.05, _mixCursorAnimationEndSeconds - _mixCursorSeconds);
            StartMixCursorAnimation(_mixCursorSeconds, remaining);
        }
    }

    void DrawMixRuler(double span, DateTime hourStart)
    {
        // Kies automatisch een stap die minimaal circa 140 px tussen labels laat.
        // Zo blijven de kloktijden ook bij extreem in- of uitzoomen scherp en leesbaar.
        var candidates = new double[] { 1, 2, 5, 10, 15, 30, 60, 120, 300, 600 };
        var step = candidates.FirstOrDefault(value => value * _mixPixelsPerSecond >= 140);
        if (step <= 0) step = candidates[^1];

        var rulerBackground = new System.Windows.Shapes.Rectangle
        {
            Width = MixTimelineCanvas.Width,
            Height = 48,
            Fill = new SolidColorBrush(Color.FromArgb(238, 10, 18, 33)),
            IsHitTestVisible = false,
            SnapsToDevicePixels = true
        };
        Canvas.SetLeft(rulerBackground, 0);
        Canvas.SetTop(rulerBackground, 0);
        MixTimelineCanvas.Children.Add(rulerBackground);

        for (double sec = 0; sec <= span; sec += step)
        {
            var x = 50 + sec * _mixPixelsPerSecond;
            MixTimelineCanvas.Children.Add(new WpfLine
            {
                X1 = x, X2 = x, Y1 = 30, Y2 = 47,
                Stroke = WpfBrushes.LightSlateGray, StrokeThickness = 1.5,
                IsHitTestVisible = false, SnapsToDevicePixels = true
            });

            var clock = hourStart.AddSeconds(sec);
            var t = new TextBlock
            {
                Text = clock.ToString(step < 60 ? "HH:mm:ss" : "HH:mm"),
                Foreground = new SolidColorBrush(Color.FromRgb(226, 232, 240)),
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(0),
                IsHitTestVisible = false,
                SnapsToDevicePixels = true
            };
            // Geen ClearType op een transparante, scrollende canvaslaag: grijswaarden blijven
            // scherp bij DPI-schaling en tijdens horizontaal scrollen.
            TextOptions.SetTextFormattingMode(t, TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(t, TextRenderingMode.Grayscale);
            t.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(t, Math.Round(Math.Max(4, x - t.DesiredSize.Width / 2)));
            Canvas.SetTop(t, 6);
            MixTimelineCanvas.Children.Add(t);
        }
    }

    void DrawMixTrack(PlaylistItem item, int lane, DateTime hourStart)
    {
        const double trackTop = 78; const double laneHeight = 112; const double trackHeight = 68;
        var y = trackTop + lane * laneHeight; var startSec = Math.Max(0, (item.Start - hourStart).TotalSeconds); var x = 50 + startSec * _mixPixelsPerSecond; var cueRange = GetEffectiveCueRange(item); var mediaDuration = cueRange.PlayDuration; var width = Math.Max(24, mediaDuration * _mixPixelsPerSecond); var height = trackHeight;
        var selected = ReferenceEquals(item, _mixSelectedItem) || ReferenceEquals(item, _mixItemA) || ReferenceEquals(item, _mixItemB);
        // Professionele clipheader: vector-tekst, compacte vaste hoogte en een breedte
        // die bij de clip past. De titel wordt nooit als onderdeel van de waveformbitmap
        // geschaald. Korte jingles krijgen genoeg leesruimte zonder een enorme balk.
        var isImaging = item.IsSweeper || item.Type == "Sweeper";
        var fullTitle = DisplayMixItem(item);
        var headerWidth = Math.Clamp(width, isImaging ? 150 : 210, 430);
        var headerText = $"{item.Start:HH:mm:ss}  {(isImaging ? "JINGLE  " : "")}{fullTitle}";
        var laneTitle = new Border
        {
            Width = headerWidth,
            Height = 26,
            Background = new SolidColorBrush(Color.FromArgb(235, 7, 14, 28)),
            BorderBrush = isImaging ? new SolidColorBrush(Color.FromRgb(167, 139, 250)) : new SolidColorBrush(Color.FromRgb(56, 189, 248)),
            BorderThickness = new Thickness(0, 0, 0, 2),
            CornerRadius = new CornerRadius(3, 3, 0, 0),
            Padding = new Thickness(6, 2, 6, 1),
            ToolTip = $"{item.Start:HH:mm:ss.fff} • {fullTitle}",
            IsHitTestVisible = false,
            SnapsToDevicePixels = true,
            UseLayoutRounding = true,
            Child = new TextBlock
            {
                Text = headerText,
                Foreground = new SolidColorBrush(Color.FromRgb(241, 245, 249)),
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                TextWrapping = TextWrapping.NoWrap,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false,
                SnapsToDevicePixels = true
            }
        };
        if (laneTitle.Child is TextBlock titleText)
        {
            TextOptions.SetTextFormattingMode(titleText, TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(titleText, TextRenderingMode.Grayscale);
        }
        Canvas.SetLeft(laneTitle, Math.Round(Math.Max(50, x)));
        Canvas.SetTop(laneTitle, Math.Round(y - 28));
        MixTimelineCanvas.Children.Add(laneTitle);

        var track = new Canvas { Width = width, Height = height, Tag = item, Background = WpfBrushes.Transparent, Cursor = Cursors.SizeWE, ToolTip = $"{item.Start:HH:mm:ss.fff} • {DisplayMixItem(item)}" };
        track.MouseLeftButtonDown += MixTrack_MouseLeftButtonDown;
        // De track vangt tijdens slepen de muis. Koppel Move/Up daarom ook rechtstreeks
        // aan het trackcanvas; anders verdwijnen die events achter de overlaylaag.
        track.MouseMove += MixTimelineCanvas_MouseMove;
        track.MouseLeftButtonUp += MixTimelineCanvas_MouseLeftButtonUp;
        var isSweeper = item.IsSweeper || item.Type == "Sweeper";
        var rect = new System.Windows.Shapes.Rectangle { Width = width, Height = height, Fill = isSweeper ? new SolidColorBrush(Color.FromRgb(72, 45, 110)) : selected ? new SolidColorBrush(Color.FromRgb(30, 64, 110)) : new SolidColorBrush(Color.FromRgb(24, 37, 63)), Stroke = isSweeper ? WpfBrushes.MediumPurple : selected ? WpfBrushes.DeepSkyBlue : WpfBrushes.SlateGray, StrokeThickness = selected ? 2 : 1, RadiusX = 4, RadiusY = 4 };
        track.Children.Add(rect);
        DrawTrackWaveform(item, track, width, height);
        // Houd de titel uitsluitend in de vaste titelbalk boven de track. Een tweede,
        // ingezoomde titel in de waveform maakte tekst dubbel en onleesbaar.
        // Alleen bij een kort imaging-item tonen we een compacte typebadge.
        if (width < 150 || isSweeper)
        {
            var badgeText = isSweeper ? "JINGLE" : item.Type;
            var badge = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(220, 8, 15, 30)),
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(4, 1, 4, 1),
                Child = new TextBlock
                {
                    Text = badgeText,
                    Foreground = WpfBrushes.White,
                    FontSize = 10,
                    FontWeight = FontWeights.Bold,
                    IsHitTestVisible = false
                },
                IsHitTestVisible = false
            };
            Canvas.SetLeft(badge, 4);
            Canvas.SetTop(badge, 3);
            track.Children.Add(badge);
        }
        DrawItemMarkers(item, track, width, height);
        if (item.Muted) { var muted = new TextBlock { Text = "MUTE", Foreground = WpfBrushes.OrangeRed, FontWeight = FontWeights.Bold }; Canvas.SetLeft(muted, 5); Canvas.SetTop(muted, 40); track.Children.Add(muted); }
        if (item.Solo) { var solo = new TextBlock { Text = "SOLO", Foreground = WpfBrushes.Gold, FontWeight = FontWeights.Bold }; Canvas.SetLeft(solo, 50); Canvas.SetTop(solo, 40); track.Children.Add(solo); }
        Canvas.SetLeft(track, Math.Round(x)); Canvas.SetTop(track, Math.Round(y)); MixTimelineCanvas.Children.Add(track);
    }

    void DrawTrackWaveform(PlaylistItem item, Canvas track, double width, double height)
    {
        if (!TryGetMixWaveform1544(item, out var waveform) || waveform.Length == 0) return;
        var center = 34.0;
        var usable = Math.Max(1, width - 4);
        var samples = Math.Min(waveform.Length, Math.Max(2, (int)Math.Min(6000, usable * 1.5)));
        var upper = new List<Point>(samples);
        var lower = new List<Point>(samples);
        var song = SongFor(item);
        var cueRange = GetEffectiveCueRange(item, song);
        var mediaDuration = cueRange.PlayDuration;
        var cueIn = cueRange.CueIn;
        var cueOut = cueRange.CueOut;
        var lastMeaningful = waveform.Length - 1;
        while (lastMeaningful > 1)
        {
            var p = Math.Max(Math.Max(Math.Abs(waveform.LeftMin[lastMeaningful]), Math.Abs(waveform.LeftMax[lastMeaningful])), Math.Max(Math.Abs(waveform.RightMin[lastMeaningful]), Math.Abs(waveform.RightMax[lastMeaningful])));
            if (p > 0.00015f) break;
            lastMeaningful--;
        }
        // Sommige MP3-decoders leveren na geldige audio een lange reeks nulblokken.
        // Alleen wanneer Cue Out aantoonbaar bijna aan het echte media-einde staat,
        // wordt die kunstmatige nulstaart genegeerd en de geldige waveform uitgerekt.
        var renderLength = waveform.Length;
        if (cueOut >= mediaDuration * 0.94 && lastMeaningful < waveform.Length * 0.90)
            renderLength = Math.Max(2, lastMeaningful + 1);

        // V5: nooit meer de waveform uitrekken tot Cue Out of Start Next. Elk punt
        // blijft gekoppeld aan zijn werkelijke gedecodeerde tijd. Daardoor kan een luid
        // stuk niet kunstmatig tot aan een later cuepunt worden doorgetrokken.
        var sourceEndSeconds = Math.Max(0.01, waveform.DurationSeconds * renderLength / Math.Max(1.0, waveform.Length));
        for (var i = 0; i < samples; i++)
        {
            var targetSeconds = cueIn + mediaDuration * i / Math.Max(1, samples - 1);
            var px = 2 + usable * i / Math.Max(1, samples - 1);
            if (targetSeconds > sourceEndSeconds)
            {
                upper.Add(new Point(px, center));
                lower.Add(new Point(px, center));
                continue;
            }
            var source = (int)Math.Clamp(Math.Round(targetSeconds / sourceEndSeconds * (renderLength - 1)), 0, renderLength - 1);
            var maxValue = Math.Max(waveform.LeftMax[source], waveform.RightMax[source]);
            var minValue = Math.Min(waveform.LeftMin[source], waveform.RightMin[source]);
            upper.Add(new Point(px, center - Math.Clamp(maxValue, -1f, 1f) * 20));
            lower.Add(new Point(px, center - Math.Clamp(minValue, -1f, 1f) * 20));
        }
        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(upper[0], true, true);
            ctx.PolyLineTo(upper.Skip(1).ToList(), true, false);
            ctx.PolyLineTo(lower.AsEnumerable().Reverse().ToList(), true, false);
        }
        geometry.Freeze();
        track.Children.Add(new System.Windows.Shapes.Path
        {
            Data = geometry,
            Fill = new SolidColorBrush(Color.FromArgb(190, 30, 144, 255)),
            Stroke = WpfBrushes.DeepSkyBlue,
            StrokeThickness = 0.45
        });
    }

    void DrawItemMarkers(PlaylistItem item, Canvas track, double width, double height)
    {
        var song = SongFor(item); if (song is null) return;
        var cueRange = GetEffectiveCueRange(item, song);
        var mediaDuration = cueRange.PlayDuration;
        if (mediaDuration <= 0) return;
        var markers = song.CueMarkers.ToList();
        if (!markers.Any(x => CanonicalMixMarkerName(x.Name) == "Start Next"))
        {
            var effectiveNext = EffectiveStartNextSeconds(item, song);
            if (effectiveNext > 0) markers.Add(new CueMarker { Name = "Start Next (auto)", Seconds = effectiveNext, Source = "Fallback op Fade Out/Cue Out" });
        }
        // Toon de effectieve fade als een duidelijke aflopende enveloppe.
        var fadeOutMarker = markers.FirstOrDefault(x => CanonicalMixMarkerName(x.Name) == "Fade Out");
        var cueOutMarker = markers.FirstOrDefault(x => CanonicalMixMarkerName(x.Name) == "Cue Out");
        if (fadeOutMarker is not null && cueOutMarker is not null && cueOutMarker.Seconds > fadeOutMarker.Seconds)
        {
            var fx = width * Math.Clamp(fadeOutMarker.Seconds - cueRange.CueIn, 0, mediaDuration) / mediaDuration;
            var cx = width * Math.Clamp(cueOutMarker.Seconds - cueRange.CueIn, 0, mediaDuration) / mediaDuration;
            var fadeGeometry = new StreamGeometry();
            using (var context = fadeGeometry.Open())
            {
                context.BeginFigure(new Point(fx, 15), true, true);
                context.LineTo(new Point(cx, height - 3), true, false);
                context.LineTo(new Point(fx, height - 3), true, false);
            }
            fadeGeometry.Freeze();
            track.Children.Add(new System.Windows.Shapes.Path { Data = fadeGeometry, Fill = new SolidColorBrush(Color.FromArgb(75, 50, 205, 50)), Stroke = WpfBrushes.LimeGreen, StrokeThickness = 1, IsHitTestVisible = false });
        }

        foreach (var marker in markers)
        {
            if (marker.Seconds < cueRange.CueIn - 0.02 || marker.Seconds > cueRange.CueOut + 0.02) continue;
            var canonical = CanonicalMixMarkerName(marker.Name);
            var relativeSeconds = Math.Clamp(marker.Seconds - cueRange.CueIn, 0, mediaDuration);
            var mx = width * relativeSeconds / mediaDuration;
            var brush = canonical == "Start Next" ? WpfBrushes.Orange : canonical == "Cue Out" ? WpfBrushes.OrangeRed : canonical.Contains("Fade", StringComparison.OrdinalIgnoreCase) ? WpfBrushes.LimeGreen : canonical.Contains("Ramp", StringComparison.OrdinalIgnoreCase) ? WpfBrushes.Gold : WpfBrushes.Cyan;
            var strong = canonical is "Start Next" or "Cue Out";
            var markerLine = new WpfLine { X1 = mx, X2 = mx, Y1 = 14, Y2 = height, Stroke = brush, StrokeThickness = strong ? 3 : 1.5, IsHitTestVisible = false };
            track.Children.Add(markerLine);
            TextBlock? markerLabel = null;
            if (width > 130)
            {
                markerLabel = new TextBlock { Text = string.IsNullOrWhiteSpace(canonical) ? marker.Name : canonical, Foreground = brush, FontSize = 8, Background = new SolidColorBrush(Color.FromArgb(180, 15, 23, 42)), IsHitTestVisible = false };
                Canvas.SetLeft(markerLabel, Math.Min(Math.Max(0, mx + 2), Math.Max(0, width - 78))); Canvas.SetTop(markerLabel, canonical == "Cue Out" ? 40 : 15); track.Children.Add(markerLabel);
            }
            if (canonical is "Cue In" or "Fade In" or "Ramp 1" or "Ramp 2" or "Ramp 3" or "Hook In" or "Hook Out" or "Start Next" or "Fade Out" or "Fade End" or "Cue Out" or "Outro")
            {
                // Een brede transparante hitzone plus een zichtbare grip maakt cuepunten
                // ook op een ingezoomde waveform eenvoudig vast te nemen.
                var hit = new System.Windows.Shapes.Rectangle { Width = 26, Height = height, Fill = WpfBrushes.Transparent, Cursor = Cursors.SizeWE, ToolTip = $"Sleep {canonical} met de muis" };
                Canvas.SetLeft(hit, Math.Clamp(mx - 13, 0, Math.Max(0, width - 26))); Canvas.SetTop(hit, 0); track.Children.Add(hit);
                var grip = new System.Windows.Shapes.Ellipse { Width = 10, Height = 10, Fill = brush, Stroke = WpfBrushes.White, StrokeThickness = 1, IsHitTestVisible = false };
                Canvas.SetLeft(grip, Math.Clamp(mx - 5, 0, Math.Max(0, width - 10))); Canvas.SetTop(grip, 2); track.Children.Add(grip);
                var dragging = false;
                hit.MouseLeftButtonDown += (_, e) =>
                {
                    if (e.ChangedButton == MouseButton.Left && e.ClickCount >= 2)
                    {
                        _mixSelectedItem = item;
                        SetMixCursorFromPoint(e.GetPosition(MixTimelineCanvas), true);
                        MixStatusText.Text = $"Cursor geplaatst op {TimeSpan.FromSeconds(Math.Max(0, _mixCursorSeconds)).ToString(@"mm\:ss\.fff")}.";
                        e.Handled = true;
                        return;
                    }
                    dragging = true;
                    hit.CaptureMouse();
                    PushMixUndo();
                    e.Handled = true;
                    MixStatusText.Text = $"{canonical} verslepen…";
                };
                hit.MouseMove += (_, e) =>
                {
                    if (!dragging || e.LeftButton != MouseButtonState.Pressed) return;
                    var localX = Math.Clamp(e.GetPosition(track).X, 0, width);
                    var seconds = cueRange.CueIn + localX / Math.Max(1, width) * mediaDuration;
                    if (canonical == "Cue In") seconds = Math.Min(seconds, cueRange.CueOut - 0.01);
                    else seconds = Math.Max(seconds, cueRange.CueIn);
                    marker.Seconds = seconds;
                    if (canonical == "Start Next") item.StartNextOffsetSeconds = Math.Max(0, seconds - cueRange.CueIn);
                    if (canonical == "Fade Out") item.FadeOutSeconds = Math.Max(0, cueRange.CueOut - seconds);
                    markerLine.X1 = markerLine.X2 = localX;
                    Canvas.SetLeft(hit, Math.Clamp(localX - 13, 0, Math.Max(0, width - 26)));
                    Canvas.SetLeft(grip, Math.Clamp(localX - 5, 0, Math.Max(0, width - 10)));
                    if (markerLabel is not null) Canvas.SetLeft(markerLabel, Math.Min(Math.Max(0, localX + 2), Math.Max(0, width - 78)));
                    MixStatusText.Text = $"{canonical}: {TimeSpan.FromSeconds(seconds).ToString(@"mm\:ss\.fff")}";
                    e.Handled = true;
                };
                hit.MouseLeftButtonUp += (_, e) => { if (!dragging) return; dragging = false; hit.ReleaseMouseCapture(); LoadMixMarkers(); DrawMixTimeline(); MixStatusText.Text = $"{canonical} aangepast en in het project bewaard."; e.Handled = true; };
            }
        }
    }

    bool IsLinkedImagingItem(PlaylistItem item)
    {
        if (item.IsSweeper) return true;
        var text = $"{item.Type} {item.Category} {DisplayMixItem(item)}";
        if (new[] { "jingle", "imaging", "sweeper", "liner", "station id", "opener" }.Any(k => text.Contains(k, StringComparison.OrdinalIgnoreCase))) return true;
        var song = SongFor(item);
        return song is not null && IsLikelyTothJingle(song);
    }

    void CaptureMixDragFollowers(PlaylistItem item)
    {
        _mixDragFollowerOriginalStarts.Clear();
        if (MixHourBox.SelectedItem is not HourBlock h || !IsLinkedImagingItem(item)) return;
        foreach (var follower in GetMixItems(h).Where(x => !ReferenceEquals(x, item) && x.Start > item.Start))
            _mixDragFollowerOriginalStarts[follower] = follower.Start;
    }

    void MoveCapturedFollowers(double deltaSeconds)
    {
        foreach (var pair in _mixDragFollowerOriginalStarts)
        {
            pair.Key.Start = pair.Value.AddSeconds(deltaSeconds);
            var visual = MixTimelineCanvas.Children.OfType<Canvas>().FirstOrDefault(x => ReferenceEquals(x.Tag, pair.Key));
            if (visual is not null)
                Canvas.SetLeft(visual, 50 + (pair.Key.Start - GetMixHourStart()).TotalSeconds * _mixPixelsPerSecond);
        }
    }

    void MixTrack_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not Canvas track || track.Tag is not PlaylistItem item) return;
        var point = e.GetPosition(MixTimelineCanvas);
        if (e.ChangedButton == MouseButton.Left && e.ClickCount >= 2)
        {
            _mixSelectedItem = item;
            SetMixCursorFromPoint(point, true);
            LoadMixMarkers();
            MixStatusText.Text = $"Cursor geplaatst in {DisplayMixItem(item)}.";
            e.Handled = true;
            return;
        }
        _mixSelectedItem = item;
        LoadMixMarkers();
        if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
        {
            if (MixPlaylistGrid.SelectedItems.Contains(item)) MixPlaylistGrid.SelectedItems.Remove(item);
            else MixPlaylistGrid.SelectedItems.Add(item);
            DrawMixTimeline();
            e.Handled = true;
            MixStatusText.Text = $"{MixPlaylistGrid.SelectedItems.Count} lagen geselecteerd. Gebruik ‘Selectie als sweepers’ voor meerdere sweepers.";
            return;
        }
        if (item.Locked) { e.Handled = true; MixStatusText.Text = "Dit item is vergrendeld en kan niet worden versleept. Ctrl-klik om het toch voor sweeperselectie te kiezen."; return; }
        // Selecteer de DataGrid pas na het slepen. SelectionChanged tekende vroeger de hele
        // tijdlijn opnieuw op MouseDown, waardoor het vastgenomen waveformblok verdween.
        PushMixUndo(); _mixDragItem = item; _mixDragVisual = track; _mixDragStartPoint = point; _mixDragOriginalStart = item.Start; CaptureMixDragFollowers(item); _mixDragging = true;
        track.CaptureMouse(); e.Handled = true; MixStatusText.Text = "Sleep horizontaal om het item realtime te verschuiven. Dubbelklik plaatst de cursor.";
    }

    void MixTimelineCanvas_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_mixDragging || _mixDragItem is null || _mixDragVisual is null || e.LeftButton != MouseButtonState.Pressed) return;
        var point = e.GetPosition(MixTimelineCanvas); var deltaSeconds = (point.X - _mixDragStartPoint.X) / Math.Max(0.1, _mixPixelsPerSecond);
        var hourStart = GetMixHourStart(); var newStart = _mixDragOriginalStart.AddSeconds(deltaSeconds);
        if (newStart < hourStart) newStart = hourStart;
        _mixDragItem.Start = newStart;
        var effectiveDelta = (newStart - _mixDragOriginalStart).TotalSeconds;
        MoveCapturedFollowers(effectiveDelta);
        UpdatePreviousStartNextFromMovedItem(_mixDragItem);
        Canvas.SetLeft(_mixDragVisual, 50 + (newStart - hourStart).TotalSeconds * _mixPixelsPerSecond);
        MixTimelineSummary.Text = _mixDragFollowerOriginalStarts.Count > 0
            ? $"{DisplayMixItem(_mixDragItem)} → {newStart:HH:mm:ss.fff} • {_mixDragFollowerOriginalStarts.Count} volgende item(s) schuiven mee"
            : $"{DisplayMixItem(_mixDragItem)} → {newStart:HH:mm:ss.fff} • Start Next vorige song volgt mee";
    }

    void MixTimelineCanvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_mixDragging) return;
        _mixDragVisual?.ReleaseMouseCapture(); _mixDragging = false;
        var movedItem = _mixDragItem;
        if (MixHourBox.SelectedItem is HourBlock h) { SortHour(h); RecalculateMixRelations(h); }
        _mixDragItem = null; _mixDragVisual = null; _mixDragFollowerOriginalStarts.Clear(); RefreshMixViews();
        if (movedItem is not null)
        {
            QueueMmdSyncForPreviousPrimary(movedItem);
            MixPlaylistGrid.SelectedItems.Clear(); MixPlaylistGrid.SelectedItem = movedItem; MixPlaylistGrid.ScrollIntoView(movedItem);
        }
        MixStatusText.Text = "Item verplaatst; de hoorbare overgang en overlap zijn opnieuw berekend.";
    }

    void UpdatePreviousStartNextFromMovedItem(PlaylistItem movedItem)
    {
        if (MixHourBox.SelectedItem is not HourBlock h || movedItem.IsSweeper) return;
        var previous = GetMixItems(h)
            .Where(x => !ReferenceEquals(x, movedItem) && !x.IsSweeper && x.Start <= movedItem.Start)
            .OrderByDescending(x => x.Start)
            .FirstOrDefault();
        if (previous is null) return;

        var song = SongFor(previous);
        if (song is null) return;
        var range = GetEffectiveCueRange(previous, song);
        var timelineOffset = Math.Max(0, (movedItem.Start - previous.Start).TotalSeconds);
        var sourceSeconds = Math.Clamp(range.CueIn + timelineOffset, range.CueIn, range.CueOut);
        var startNext = song.CueMarkers.FirstOrDefault(x => CanonicalMixMarkerName(x.Name) == "Start Next");
        if (startNext is null)
        {
            startNext = new CueMarker { Name = "Start Next", Source = "Mix Editor – song versleept" };
            song.CueMarkers.Add(startNext);
        }
        startNext.Seconds = sourceSeconds;
        previous.StartNextOffsetSeconds = Math.Max(0, sourceSeconds - range.CueIn);
    }

    void RecalculateMixRelations(HourBlock h)
    {
        var ordered = h.Items.OrderBy(x => x.Start).ToList();
        for (var i = 0; i < ordered.Count - 1; i++) ordered[i + 1].OverlapSeconds = Math.Max(0, (ordered[i].Start + ordered[i].Duration - ordered[i + 1].Start).TotalSeconds);
    }

    void MixSetSweepers_Click(object sender, RoutedEventArgs e)
    {
        if (MixHourBox.SelectedItem is not HourBlock h) return;
        var selected = MixPlaylistGrid.SelectedItems.Cast<PlaylistItem>().OrderBy(x => x.Start).ToList();
        if (selected.Count == 0 && _mixSelectedItem is not null) selected.Add(_mixSelectedItem);
        var sweepers = selected.Where(x => x.Duration.TotalSeconds > 0 && x.Duration.TotalSeconds <= 45 &&
                                           (!x.SongId.HasValue || x.Type is "Jingle" or "Promo" or "Sweeper" or "Imaging"))
                               .Distinct().ToList();
        if (sweepers.Count == 0)
        {
            MixStatusText.Text = "Selecteer met Ctrl één of meerdere korte jingles, liners of promo's. Ctrl-klik kan ook rechtstreeks op de waveformlagen.";
            return;
        }
        var bed = selected.FirstOrDefault(x => !sweepers.Contains(x) && x.SongId.HasValue)
            ?? GetMixItems(h).Where(x => x.SongId.HasValue && x.Start >= sweepers.Min(y => y.Start)).OrderBy(x => x.Start).FirstOrDefault();
        if (bed is null) { MixStatusText.Text = "Selecteer ook de song waarover de sweepers moeten spelen, of plaats de imaging vlak vóór die song."; return; }

        PushMixUndo();
        var duckText = MixSweeperToolbarDuckEdit?.Text ?? MixSweeperDuckEdit.Text;
        var duck = Math.Clamp(ParseSignedDouble(duckText), -24, 0);
        var gapMs = double.TryParse(MixSweeperGapEdit?.Text, out var parsedGap) ? Math.Clamp(parsedGap, 0, 3000) : 150;
        var gap = gapMs / 1000.0;
        var mode = (MixSweeperAlignBox?.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Ramp / eerste vocal";
        var bedSong = SongFor(bed);
        var target = FirstVocalSeconds(bedSong);
        if (target <= 0) target = bedSong?.CueMarkers.FirstOrDefault(x => CanonicalMixMarkerName(x.Name) == "Ramp 1")?.Seconds ?? 0;
        var vocalMargin186 = VocalProtectionMargin186(bedSong, bed.Start, bed.Station, h);
        if (target > 0) target = Math.Max(0, target - vocalMargin186);
        var total = sweepers.Sum(x => Math.Max(0.05, x.Duration.TotalSeconds)) + gap * Math.Max(0, sweepers.Count - 1);
        double firstOffset = mode switch
        {
            "Songstart" => 0,
            "Cursor" => Math.Max(0, _mixCursorSeconds - (bed.Start - h.HourStart).TotalSeconds),
            "Huidige positie" => Math.Max(0, (sweepers.Min(x => x.Start) - bed.Start).TotalSeconds),
            _ => target > 0 ? Math.Max(0, target - total) : 0
        };
        var cursor = bed.Start + TimeSpan.FromSeconds(firstOffset);
        foreach (var sweeper in sweepers)
        {
            sweeper.IsSweeper = true;
            sweeper.Type = "Sweeper";
            sweeper.SweeperDuckDb = duck;
            sweeper.Start = cursor;
            sweeper.SweeperBedOffsetSeconds = Math.Max(0, (cursor - bed.Start).TotalSeconds);
            sweeper.Locked = true;
            cursor += sweeper.Duration + TimeSpan.FromSeconds(gap);
        }
        SortHour(h); RecalculateMixRelations(h); RefreshMixViews();
        foreach (var sweeper in sweepers) MixPlaylistGrid.SelectedItems.Add(sweeper);
        MixStatusText.Text = $"{sweepers.Count} afzonderlijke sweeperlaag/lagen geplaatst over {DisplayMixItem(bed)}. Uitlijning: {mode}; duck {duck:0.#} dB.";
    }

    void MixSetSweeper_Click(object sender, RoutedEventArgs e)
    {
        if (MixHourBox.SelectedItem is not HourBlock h) return;
        var selected = MixPlaylistGrid.SelectedItems.Cast<PlaylistItem>().OrderBy(x => x.Start).ToList();
        var sweeper = selected.FirstOrDefault(x => x.Duration.TotalSeconds > 0 && x.Duration.TotalSeconds <= 30 && (x.Type is "Jingle" or "Promo" or "Sweeper"))
            ?? selected.FirstOrDefault(x => x.Duration.TotalSeconds > 0 && x.Duration.TotalSeconds <= 30);
        if (sweeper is null) { MixStatusText.Text = "Selecteer een korte jingle/promo en bij voorkeur ook de song waarover hij moet spelen."; return; }
        var bed = selected.FirstOrDefault(x => !ReferenceEquals(x, sweeper) && x.SongId.HasValue)
            ?? GetMixItems(h).Where(x => x.SongId.HasValue && x.Start >= sweeper.Start).OrderBy(x => x.Start).FirstOrDefault();
        if (bed is null) { MixStatusText.Text = "Geen volgende song gevonden om de sweeper over te leggen."; return; }
        PushMixUndo();
        sweeper.IsSweeper = true;
        sweeper.Type = "Sweeper";
        sweeper.SweeperDuckDb = Math.Clamp(ParseSignedDouble(MixSweeperDuckEdit.Text), -24, 0);
        var bedSong = SongFor(bed);
        var target = FirstVocalSeconds(bedSong);
        if (target <= 0) target = bedSong?.CueMarkers.FirstOrDefault(x => CanonicalMixMarkerName(x.Name) == "Ramp 1")?.Seconds ?? 0;
        var vocalMargin186 = VocalProtectionMargin186(bedSong, bed.Start, bed.Station, h);
        if (target > 0) target = Math.Max(0, target - vocalMargin186);
        var audibleSweeper = Math.Max(0.1, sweeper.Duration.TotalSeconds);
        var startOffset = target > 0 ? Math.Max(0, target - audibleSweeper) : 0;
        sweeper.Start = bed.Start + TimeSpan.FromSeconds(startOffset);
        sweeper.SweeperBedOffsetSeconds = startOffset;
        sweeper.Locked = true;
        SortHour(h); RecalculateMixRelations(h); RefreshMixViews();
        MixStatusText.Text = target > 0
            ? $"Sweeper over intro geplaatst en eindigt rond eerste vocal/ramp op {target:0.###} s. Muziek duck: {sweeper.SweeperDuckDb:0.#} dB."
            : $"Sweeper vanaf songstart geplaatst. Muziek duck: {sweeper.SweeperDuckDb:0.#} dB.";
    }

    void MixClearSweeper_Click(object sender, RoutedEventArgs e)
    {
        var items = MixPlaylistGrid.SelectedItems.Cast<PlaylistItem>().ToList();
        if (items.Count == 0 && _mixSelectedItem is not null) items.Add(_mixSelectedItem);
        foreach (var item in items)
        {
            item.IsSweeper = false;
            item.SweeperBedOffsetSeconds = 0;
            if (item.Type == "Sweeper") item.Type = "Jingle";
        }
        RefreshMixViews();
        MixStatusText.Text = "Sweepermodus verwijderd van de selectie.";
    }

    void PreviewMixTransition_Click(object sender, RoutedEventArgs e)
    {
        if (MixHourBox.SelectedItem is not HourBlock h) return;
        var selected = MixPlaylistGrid.SelectedItems.Cast<PlaylistItem>().OrderBy(x => x.Start).ToList();
        if (selected.Count == 0 && _mixItemA is not null) selected.Add(_mixItemA);
        if (selected.Count == 0) { MixStatusText.Text = "Selecteer minstens één item of overgang."; return; }

        var first = selected.First();
        // Voor een overgang hoeft Rotation One niet het volledige uur of zelfs de hele
        // eerste song vooraf te renderen. Professionele editors werken met een klein,
        // seekbaar previewvenster rond het mixpunt. Dat start veel sneller en voorkomt
        // dat de WPF-interface minutenlang geblokkeerd raakt.
        var firstSong = SongFor(first);
        var firstTimelineStart = Math.Max(0, (first.Start - h.HourStart).TotalSeconds);
        var startNext = EffectiveStartNextTimelineOffset(first, firstSong);
        var transitionPoint = startNext > 0 ? firstTimelineStart + startNext : firstTimelineStart + Math.Max(0, first.Duration.TotalSeconds - 8);
        var startSeconds = Math.Max(0, transitionPoint - 12);
        StartMultitrackPreview(h, startSeconds, MixTransitionPreviewSeconds);
    }

    void PreviewMixFromCursor_Click(object sender, RoutedEventArgs e)
    {
        if (MixHourBox.SelectedItem is not HourBlock h) return;
        StartMultitrackPreview(h, _mixCursorSeconds, MixPreviewWindowSeconds);
    }

    double EffectiveStartNextSeconds(PlaylistItem item, Song? song)
    {
        // StartNextOffsetSeconds is een timeline-offset vanaf Cue In. Zet hem hier
        // terug om naar een absolute positie in het bronbestand. Dit voorkomt dat
        // Cue In twee keer wordt afgetrokken nadat een marker is versleept.
        if (item.StartNextOffsetSeconds > 0)
        {
            var cueIn = song?.CueMarkers.FirstOrDefault(x => CanonicalMixMarkerName(x.Name) == "Cue In")?.Seconds ?? 0;
            return cueIn + item.StartNextOffsetSeconds;
        }
        if (song is null) return 0;
        var explicitNext = song.CueMarkers.FirstOrDefault(x => CanonicalMixMarkerName(x.Name) == "Start Next")?.Seconds ?? 0;
        if (explicitNext > 0) return explicitNext;
        // mAirList databases do not always contain a separate Start Next marker. In that
        // case Fade Out is the safest broadcast-style fallback; otherwise use Cue Out.
        var fadeOut = song.CueMarkers.FirstOrDefault(x => CanonicalMixMarkerName(x.Name) == "Fade Out")?.Seconds ?? 0;
        if (fadeOut > 0) return fadeOut;
        var cueOut = song.CueMarkers.FirstOrDefault(x => CanonicalMixMarkerName(x.Name) == "Cue Out")?.Seconds ?? 0;
        return cueOut > 0 ? Math.Max(0, cueOut - 0.25) : 0;
    }

    void StartMultitrackPreview(HourBlock hour, double startSeconds, double lengthSeconds)
    {
        try { _bassDatabasePlayer.Stop(); } catch { }
        _databaseAudioPlaying = false;
        StopDatabaseRealtimeCursor(false);
        _player.Stop(); StopDualMixPreview(); _multitrackPreview.Stop();
        // Nooit opnieuw een volledig uur naar één grote RAM-snapshot renderen. Alleen het
        // hoorbare werkvenster wordt voorbereid; opnieuw klikken/seekken maakt meteen een
        // nieuw venster. Dit volgt dezelfde scheiding tussen transport en waveformweergave
        // die gangbaar is in DJ- en audio-editors.
        lengthSeconds = Math.Clamp(lengthSeconds, 1, MixPreviewWindowSeconds);
        MixStatusText.Text = $"Preview voorbereiden vanaf {TimeSpan.FromSeconds(Math.Max(0, startSeconds)):hh\\:mm\\:ss\\.fff} ({lengthSeconds:0} s)…";
        try
        {
            var tracks = new List<MultitrackPreviewTrack>();
            var orderedItems = GetMixItems(hour).OrderBy(x => x.Start).ToList();
            var computedStarts = new Dictionary<PlaylistItem, double>();
            var primaryItems = orderedItems.Where(x => !(x.IsSweeper || x.Type == "Sweeper")).OrderBy(x => x.Start).ToList();
            PlaylistItem? previousPrimary = null;
            foreach (var item in primaryItems)
            {
                var actualStart = Math.Max(0, (item.Start - hour.HourStart).TotalSeconds);
                if (previousPrimary is null) computedStarts[item] = actualStart;
                else
                {
                    var previousStart = computedStarts[previousPrimary];
                    var previousSong = SongFor(previousPrimary);
                    var startNext = EffectiveStartNextTimelineOffset(previousPrimary, previousSong);
                    var markerStart = startNext > 0 ? previousStart + startNext : actualStart;
                    computedStarts[item] = item.Locked ? actualStart : markerStart;
                }
                previousPrimary = item;
            }

            foreach (var sweeper in orderedItems.Where(x => x.IsSweeper || x.Type == "Sweeper"))
            {
                var actualStart = Math.Max(0, (sweeper.Start - hour.HourStart).TotalSeconds);
                var bed = primaryItems
                    .Where(song => sweeper.Start >= song.Start && sweeper.Start < song.Start + song.Duration)
                    .OrderByDescending(song => song.Start)
                    .FirstOrDefault();
                if (bed is null || !computedStarts.TryGetValue(bed, out var bedStart))
                {
                    computedStarts[sweeper] = actualStart;
                    continue;
                }

                var offset = sweeper.SweeperBedOffsetSeconds > 0
                    ? sweeper.SweeperBedOffsetSeconds
                    : Math.Max(0, (sweeper.Start - bed.Start).TotalSeconds);
                computedStarts[sweeper] = bedStart + offset;
            }

            foreach (var item in orderedItems)
            {
                var song = SongFor(item);
                var path = ResolveMixItemAudioPath1544(item, song);
                if (!File.Exists(path)) continue;
                var rawDuration = MixMediaDurationSeconds(item, song);
                var cueIn = song?.CueMarkers.FirstOrDefault(x => CanonicalMixMarkerName(x.Name) == "Cue In")?.Seconds ?? 0;
                var cueOut = song?.CueMarkers.FirstOrDefault(x => CanonicalMixMarkerName(x.Name) == "Cue Out")?.Seconds ?? rawDuration;
                cueIn = Math.Clamp(cueIn, 0, Math.Max(0, rawDuration - 0.01));
                cueOut = Math.Clamp(cueOut, cueIn + 0.01, rawDuration);
                tracks.Add(new MultitrackPreviewTrack
                {
                    FilePath = path,
                    TimelineStartSeconds = computedStarts[item],
                    DurationSeconds = rawDuration,
                    CueInSeconds = cueIn,
                    CueOutSeconds = cueOut,
                    GainDb = item.GainDb,
                    FadeInSeconds = item.FadeInSeconds,
                    FadeOutSeconds = item.FadeOutSeconds,
                    Curve = item.TransitionCurve,
                    Muted = item.Muted,
                    Solo = item.Solo,
                    IsSweeper = item.IsSweeper || item.Type == "Sweeper",
                    DuckOthersDb = item.SweeperDuckDb
                });
            }
            _mixCursorSeconds = Math.Max(0, startSeconds);
            _mixPreviewActive = true;
            _multitrackPreview.Start(tracks, _mixCursorSeconds, lengthSeconds);
            UpdateMixCursorVisual(true);
            StartMixCursorAnimation(_mixCursorSeconds, lengthSeconds);
            var backend198 = _multitrackPreview.BackendName;
            var bassReason198 = _multitrackPreview.LastBassFallbackReason;
            SetBassBackendStatus198("Mix Editor", backend198, bassReason198);
            var perf198 = _multitrackPreview.LastStartMilliseconds > 0
                ? $" • start {_multitrackPreview.LastStartMilliseconds:0} ms"
                : "";
            MixStatusText.Text = $"Multitrack-preview vanaf {TimeSpan.FromSeconds(_mixCursorSeconds):hh\\:mm\\:ss\\.fff}: {tracks.Count} audiolagen actief • Engine: {backend198}{perf198}"
                + (string.IsNullOrWhiteSpace(bassReason198) ? "" : $" • BASS-fout: {bassReason198}");
        }
        catch (Exception ex)
        {
            _mixPreviewActive = false;
            MixStatusText.Text = "Multitrack-preview kon niet starten: " + ex.Message;
        }
    }

    void PreviewMixItemAt(PlaylistItem item, double seconds)
    {
        if (MixHourBox.SelectedItem is not HourBlock h) return;
        var timelineSeconds = Math.Max(0, (item.Start - h.HourStart).TotalSeconds + Math.Max(0, seconds));
        StartMultitrackPreview(h, timelineSeconds, MixPreviewWindowSeconds);
    }

    // Kept as compatibility wrappers for older project events; the true preview now uses all visible tracks.
    void StartDualMixPreview(PlaylistItem itemA, PlaylistItem itemB)
    {
        if (MixHourBox.SelectedItem is not HourBlock h) return;
        var start = Math.Max(0, (itemA.Start - h.HourStart).TotalSeconds + Math.Max(0, itemA.Duration.TotalSeconds - Math.Max(8, itemB.OverlapSeconds + 5)));
        var end = Math.Min(3600, (itemB.Start - h.HourStart).TotalSeconds + Math.Min(itemB.Duration.TotalSeconds, 15));
        StartMultitrackPreview(h, start, Math.Max(10, end - start));
    }

    void UpdateDualMixPreview()
    {
        // Legacy no-op. Cursor updates are driven by MultitrackPreviewEngine at render rate.
    }

    static double GainToLinear(double db) => Math.Clamp(Math.Pow(10, db / 20.0), 0, 1);
    static double ApplyCurve(double value, string? curve, bool fadeIn)
    {
        value = Math.Clamp(value, 0, 1); var c = curve ?? "";
        if (c.Contains("Equal", StringComparison.OrdinalIgnoreCase)) return fadeIn ? Math.Sin(value * Math.PI / 2) : Math.Sin(value * Math.PI / 2);
        if (c.Contains("S-curve", StringComparison.OrdinalIgnoreCase)) return value * value * (3 - 2 * value);
        if (c.Contains("duck", StringComparison.OrdinalIgnoreCase)) return fadeIn ? Math.Sqrt(value) : value * value;
        return value;
    }

    void StopDualMixPreview()
    {
        _mixPlayerA.Stop(); _mixPlayerB.Stop(); _mixTransitionClock.Reset();
        _mixDualPreview = false; _mixPlayerBStarted = false;
    }

    void PauseMixPreview_Click(object sender, RoutedEventArgs e) { StopMixPreview_Click(sender, e); }
    void StopMixPreview_Click(object sender, RoutedEventArgs e)
    {
        if (_mixPreviewActive && _multitrackPreview.IsPlaying)
            _mixCursorSeconds = _multitrackPreview.TimelinePositionSeconds;
        StopMixCursorAnimation();
        _player.Stop();
        StopDualMixPreview();
        _multitrackPreview.Stop();
        _mixPreviewActive = false;
        UpdateMixCursorVisual(false); MixStatusText.Text = "Preview gestopt.";
    }

    void MixCursorOverlayCanvas_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount < 2 || e.ChangedButton != MouseButton.Left) return;

        // De eerste klik van een dubbelklik kan een itemdrag hebben klaargezet.
        // Annuleer die drag zonder de playlist te wijzigen en gebruik de tweede klik
        // uitsluitend als transport-seek.
        if (_mixDragging)
        {
            _mixDragVisual?.ReleaseMouseCapture();
            if (_mixDragItem is not null)
            {
                _mixDragItem.Start = _mixDragOriginalStart;
                MoveCapturedFollowers(0);
            }
            _mixDragging = false;
            _mixDragItem = null;
            _mixDragVisual = null;
            _mixDragFollowerOriginalStarts.Clear();
        }

        SetMixCursorFromPoint(e.GetPosition(MixTimelineCanvas), true);
        MixStatusText.Text = $"Cursor geplaatst op {TimeSpan.FromSeconds(Math.Max(0, _mixCursorSeconds)).ToString(@"mm\:ss\.fff")}.";
        e.Handled = true;
    }

    // Compatibiliteitsmethoden voor oudere XAML/projectversies. De cursor heeft
    // vanaf 1.3.6 geen sleep-hitbox meer en wordt uitsluitend met dubbelklik geplaatst.
    void MixCursorHit_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) { }
    void MixCursorHit_MouseMove(object sender, MouseEventArgs e) { }
    void MixCursorHit_MouseLeftButtonUp(object sender, MouseButtonEventArgs e) { }

    void SetMixCursorFromPoint(Point p, bool autoScroll)
    {
        _mixCursorSeconds = Math.Max(0, (p.X - 50) / Math.Max(0.1, _mixPixelsPerSecond));
        UpdateMixCursorVisual(autoScroll);

        // Loslaten op een nieuwe positie is nu een echte transport-seek. Vroeger bewoog
        // alleen de gele lijn terwijl de oude snapshot bleef spelen. Bij een actieve
        // preview wordt een kort nieuw venster vanaf de gekozen plaats gestart.
        if (autoScroll && _mixPreviewActive && MixHourBox.SelectedItem is HourBlock h)
            StartMultitrackPreview(h, _mixCursorSeconds, MixPreviewWindowSeconds);
    }

    void MainWindow_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Space) return;
        if (Keyboard.FocusedElement is TextBoxBase || Keyboard.FocusedElement is PasswordBox || Keyboard.FocusedElement is ComboBox) return;

        // 1.4.95: in Database is spatie de directe audition-toets. Hierdoor kun je
        // met de pijltjes door songs lopen en zonder extra muisklikken luisteren.
        if (MainTabs.SelectedItem == DatabaseTab)
        {
            e.Handled = true;
            DatabasePreviewToggle195_Click(this, new RoutedEventArgs());
            return;
        }

        if (MainTabs.SelectedItem != MixEditorTab) return;
        e.Handled = true;
        if (_mixPreviewActive) StopMixPreview_Click(this, new RoutedEventArgs());
        else PreviewMixFromCursor_Click(this, new RoutedEventArgs());
    }

    void OpenMixEditorWindow_Click(object sender, RoutedEventArgs e)
    {
        if (_detachedMixWindow is not null) { _detachedMixWindow.Activate(); return; }
        if (MixProductionPanel.Parent is Panel parent) parent.Children.Remove(MixProductionPanel);
        _detachedMixWindow = new Window
        {
            Title = "Rotation One – Mix Production", Content = MixProductionPanel, WindowState = WindowState.Maximized,
            Background = (Brush)FindResource("Bg"), Foreground = (Brush)FindResource("Text"), Owner = this
        };
        _detachedMixWindow.Closed += (_, _) =>
        {
            if (_detachedMixWindow is not null) _detachedMixWindow.Content = null;
            Grid.SetColumn(MixProductionPanel, 1);
            MixEditorRoot.Children.Add(MixProductionPanel);
            _detachedMixWindow = null; DrawMixTimeline();
        };
        _detachedMixWindow.Show(); DrawMixTimeline();
    }

    void MixShowWholeHour_Click(object sender, RoutedEventArgs e)
    {
        if (MixHourBox.SelectedItem is not HourBlock h) return;
        _mixSelectionScope = false; _mixScopeItems.Clear();
        MixPlaylistGrid.ItemsSource = h.Items;
        MixTimelineSummary.Text = $"{h.HourText} • {h.Items.Count} items • volledig uur";
        DrawMixTimeline(); _ = EnsureHourWaveformsAsync(h);
    }

    void PlaylistOpenSelectionInMix_Click(object sender, RoutedEventArgs e) => OpenPlaylistSelectionInMix(sender, false, false);
    void PlaylistOpenSelectionMaximized_Click(object sender, RoutedEventArgs e) => OpenPlaylistSelectionInMix(sender, true, false);
    void PlaylistOpenWholeHourInMix_Click(object sender, RoutedEventArgs e) => OpenPlaylistSelectionInMix(sender, false, true);

    void OpenPlaylistSelectionInMix(object sender, bool maximize, bool wholeHour)
    {
        var menu = sender as MenuItem;
        var context = menu is null ? null : ItemsControl.ItemsControlFromItemContainer(menu) as ContextMenu;
        var grid = context?.PlacementTarget as DataGrid;
        HourBlock? hour = grid == DjPlaylistGrid ? DjHourBox.SelectedItem as HourBlock : HoursGrid.SelectedItem as HourBlock;
        if (hour is null) { WpfMessageBox.Show("Selecteer eerst een playlistuur.", "Mix Editor"); return; }
        var selected = grid?.SelectedItems.Cast<PlaylistItem>().OrderBy(x => x.Start).ToList() ?? new List<PlaylistItem>();
        if (!wholeHour && selected.Count == 0) { WpfMessageBox.Show("Selecteer met Ctrl minstens één playlistitem.", "Mix Editor"); return; }

        _openingMixSelection = true;
        MixHourBox.SelectedItem = hour;
        _openingMixSelection = false;
        _mixScopeItems.Clear();
        IEnumerable<PlaylistItem> scopeItems = wholeHour
            ? hour.Items.OrderBy(x => x.Start)
            : selected;
        foreach (var item in scopeItems)
        {
            ApplyImportedMixMetadata(item);
            _mixScopeItems.Add(item);
        }
        _mixSelectionScope = !wholeHour;
        MixPlaylistGrid.ItemsSource = wholeHour ? hour.Items : _mixScopeItems;
        MainTabs.SelectedItem = MixEditorTab;
        MixTimelineSummary.Text = wholeHour
            ? $"{hour.HourText} • volledig uur • {hour.Items.Count} items"
            : $"{hour.HourText} • geselecteerde mix • {_mixScopeItems.Count} items";
        MixPlaylistGrid.SelectedItems.Clear();
        foreach (var item in (wholeHour ? hour.Items : _mixScopeItems)) MixPlaylistGrid.SelectedItems.Add(item);
        DrawMixTimeline();
        _ = EnsureHourWaveformsAsync(hour);
        if (maximize) Dispatcher.BeginInvoke(() => OpenMixEditorWindow_Click(this, new RoutedEventArgs()), DispatcherPriority.Background);
    }

    void PushMixUndo()
    {
        if (MixHourBox.SelectedItem is not HourBlock h) return;
        _mixUndo.Push(CaptureMixState(h));
        _mixRedo.Clear();
    }

    static List<MixSnapshot> CaptureMixState(HourBlock h) => h.Items
        .Select(x => new MixSnapshot
        {
            SongId = x.SongId,
            Start = x.Start,
            FadeInSeconds = x.FadeInSeconds,
            FadeOutSeconds = x.FadeOutSeconds,
            OverlapSeconds = x.OverlapSeconds,
            StartNextOffsetSeconds = x.StartNextOffsetSeconds,
            GainDb = x.GainDb,
            Muted = x.Muted,
            Solo = x.Solo,
            TransitionCurve = x.TransitionCurve
        })
        .ToList();

    void MixUndo_Click(object sender, RoutedEventArgs e)
    {
        if (MixHourBox.SelectedItem is not HourBlock h || _mixUndo.Count == 0) return;
        _mixRedo.Push(CaptureMixState(h));
        RestoreMixState(h, _mixUndo.Pop());
        RefreshMixViews();
    }

    void MixRedo_Click(object sender, RoutedEventArgs e)
    {
        if (MixHourBox.SelectedItem is not HourBlock h || _mixRedo.Count == 0) return;
        _mixUndo.Push(CaptureMixState(h));
        RestoreMixState(h, _mixRedo.Pop());
        RefreshMixViews();
    }

    static void RestoreMixState(HourBlock h, IReadOnlyList<MixSnapshot> state)
    {
        var items = h.Items.ToList();
        for (var i = 0; i < Math.Min(items.Count, state.Count); i++)
        {
            var item = items[i];
            var snapshot = state[i];
            item.Start = snapshot.Start;
            item.FadeInSeconds = snapshot.FadeInSeconds;
            item.FadeOutSeconds = snapshot.FadeOutSeconds;
            item.OverlapSeconds = snapshot.OverlapSeconds;
            item.StartNextOffsetSeconds = snapshot.StartNextOffsetSeconds;
            item.GainDb = snapshot.GainDb;
            item.Muted = snapshot.Muted;
            item.Solo = snapshot.Solo;
            item.TransitionCurve = snapshot.TransitionCurve;
        }
    }

    void RefreshMixViews() { PlaylistGrid.Items.Refresh(); MixPlaylistGrid.Items.Refresh(); MixMarkersGrid.Items.Refresh(); DrawMixTimeline(); }

    void GenerateSelectedMusicBlock_Click(object sender, RoutedEventArgs e)
    {
        PrepareTemplateEditorsForPlanning();
        if (HoursGrid.SelectedItem is HourBlock h && PlaylistMusicBlockBox.SelectedItem is MusicBlockTemplate b)
        {
            var cursor = h.Items.Count == 0 ? h.HourStart : h.Items.Max(x => x.Start + x.Duration);
            GenerateBlockIntoHour(h, b, 1, ref cursor, h.HourStart.AddMinutes(h.BoundaryMinute));
            SortHour(h); PlaylistGrid.ItemsSource = h.Items;
        }
    }

    void GenerateBlockIntoHour(HourBlock h, MusicBlockTemplate block, int blockNumber, ref DateTime cursor, DateTime endLimit, bool fillerMode = false)
    {
        foreach (var p in block.Positions.Where(x => x.BlockNumber == blockNumber).OrderBy(x => x.Order))
        {
            if (cursor >= endLimit) break;
            var stationName = h.Station;
            var planningContext = NextMusicPlanningContext(h);
            // 1.4.89: kies niet één kandidaat en geef daarna op. De planner probeert
            // automatisch de volgende geldige kandidaat en gebruikt zo nodig een
            // exhaustieve rescue-scan over primaire + fallbackbronnen.
            var song = FindBestCandidateWithRescue189(p, cursor, stationName, h, endLimit);
            if (song is null)
            {
                var location = $"Playlist {h.HourStart:dd/MM/yyyy HH:00} • station {h.Station} • uurtemplate {h.TemplateName} • muziektemplate {block.Name} • blok {blockNumber} • positie {p.Order}";
                var reason = ExplainNoCandidate(p, cursor, stationName, h);
                AppendPlanningLog($"FOUT: {location}\nWaarom: {reason}\nMap/selectie: {p.IncludeFolders}\n\n");
                if (!p.Optional && !fillerMode)
                {
                    h.Items.Add(new PlaylistItem
                    {
                        Start = cursor,
                        Type = "FOUT",
                        Title = $"Niet ingevuld: {block.Name} blok {blockNumber}, positie {p.Order}",
                        Category = p.IncludeFolders,
                        Station = stationName,
                        Source = "Plannerfout",
                        Duration = TimeSpan.Zero,
                        Locked = true,
                        IsPlanningError = true,
                        ErrorReason = reason,
                        ErrorLocation = location,
                        PlanningBlockName = block.Name,
                        PlanningBlockNumber = blockNumber,
                        PlanningPositionOrder = p.Order,
                        PlanningIncludeFolders = p.IncludeFolders ?? "",
                        PlanningContext = planningContext
                    });
                }
                continue;
            }
            h.Items.Add(new PlaylistItem { SongId = song.Id, Start = cursor, Type = "Muziek", Artist = song.Artist, Title = song.Title, Category = song.Category, Duration = song.Duration, Station = stationName, Source = $"{block.Name} – blok {blockNumber}", PlanningBlockName = block.Name, PlanningBlockNumber = blockNumber, PlanningPositionOrder = p.Order, PlanningIncludeFolders = p.IncludeFolders ?? "", PlanningContext = planningContext });
            cursor += song.Duration;
        }
    }

    string ExplainNoCandidate(MusicBlockPosition position, DateTime when, string stationName, HourBlock currentHour)
    {
        var candidates = PlanningCandidateSongs193(position, when)
            .Concat(AlternateCategoryCandidateGroups186(position, when, stationName, currentHour).SelectMany(x => x.Songs))
            .DistinctBy(x => x.Id)
            .ToList();
        if (candidates.Count == 0)
            return $"De gekozen map/selectie en eventuele fallbackbronnen bevatten geen actieve songs die voldoen aan de positie-eisen (map: {position.IncludeFolders}).";

        var previous189 = PlannedItemsBefore(when, stationName, currentHour).ToList();
        var previousMusic189 = PreviousMusicSongs(previous189);
        var fast189 = BuildPlanningFastSnapshot(previous189, previousMusic189, when);
        var flat189 = PlanningFlattenedRules193();
        var valid189 = new List<Song>();
        var reasonCounts189 = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var candidate189 in candidates)
        {
            var active189 = PlanningActiveRules193(when, candidate189, stationName, currentHour, flat189);
            if (PassesHardRules(candidate189, when, stationName, currentHour, previous189, previousMusic189, fast189, active189))
            {
                valid189.Add(candidate189);
                continue;
            }
            foreach (var reason189 in ExplainHardRuleBlocks(candidate189, when, stationName, currentHour, previous189, active189))
            {
                var compact189 = CompactReason186(reason189);
                reasonCounts189[compact189] = reasonCounts189.TryGetValue(compact189, out var count189) ? count189 + 1 : 1;
            }
        }

        if (valid189.Count > 0)
            return $"Er zijn {candidates.Count} kandidaten en {valid189.Count} daarvan zijn volgens de finale evaluator geldig. Dit is een interne selectiefout; v1.4.91 herstelt deze positie automatisch en een negatieve score is geen blokkade.";

        var top189 = reasonCounts189.OrderByDescending(x => x.Value).ThenBy(x => x.Key).Take(3)
            .Select(x => $"{x.Value}× {x.Key}").ToList();
        var suffix189 = top189.Count == 0 ? "" : " Belangrijkste oorzaken: " + string.Join("; ", top189) + ".";
        return $"Er zijn {candidates.Count} kandidaat-song(s), maar geen enkele kandidaat doorstaat de finale hard-rule evaluator op {when:HH:mm:ss}." + suffix189;
    }

    void ReplanSelectedError_Click(object sender, RoutedEventArgs e)
    {
        if (HoursGrid.SelectedItem is not HourBlock h || PlaylistGrid.SelectedItem is not PlaylistItem error || !error.IsPlanningError)
        {
            WpfMessageBox.Show("Selecteer eerst een rood FOUT-item in de playlist.", "Opnieuw plannen", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (!TryRepairPlanningError190(h, error, out var song, out var reason))
        {
            AppendPlanningLog($"HERPLAN MISLUKT: {error.ErrorLocation}\nWaarom: {reason}\n\n");
            PlaylistGrid.Items.Refresh();
            StatusText.Text = "Foutitem kon niet worden ingevuld: " + reason;
            return;
        }

        // Handmatige herstelactie op een reeds afgewerkt uur: imaging en beschermd TOTW-paar
        // opnieuw integriteitscontroleren.
        ApplyStationJinglePlanning(h);
        EnsureTuneOfWeekPair(h);
        RepairListNumberJingleTimingAfterImaging(h);
        ProtectTuneOfWeekPair186(h);
        SortHour(h);
        PlaylistGrid.ItemsSource = h.Items;
        PlaylistGrid.Items.Refresh();
        AppendPlanningLog($"HERPLAN GESLAAGD: {error.ErrorLocation} → {song!.Artist} – {song.Title}\n\n");
        StatusText.Text = $"Foutitem opnieuw gepland: {song.Artist} – {song.Title}";
    }

    IEnumerable<Song> CandidateItemsInExactFolder(string folderPath)
    {
        var wanted = (folderPath ?? "").Trim();
        if (string.IsNullOrWhiteSpace(wanted)) return Array.Empty<Song>();

        // 1.4.69: virtuele metadatafolders en lijstweek-edities zijn ook geldige
        // dynamische bronnen voor 'Random uit map'. Er wordt niets gekopieerd.
        var virtualSource = ResolveVirtualPlanningSource169(wanted);
        if (virtualSource is not null)
            return virtualSource.Where(song => song.Active && song.Duration.TotalSeconds > 0);

        // De databaseweergave onderhoudt al een exacte mapindex. Gebruik die ook in de
        // planner, zodat 'Random uit map' niet voor elke positie opnieuw 20k+ songs scant.
        if (_databaseFolderIndex.TryGetValue(wanted, out var indexed))
            return indexed.Where(song => song.Active && song.Duration.TotalSeconds > 0);

        // Veilige fallback voor een net gewijzigd project voordat de index is herbouwd.
        return _songs.Where(song =>
        {
            if (!song.Active || song.Duration.TotalSeconds <= 0) return false;
            if (song.Category.Equals(wanted, StringComparison.OrdinalIgnoreCase)) return true;
            return song.AllFolders.Split(" | ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Any(x => x.Equals(wanted, StringComparison.OrdinalIgnoreCase));
        });
    }

    List<Song> BuildRandomFolderCandidatePool(string folderPath, DateTime when, string stationName, HourBlock? currentHour = null)
    {
        var limit = Math.Clamp(_settings.CandidatePoolSize, 25, 10000);
        var previous = PlannedItemsBefore(when, stationName, currentHour).ToList();
        var previousMusic = PreviousMusicSongs(previous);
        var fastSnapshot = BuildPlanningFastSnapshot(previous, previousMusic, when);
        var flattenedRules = PlanningFlattenedRules193();
        var source = PlanningRandomFolderSongs193(folderPath);

        CandidateScoreResult? Evaluate(Song item)
        {
            // Eén keer per kandidaat bepalen welke scope-/itemtype-regels actief zijn.
            // 1.4.48 deed dit afzonderlijk voor hard rules én scoring.
            var activeRules = PlanningActiveRules193(when, item, stationName, currentHour, flattenedRules);
            if (!PassesHardRules(item, when, stationName, currentHour, previous, previousMusic, fastSnapshot, activeRules)) return null;
            return new CandidateScoreResult
            {
                Song = item,
                Score = ScoreSong(item, when, stationName, currentHour, previous,
                    previousMusicSnapshot: previousMusic, fastSnapshot: fastSnapshot, activeRulesSnapshot: activeRules)
            };
        }

        // Random uit map is bewust universeel: muziek én Jingle/Sweeper/Promo/Imaging
        // mogen uit de geselecteerde map komen. De aparte itemtype-profielen bepalen
        // welke music scheduling-regels op elk type van toepassing zijn.
        // 1.5.47: respecteer MaxCpuCores ook tijdens periode-/weekplanning. Dit is essentieel

        // bij parallelle station-workers: iedere worker krijgt zijn eigen CPU-budget.

        var degree193 = Math.Max(1, Math.Min(_settings.MaxCpuCores, Environment.ProcessorCount));
        var parallelThreshold193 = Math.Max(96, degree193 * 12);
        if ((_buildingPeriod || _settings.ParallelScheduling) && degree193 > 1 && source.Count >= parallelThreshold193)
        {
            var degree = degree193;
            return source.AsParallel()
                .WithDegreeOfParallelism(degree)
                .WithExecutionMode(ParallelExecutionMode.ForceParallelism)
                .Select(Evaluate)
                .Where(x => x is not null)
                .Select(x => x!)
                .OrderByDescending(x => x.Score).Take(limit).Select(x => x.Song).ToList();
        }
        return source.Select(Evaluate)
            .Where(x => x is not null)
            .Select(x => x!)
            .OrderByDescending(x => x.Score).Take(limit).Select(x => x.Song).ToList();
    }

    string ExplainNoRandomFolderCandidate(string folderPath, DateTime when, string stationName, HourBlock currentHour)
    {
        var folderItems = CandidateItemsInExactFolder(folderPath).ToList();
        if (folderItems.Count == 0)
            return $"De gekozen map bevat geen actieve items met een geldige duur (map: {folderPath}).";

        var valid = folderItems.Where(item => PassesHardRules(item, when, stationName, currentHour)).ToList();
        if (valid.Count == 0)
        {
            var types = string.Join(", ", folderItems.GroupBy(x => string.IsNullOrWhiteSpace(x.ItemType) ? "Muziek" : x.ItemType)
                .OrderByDescending(g => g.Count()).Take(6).Select(g => $"{g.Key} {g.Count()}"));
            return $"Er zijn {folderItems.Count} item(s) in de map ({types}), maar alle kandidaten worden geblokkeerd door de regels die voor hun itemtype actief zijn op {when:HH:mm:ss}. Controleer SETTINGS > Planningsstandaarden per itemtype of de individuele itemplanning.";
        }
        return $"Er zijn {folderItems.Count} mapitems en {valid.Count} regelgeldige kandidaten, maar geen item past binnen de resterende tijd tot het volgende anker.";
    }

    List<Song> BuildCandidatePool(MusicBlockPosition position, DateTime when, string stationName, HourBlock? currentHour = null)
    {
        var limit = Math.Clamp(_settings.CandidatePoolSize, 25, 10000);
        // Deze historiek wordt één keer per playlistpositie opgebouwd. Alle harde en zachte
        // regels blijven actief; alleen herhaalde scans/allocaties zijn verwijderd.
        var previous = PlannedItemsBefore(when, stationName, currentHour).ToList();
        var previousMusic = PreviousMusicSongs(previous);
        var fastSnapshot = BuildPlanningFastSnapshot(previous, previousMusic, when);
        var flattenedRules = PlanningFlattenedRules193();
        var planningContext = currentHour is null ? "" : NextMusicPlanningContext(currentHour);
        var primarySource = PlanningCandidateSongs193(position, when);

        CandidateScoreResult? Evaluate(Song song)
        {
            var activeRules = PlanningActiveRules193(when, song, stationName, currentHour, flattenedRules);
            if (!PassesHardRules(song, when, stationName, currentHour, previous, previousMusic, fastSnapshot, activeRules)) return null;
            return new CandidateScoreResult
            {
                Song = song,
                Score = ScoreSong(song, when, stationName, currentHour, previous, position,
                    planningContext, previousMusic, fastSnapshot, activeRules)
            };
        }

        List<CandidateScoreResult> EvaluateSource(IEnumerable<Song> source)
        {
            source.TryGetNonEnumeratedCount(out var sourceCount193);
            // 1.5.47: respecteer MaxCpuCores ook tijdens periode-/weekplanning. Dit is essentieel

            // bij parallelle station-workers: iedere worker krijgt zijn eigen CPU-budget.

            var degree193 = Math.Max(1, Math.Min(_settings.MaxCpuCores, Environment.ProcessorCount));
            var parallelThreshold193 = Math.Max(96, degree193 * 12);
            if ((_buildingPeriod || _settings.ParallelScheduling) && degree193 > 1 && sourceCount193 >= parallelThreshold193)
            {
                var degree = degree193;
                return source.AsParallel()
                    .WithDegreeOfParallelism(degree)
                    .WithExecutionMode(ParallelExecutionMode.ForceParallelism)
                    .Select(Evaluate)
                    .Where(x => x is not null)
                    .Select(x => x!)
                    .OrderByDescending(x => x.Score).Take(limit).ToList();
            }
            return source.Select(Evaluate)
                .Where(x => x is not null)
                .Select(x => x!)
                .OrderByDescending(x => x.Score).Take(limit).ToList();
        }

        // Eerst uitsluitend de echte templatecategorie proberen. Een alternatieve categorie
        // mag NOOIT een geldige primaire kandidaat verdringen.
        var evaluated = EvaluateSource(primarySource);
        if (evaluated.Count > 0) return evaluated.Select(x => x.Song).ToList();

        // 1.4.86: AlternateCategoryFallback is nu een echte fallbackregel. Pas wanneer de
        // primaire map geen regelgeldige song oplevert, worden alternatieven volgens hun
        // ingestelde prioriteit geprobeerd. De eerste alternatieve bron met geldige songs wint.
        foreach (var fallback in AlternateCategoryCandidateGroups186(position, when, stationName, currentHour))
        {
            var fallbackEvaluated = EvaluateSource(fallback.Songs);
            if (fallbackEvaluated.Count == 0) continue;
            AppendPlanningLog($"FALLBACK: {when:dd/MM HH:mm:ss} • {stationName} • positie {position.Order} • primaire bron '{position.IncludeFolders}' had geen geldige kandidaat • alternatief '{FolderTarget186(fallback.Rule)}' via regel '{fallback.Rule.Name}'.\n");
            return fallbackEvaluated.Select(x => x.Song).ToList();
        }

        return new List<Song>();
    }

    Song? SelectBestCandidate(IReadOnlyList<Song> candidates, DateTime when, string stationName, HourBlock? currentHour = null)
    {
        if (candidates.Count == 0) return null;
        // BuildCandidatePool levert reeds streng gevalideerd en op score gesorteerd aan.
        // Niet nogmaals duizenden scores berekenen. Variatie kiest uitsluitend binnen de
        // beste geldige kandidaten en kan dus nooit een harde regel doorbreken.
        if (_settings.PlanningVariants <= 1 || candidates.Count == 1) return candidates[0];
        var top = Math.Min(candidates.Count, Math.Clamp(_settings.PlanningVariants / 2 + 1, 2, 8));
        var pick = (int)Math.Floor(Math.Pow(Random.Shared.NextDouble(), 2.4) * top);
        return candidates[Math.Clamp(pick, 0, top - 1)];
    }

    static string NormalizeMetadataField(string? field)
    {
        var raw = (field ?? "").Trim().ToLowerInvariant();
        return raw switch
        {
            "language" or "taal" => "Taal",
            "genre" or "genres" => "Genre",
            "mood" => "Mood",
            "era" or "tijdperk" => "Era",
            "gender" or "stemtype" => "Gender",
            "energy" or "energie" => "Energie",
            "bpm" or "tempo" => "BPM",
            "year" or "jaar" or "releasejaar" => "Jaar",
            "popularity" or "populariteit" => "Populariteit",
            "soundcode" => "Soundcode",
            "category" or "categorie" => "Categorie",
            "type" or "itemtype" => "Type",
            "artiestgroep" or "artistgroup" => "Artiestgroep",
            "titelgroep" or "titlegroup" => "Titelgroep",
            "isrc" => "ISRC",
            "last.fm listeners" or "lastfm listeners" or "listeners" => "Last.fm listeners",
            "last.fm plays" or "lastfm plays" or "playcount" or "scrobbles" => "Last.fm plays",
            "last.fm tags" or "lastfm tags" or "tags" => "Last.fm tags",
            "discogs land" or "discogs country" or "country" or "land" => "Discogs land",
            "discogs label" or "label" => "Discogs label",
            "discogs genre" => "Discogs genre",
            "discogs stijl" or "discogs style" or "style" or "stijl" => "Discogs stijl",
            "duur" or "duur seconden" or "duration" => "Duur seconden",
            "priority" or "prioriteit" => "Prioriteit",
            _ => (field ?? "").Trim()
        };
    }

    static string RuleMetadataField(SchedulerRule rule)
    {
        if (!string.IsNullOrWhiteSpace(rule.MetadataField)) return NormalizeMetadataField(rule.MetadataField);
        return rule.Kind switch
        {
            RuleKind.MaximumSameLanguageInRow or RuleKind.MaximumLanguagePlaysPerHour or RuleKind.MinimumLanguageSeparation => "Taal",
            RuleKind.MaximumSameGenreInRow or RuleKind.MinimumGenreSeparation or RuleKind.MaximumGenrePlaysPerHour => "Genre",
            RuleKind.MinimumMoodSeparation or RuleKind.MaximumSameMoodInRow or RuleKind.MaximumMoodPlaysPerHour => "Mood",
            RuleKind.MinimumEraSeparation or RuleKind.MaximumSameEraInRow or RuleKind.MaximumEraPlaysPerHour => "Era",
            RuleKind.MaximumSameGenderInRow or RuleKind.AvoidSameGenderInRow or RuleKind.MaximumGenderPlaysPerHour => "Gender",
            RuleKind.MaximumSameEnergyInRow or RuleKind.MaximumEnergyPlaysPerHour or RuleKind.MinimumEnergy or RuleKind.MaximumEnergy or RuleKind.EnergyTarget => "Energie",
            RuleKind.MaximumSameTempoInRow or RuleKind.MinimumBpm or RuleKind.MaximumBpm or RuleKind.BpmTarget => "BPM",
            RuleKind.MinimumYear or RuleKind.MaximumYear => "Jaar",
            RuleKind.MinimumPopularity or RuleKind.MaximumPopularity or RuleKind.PopularityTarget or RuleKind.MaximumPopularSongsPerHour => "Populariteit",
            RuleKind.MinimumSoundCodeSeparation or RuleKind.MaximumSameSoundCodeInRow or RuleKind.MaximumSoundCodePlaysPerHour => "Soundcode",
            RuleKind.MinimumLastFmListeners or RuleKind.MaximumLastFmListeners => "Last.fm listeners",
            RuleKind.MinimumLastFmPlayCount or RuleKind.MaximumLastFmPlayCount => "Last.fm plays",
            RuleKind.MaximumDiscogsCountryPlaysPerHour => "Discogs land",
            RuleKind.MaximumDiscogsLabelPlaysPerHour => "Discogs label",
            RuleKind.MaximumLastFmTagPlaysPerHour => "Last.fm tags",
            RuleKind.MaximumDiscogsStylePlaysPerHour => "Discogs stijl",
            _ => ""
        };
    }

    static string SongMetadataText(Song song, string? field)
    {
        return NormalizeMetadataField(field) switch
        {
            "Taal" => song.Language ?? "",
            "Genre" => song.CombinedGenres,
            "Mood" => song.Mood ?? "",
            "Era" => song.EffectiveEra,
            "Gender" => song.Gender ?? "",
            "Soundcode" => song.SoundCode ?? "",
            "Categorie" => song.Category ?? "",
            "Type" => song.ItemType ?? "",
            "Artiestgroep" => song.ArtistGroup ?? "",
            "Titelgroep" => song.TitleGroup ?? "",
            "ISRC" => !string.IsNullOrWhiteSpace(song.Isrc) ? song.Isrc : song.SpotifyIsrc,
            "Last.fm tags" => song.LastFmTags ?? "",
            "Discogs land" => song.DiscogsCountry ?? "",
            "Discogs label" => song.DiscogsLabel ?? "",
            "Discogs genre" => song.DiscogsGenres ?? "",
            "Discogs stijl" => song.DiscogsStyles ?? "",
            _ => ""
        };
    }

    static double? SongMetadataNumber(Song song, string? field)
    {
        return NormalizeMetadataField(field) switch
        {
            "Energie" => song.Energy,
            "BPM" => song.Bpm > 0 ? song.Bpm : null,
            "Jaar" => song.Year > 0 ? song.Year : null,
            "Populariteit" => song.PopularityScore,
            "Last.fm listeners" => song.LastFmListeners,
            "Last.fm plays" => song.LastFmPlayCount,
            "Duur seconden" => song.Duration.TotalSeconds,
            "Prioriteit" => song.Priority,
            _ => null
        };
    }

    // 1.4.49: metadatawaarden worden tijdens een weekplanning zeer vaak met elkaar
    // vergeleken. Tokeniseren en HashSets bouwen in iedere kandidaatregel veroorzaakte
    // een sterke groei vanaf dag 2. De tokenisatie is uitsluitend afhankelijk van veld +
    // tekst en kan dus veilig worden hergebruikt zonder één planningsregel te veranderen.
    static readonly ConcurrentDictionary<string, string[]> MetadataTokenCache = new(StringComparer.Ordinal);

    static IReadOnlyList<string> MetadataTokens(string? value, string field)
    {
        var raw = value ?? "";
        if (string.IsNullOrWhiteSpace(raw)) return Array.Empty<string>();
        var normalizedField = NormalizeMetadataField(field);
        var key = normalizedField + "\\u001f" + raw;
        return MetadataTokenCache.GetOrAdd(key, _ =>
        {
            var tokens = raw.Split(new[] { ',', ';', '|', '/' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (tokens.Length == 0 && !string.IsNullOrWhiteSpace(raw)) tokens = new[] { raw.Trim() };
            return tokens
                .Select(x => normalizedField == "Taal" ? Song.NormalizeLanguageToken(x) : x.Trim().ToLowerInvariant())
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
        });
    }

    static bool MetadataTextMatches(Song song, string field, string? wanted)
    {
        var source = SongMetadataText(song, field);
        if (string.IsNullOrWhiteSpace(source)) return false;
        if (string.IsNullOrWhiteSpace(wanted)) return true;
        var targetTokens = MetadataTokens(wanted, field);
        var sourceTokens = MetadataTokens(source, field);
        if (targetTokens.Count == 0) return false;
        for (var i = 0; i < targetTokens.Count; i++)
            for (var j = 0; j < sourceTokens.Count; j++)
            {
                var target = targetTokens[i];
                var sourceToken = sourceTokens[j];
                if (sourceToken.Equals(target, StringComparison.OrdinalIgnoreCase)
                    || sourceToken.Contains(target, StringComparison.OrdinalIgnoreCase)
                    || target.Contains(sourceToken, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
        return false;
    }

    static bool SameMetadataValue(Song left, Song right, string field, string? qualifier = null)
    {
        if (!string.IsNullOrWhiteSpace(qualifier))
            return MetadataTextMatches(left, field, qualifier) && MetadataTextMatches(right, field, qualifier);
        var a = MetadataTokens(SongMetadataText(left, field), field);
        var b = MetadataTokens(SongMetadataText(right, field), field);
        if (a.Count == 0 || b.Count == 0) return false;
        for (var i = 0; i < a.Count; i++)
            for (var j = 0; j < b.Count; j++)
                if (string.Equals(a[i], b[j], StringComparison.OrdinalIgnoreCase))
                    return true;
        return false;
    }

    Song? CachedSong(long? songId)
    {
        if (!songId.HasValue) return null;
        if (_songById.TryGetValue(songId.Value, out var indexed)) return indexed;
        // Fallback voor een uitzonderlijke edit vóór RebuildDatabaseIndexes is aangeroepen.
        return _songs.FirstOrDefault(x => x.Id == songId.Value);
    }

    bool IsPlannedMusicItem(PlaylistItem item)
    {
        var linkedSong = CachedSong(item.SongId);
        if (linkedSong is not null) return IsMusicItemType(linkedSong.ItemType);
        return IsMusicItemType(item.Type);
    }

    bool PlannedMusicHasArtist(PlaylistItem item, string? artist)
        => IsPlannedMusicItem(item) && ArtistIdentityService.Overlaps(item.Artist, artist);

    DateTime? LatestArtistHistoryBefore(Song song, DateTime when, string stationName)
    {
        var participantKeys = ArtistIdentityService.ParticipantKeys(song.Artist);
        if (participantKeys.Count == 0) return null;

        DateTime? latest = null;
        foreach (var participant in participantKeys)
        {
            if (!_artistHistoryIndex.TryGetValue(participant, out var history)) continue;
            for (var i = history.Count - 1; i >= 0; i--)
            {
                var occurrence = history[i];
                if (occurrence.When >= when) continue;
                if (stationName != "Alle zenders" && !occurrence.Station.Equals(stationName, StringComparison.OrdinalIgnoreCase)) continue;
                if (!latest.HasValue || occurrence.When > latest.Value) latest = occurrence.When;
                break; // lijst staat oplopend; dit is de nieuwste passende occurrence voor deze participant
            }
        }
        return latest;
    }

    List<(PlaylistItem Item, Song Song)> PreviousMusicSongs(IReadOnlyList<PlaylistItem> previous)
    {
        return previous.Where(x => x.SongId.HasValue)
            .Select(x => (Item: x, Song: CachedSong(x.SongId)))
            .Where(x => x.Song is not null && IsMusicItemType(x.Song.ItemType))
            .Select(x => (x.Item, x.Song!)).OrderBy(x => x.Item.Start).ToList();
    }

    PlanningFastSnapshot BuildPlanningFastSnapshot(IReadOnlyList<PlaylistItem> previous, IReadOnlyList<(PlaylistItem Item, Song Song)> previousMusic, DateTime when)
    {
        var snapshot = new PlanningFastSnapshot { Previous = previous, PreviousMusic = previousMusic, When = when };
        foreach (var item in previous)
        {
            if (!item.SongId.HasValue) continue;
            if (!snapshot.BySong.TryGetValue(item.SongId.Value, out var items))
            {
                items = new List<PlaylistItem>();
                snapshot.BySong[item.SongId.Value] = items;
            }
            items.Add(item);
        }

        var hourStart = when.Date.AddHours(when.Hour);
        var hourEnd = hourStart.AddHours(1);
        foreach (var pair in previousMusic)
        {
            var item = pair.Item;
            var song = pair.Song;
            var artistCredit = string.IsNullOrWhiteSpace(item.Artist) ? song.Artist : item.Artist;
            foreach (var participant in ArtistIdentityService.ParticipantKeys(artistCredit))
            {
                if (!snapshot.LatestArtist.TryGetValue(participant, out var last) || item.Start > last)
                    snapshot.LatestArtist[participant] = item.Start;
                if (item.Start >= hourStart && item.Start < hourEnd)
                {
                    if (!snapshot.ArtistItemsThisHour.TryGetValue(participant, out var artistItems))
                    {
                        artistItems = new HashSet<PlaylistItem>();
                        snapshot.ArtistItemsThisHour[participant] = artistItems;
                    }
                    artistItems.Add(item);
                }
            }

            if (!string.IsNullOrWhiteSpace(song.ArtistGroup) &&
                (!snapshot.LatestArtistGroup.TryGetValue(song.ArtistGroup, out var artistGroupLast) || item.Start > artistGroupLast))
                snapshot.LatestArtistGroup[song.ArtistGroup] = item.Start;
            if (!string.IsNullOrWhiteSpace(song.TitleGroup) &&
                (!snapshot.LatestTitleGroup.TryGetValue(song.TitleGroup, out var titleGroupLast) || item.Start > titleGroupLast))
                snapshot.LatestTitleGroup[song.TitleGroup] = item.Start;
        }

        snapshot.ThisHourMusic = previousMusic
            .Where(x => x.Item.Start >= hourStart && x.Item.Start < hourEnd)
            .ToList();
        return snapshot;
    }

    static bool IsMetadataSchedulingRule(RuleKind kind) => kind is
        RuleKind.MaximumSameLanguageInRow or RuleKind.MaximumLanguagePlaysPerHour or RuleKind.MinimumLanguageSeparation or
        RuleKind.MinimumGenreSeparation or RuleKind.MinimumMoodSeparation or RuleKind.MinimumEraSeparation or RuleKind.MinimumSoundCodeSeparation or
        RuleKind.MaximumSameGenderInRow or RuleKind.AvoidSameGenderInRow or RuleKind.MaximumSameEnergyInRow or RuleKind.MaximumSameTempoInRow or
        RuleKind.MaximumSameEraInRow or RuleKind.MaximumSameGenreInRow or RuleKind.MaximumSameMoodInRow or RuleKind.MaximumSameSoundCodeInRow or
        RuleKind.MaximumGenrePlaysPerHour or RuleKind.MaximumMoodPlaysPerHour or RuleKind.MaximumEraPlaysPerHour or RuleKind.MaximumGenderPlaysPerHour or
        RuleKind.MaximumEnergyPlaysPerHour or RuleKind.MaximumSoundCodePlaysPerHour or RuleKind.MaximumCategoryPlaysPerHour or
        RuleKind.MinimumBpm or RuleKind.MaximumBpm or RuleKind.MinimumEnergy or RuleKind.MaximumEnergy or RuleKind.MinimumYear or RuleKind.MaximumYear or
        RuleKind.MinimumPopularity or RuleKind.MaximumPopularity or RuleKind.MinimumLastFmListeners or RuleKind.MaximumLastFmListeners or
        RuleKind.MinimumLastFmPlayCount or RuleKind.MaximumLastFmPlayCount or RuleKind.MaximumPopularSongsPerHour or RuleKind.MaximumSlowSongsPerHour or
        RuleKind.MaximumNewSongsPerHour or RuleKind.RequireMetadataValue or RuleKind.ExcludeMetadataValue or RuleKind.MetadataNumericMinimum or
        RuleKind.MetadataNumericMaximum or RuleKind.MaximumMetadataValueInRow or RuleKind.MaximumMetadataValuePerHour or
        RuleKind.MinimumMetadataValueSeparation or RuleKind.MaximumDiscogsCountryPlaysPerHour or RuleKind.MaximumDiscogsLabelPlaysPerHour or
        RuleKind.MaximumLastFmTagPlaysPerHour or RuleKind.MaximumDiscogsStylePlaysPerHour;

    bool MetadataRuleViolates(SchedulerRule rule, Song song, DateTime when, IReadOnlyList<PlaylistItem> previous, IReadOnlyList<(PlaylistItem Item, Song Song)>? priorMusic = null, PlanningFastSnapshot? fastSnapshot = null)
    {
        if (!IsMetadataSchedulingRule(rule.Kind)) return false;
        var field = RuleMetadataField(rule);
        var qualifier = rule.Qualifier?.Trim() ?? "";
        var priorSongs = fastSnapshot?.PreviousMusic ?? priorMusic ?? PreviousMusicSongs(previous);
        var hourStart = when.Date.AddHours(when.Hour);
        var thisHour = fastSnapshot?.ThisHourMusic ?? priorSongs.Where(x => x.Item.Start >= hourStart && x.Item.Start < hourStart.AddHours(1)).ToList();

        bool MaxInRow(string targetField, int maximum, string? target = null)
        {
            if (maximum <= 0 || priorSongs.Count < maximum) return false;
            if (!string.IsNullOrWhiteSpace(target) && !MetadataTextMatches(song, targetField, target)) return false;
            for (var offset = 1; offset <= maximum; offset++)
                if (!SameMetadataValue(priorSongs[^offset].Song, song, targetField, target)) return false;
            return true;
        }
        bool MaxPerHour(string targetField, int maximum, string? target = null)
        {
            if (maximum <= 0) return false;
            if (!string.IsNullOrWhiteSpace(target) && !MetadataTextMatches(song, targetField, target)) return false;
            if (string.IsNullOrWhiteSpace(target) && string.IsNullOrWhiteSpace(SongMetadataText(song, targetField))) return false;
            return thisHour.Count(x => SameMetadataValue(x.Song, song, targetField, target)) >= maximum;
        }
        bool MinimumSeparation(string targetField, int minutes, string? target = null)
        {
            if (minutes <= 0) return false;
            if (!string.IsNullOrWhiteSpace(target) && !MetadataTextMatches(song, targetField, target)) return false;
            for (var i = priorSongs.Count - 1; i >= 0; i--)
            {
                var prior = priorSongs[i];
                var delta = (when - prior.Item.Start).TotalMinutes;
                if (delta >= minutes) break;
                if (delta >= 0 && SameMetadataValue(prior.Song, song, targetField, target)) return true;
            }
            return false;
        }
        bool NumericBelow(string targetField, double minimum)
        {
            var value = SongMetadataNumber(song, targetField);
            return !value.HasValue || value.Value < minimum;
        }
        bool NumericAbove(string targetField, double maximum)
        {
            var value = SongMetadataNumber(song, targetField);
            return !value.HasValue || value.Value > maximum;
        }

        switch (rule.Kind)
        {
            case RuleKind.MaximumSameLanguageInRow: return MaxInRow("Taal", Math.Max(1, rule.Value), qualifier);
            case RuleKind.MaximumLanguagePlaysPerHour: return MaxPerHour("Taal", rule.Value, qualifier);
            case RuleKind.MinimumLanguageSeparation: return MinimumSeparation("Taal", rule.Value, qualifier);
            case RuleKind.MinimumGenreSeparation: return MinimumSeparation("Genre", rule.Value, qualifier);
            case RuleKind.MinimumMoodSeparation: return MinimumSeparation("Mood", rule.Value, qualifier);
            case RuleKind.MinimumEraSeparation: return MinimumSeparation("Era", rule.Value, qualifier);
            case RuleKind.MinimumSoundCodeSeparation: return MinimumSeparation("Soundcode", rule.Value, qualifier);
            case RuleKind.MaximumSameGenderInRow: return MaxInRow("Gender", Math.Max(1, rule.Value), qualifier);
            case RuleKind.AvoidSameGenderInRow: return MaxInRow("Gender", 1, qualifier);
            case RuleKind.MaximumSameEnergyInRow:
                {
                    var value = qualifier.Length > 0 && int.TryParse(qualifier, out var q) ? q : song.Energy;
                    if (song.Energy != value) return false;
                    var maximum = Math.Max(1, rule.Value);
                    if (priorSongs.Count < maximum) return false;
                    for (var offset = 1; offset <= maximum; offset++)
                        if (priorSongs[^offset].Song.Energy != value) return false;
                    return true;
                }
            case RuleKind.MaximumSameTempoInRow:
                {
                    if (song.Bpm <= 0) return false;
                    var maximum = Math.Max(1, rule.Value);
                    if (priorSongs.Count < maximum) return false;
                    var tolerance = Math.Max(2, rule.SecondaryValue == 0 ? 3 : rule.SecondaryValue);
                    for (var offset = 1; offset <= maximum; offset++)
                    {
                        var bpm = priorSongs[^offset].Song.Bpm;
                        if (bpm <= 0 || Math.Abs(bpm - song.Bpm) > tolerance) return false;
                    }
                    return true;
                }
            case RuleKind.MaximumSameEraInRow: return MaxInRow("Era", Math.Max(1, rule.Value), qualifier);
            case RuleKind.MaximumSameGenreInRow: return MaxInRow("Genre", Math.Max(1, rule.Value), qualifier);
            case RuleKind.MaximumSameMoodInRow: return MaxInRow("Mood", Math.Max(1, rule.Value), qualifier);
            case RuleKind.MaximumSameSoundCodeInRow: return MaxInRow("Soundcode", Math.Max(1, rule.Value), qualifier);
            case RuleKind.MaximumGenrePlaysPerHour: return MaxPerHour("Genre", rule.Value, qualifier);
            case RuleKind.MaximumMoodPlaysPerHour: return MaxPerHour("Mood", rule.Value, qualifier);
            case RuleKind.MaximumEraPlaysPerHour: return MaxPerHour("Era", rule.Value, qualifier);
            case RuleKind.MaximumGenderPlaysPerHour: return MaxPerHour("Gender", rule.Value, qualifier);
            case RuleKind.MaximumEnergyPlaysPerHour:
                {
                    var target = qualifier.Length > 0 && int.TryParse(qualifier, out var q) ? q : song.Energy;
                    if (song.Energy != target) return false;
                    return thisHour.Count(x => x.Song.Energy == target) >= rule.Value;
                }
            case RuleKind.MaximumSoundCodePlaysPerHour: return MaxPerHour("Soundcode", rule.Value, qualifier);
            case RuleKind.MaximumCategoryPlaysPerHour: return MaxPerHour("Categorie", rule.Value, qualifier);
            case RuleKind.MinimumBpm: return NumericBelow("BPM", rule.Value);
            case RuleKind.MaximumBpm: return NumericAbove("BPM", rule.Value);
            case RuleKind.MinimumEnergy: return NumericBelow("Energie", rule.Value);
            case RuleKind.MaximumEnergy: return NumericAbove("Energie", rule.Value);
            case RuleKind.MinimumYear: return NumericBelow("Jaar", rule.Value);
            case RuleKind.MaximumYear: return NumericAbove("Jaar", rule.Value);
            case RuleKind.MinimumPopularity: return NumericBelow("Populariteit", rule.Value);
            case RuleKind.MaximumPopularity: return NumericAbove("Populariteit", rule.Value);
            case RuleKind.MinimumLastFmListeners: return NumericBelow("Last.fm listeners", rule.Value);
            case RuleKind.MaximumLastFmListeners: return NumericAbove("Last.fm listeners", rule.Value);
            case RuleKind.MinimumLastFmPlayCount: return NumericBelow("Last.fm plays", rule.Value);
            case RuleKind.MaximumLastFmPlayCount: return NumericAbove("Last.fm plays", rule.Value);
            case RuleKind.MaximumPopularSongsPerHour:
                {
                    var threshold = rule.SecondaryValue > 0 ? rule.SecondaryValue : 70;
                    if (song.PopularityScore < threshold) return false;
                    return thisHour.Count(x => x.Song.PopularityScore >= threshold) >= rule.Value;
                }
            case RuleKind.MaximumSlowSongsPerHour:
                {
                    var threshold = rule.SecondaryValue > 0 ? rule.SecondaryValue : 105;
                    if (song.Bpm <= 0 || song.Bpm > threshold) return false;
                    return thisHour.Count(x => x.Song.Bpm > 0 && x.Song.Bpm <= threshold) >= rule.Value;
                }
            case RuleKind.MaximumNewSongsPerHour:
                {
                    var yearsBack = Math.Max(0, rule.SecondaryValue == 0 ? 1 : rule.SecondaryValue);
                    var thresholdYear = when.Year - yearsBack;
                    if (song.Year <= 0 || song.Year < thresholdYear) return false;
                    return thisHour.Count(x => x.Song.Year >= thresholdYear) >= rule.Value;
                }
            case RuleKind.RequireMetadataValue:
                return string.IsNullOrWhiteSpace(field) || string.IsNullOrWhiteSpace(qualifier) || !MetadataTextMatches(song, field, qualifier);
            case RuleKind.ExcludeMetadataValue:
                return !string.IsNullOrWhiteSpace(field) && !string.IsNullOrWhiteSpace(qualifier) && MetadataTextMatches(song, field, qualifier);
            case RuleKind.MetadataNumericMinimum:
                return string.IsNullOrWhiteSpace(field) || NumericBelow(field, rule.Value);
            case RuleKind.MetadataNumericMaximum:
                return string.IsNullOrWhiteSpace(field) || NumericAbove(field, rule.Value);
            case RuleKind.MaximumMetadataValueInRow: return !string.IsNullOrWhiteSpace(field) && MaxInRow(field, Math.Max(1, rule.Value), qualifier);
            case RuleKind.MaximumMetadataValuePerHour: return !string.IsNullOrWhiteSpace(field) && MaxPerHour(field, rule.Value, qualifier);
            case RuleKind.MinimumMetadataValueSeparation: return !string.IsNullOrWhiteSpace(field) && MinimumSeparation(field, rule.Value, qualifier);
            case RuleKind.MaximumDiscogsCountryPlaysPerHour: return MaxPerHour("Discogs land", rule.Value, qualifier);
            case RuleKind.MaximumDiscogsLabelPlaysPerHour: return MaxPerHour("Discogs label", rule.Value, qualifier);
            case RuleKind.MaximumLastFmTagPlaysPerHour: return MaxPerHour("Last.fm tags", rule.Value, qualifier);
            case RuleKind.MaximumDiscogsStylePlaysPerHour: return MaxPerHour("Discogs stijl", rule.Value, qualifier);
            default: return false;
        }
    }

    string MetadataRuleViolationText(SchedulerRule rule, Song song)
    {
        var field = RuleMetadataField(rule);
        var qualifier = string.IsNullOrWhiteSpace(rule.Qualifier) ? "kandidaatwaarde" : rule.Qualifier;
        return $"{rule.Name}: metadataregel geblokkeerd • veld {(string.IsNullOrWhiteSpace(field) ? rule.Kind.ToString() : field)} • kenmerk {qualifier} • waarde {rule.Value}" + (rule.SecondaryValue != 0 ? $" • tweede waarde {rule.SecondaryValue}" : "");
    }

    IEnumerable<SchedulerRule> ActiveRules(DateTime when, Song? song = null, string? stationName = null, HourBlock? currentHour = null, IReadOnlyList<(SchedulerRule Rule, int Depth)>? flattenedRulesSnapshot = null)
    {
        stationName ??= currentHour?.Station ?? "Alle zenders";
        var flattened = flattenedRulesSnapshot ?? _ruleGroups.SelectMany(g => FlattenRuleGroupWithDepth(g, 0)).ToList();
        var candidates = flattened
            .Where(x => x.Rule.Enabled && RuleStationLinkMatches170(x.Rule, stationName) && x.Rule.AppliesAt(when) && (song is null || x.Rule.AppliesToItemType(song.ItemType)) && (song is null || ItemTypeProfileAllowsRule(x.Rule, song)) && RuleScopeMatches(x.Rule, song, stationName, currentHour))
            .ToList();

        // Zelfde regeltype: de meest specifieke scope wint. Binnen dezelfde specificiteit
        // blijft een onbreekbare/strengere regel behouden. Verschillende regeltypes stapelen.
        foreach (var group in candidates.GroupBy(x => new
        {
            x.Rule.Kind,
            Qualifier = (x.Rule.Qualifier ?? "").Trim().ToLowerInvariant(),
            MetadataField = NormalizeMetadataField(x.Rule.MetadataField).ToLowerInvariant()
        }))
        {
            var maxSpecificity = group.Max(x => RuleSpecificity(x.Rule.Scope) + x.Depth + RuleStationSpecificity170(x.Rule));
            var selected = group.Where(x => RuleSpecificity(x.Rule.Scope) + x.Depth + RuleStationSpecificity170(x.Rule) == maxSpecificity).Select(x => x.Rule).ToList();
            if (selected.Count == 1) { yield return selected[0]; continue; }
            var hard = selected.Where(x => x.HardRule).ToList();
            var pool = hard.Count > 0 ? hard : selected;
            SchedulerRule chosen;
            if (IsMinimumRule(group.Key.Kind)) chosen = pool.OrderByDescending(x => x.Value).ThenByDescending(x => x.Penalty).First();
            else if (IsMaximumRule(group.Key.Kind)) chosen = pool.Where(x => x.Value > 0).OrderBy(x => x.Value).ThenByDescending(x => x.Penalty).FirstOrDefault() ?? pool.OrderByDescending(x => x.Penalty).First();
            else chosen = pool.OrderByDescending(x => x.HardRule).ThenByDescending(x => x.Penalty).First();
            yield return chosen;
        }
    }
    static IEnumerable<(SchedulerRule Rule, int Depth)> FlattenRuleGroupWithDepth(RuleTreeItem group, int depth)
    {
        foreach (var r in group.Rules) yield return (r, depth);
        foreach (var child in group.Children) foreach (var r in FlattenRuleGroupWithDepth(child, depth + 1)) yield return r;
    }
    static bool IsMinimumRule(RuleKind kind) => kind.ToString().StartsWith("Minimum", StringComparison.Ordinal) || kind is RuleKind.EnergyTarget or RuleKind.MetadataNumericMinimum;
    static bool IsMaximumRule(RuleKind kind) => kind.ToString().StartsWith("Maximum", StringComparison.Ordinal) || kind is RuleKind.MetadataNumericMaximum;
    static int RuleSpecificity(RuleScope scope) => scope switch { RuleScope.Song => 60, RuleScope.Folder or RuleScope.Category => 50, RuleScope.MusicBlock => 40, RuleScope.Program => 35, RuleScope.Daypart => 30, RuleScope.Station => 20, _ => 10 };
    bool RuleScopeMatches(SchedulerRule rule, Song? song, string stationName, HourBlock? currentHour)
    {
        var value = rule.ScopeValue?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(value) || value.Equals("Alle", StringComparison.OrdinalIgnoreCase)) return true;
        return rule.Scope switch
        {
            RuleScope.Global => true,
            RuleScope.Station => rule.StationId.HasValue ? true : value.Equals(stationName, StringComparison.OrdinalIgnoreCase),
            RuleScope.Program => currentHour is not null && (value.Equals(currentHour.TemplateName, StringComparison.OrdinalIgnoreCase) || value.Equals(currentHour.MusicTemplateName, StringComparison.OrdinalIgnoreCase)),
            RuleScope.MusicBlock => currentHour is not null && value.Equals(currentHour.MusicTemplateName, StringComparison.OrdinalIgnoreCase),
            RuleScope.Category => song is not null && (song.Category.Equals(value, StringComparison.OrdinalIgnoreCase) || song.AllFolders.Contains(value, StringComparison.OrdinalIgnoreCase)),
            RuleScope.Folder => song is not null && (song.AllFolders.Contains(value, StringComparison.OrdinalIgnoreCase) || song.FolderIdsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Contains(value, StringComparer.OrdinalIgnoreCase)),
            RuleScope.Song => song is not null && (song.Id.ToString() == value || song.Display.Equals(value, StringComparison.OrdinalIgnoreCase)),
            RuleScope.Daypart => true,
            _ => true
        };
    }

    void PreparePeriodHistoryCache(DateTime day)
    {
        _periodHistoryCacheDate = day.Date;
        _periodHistoryByStation.Clear();

        var previousHours = _periodPlans
            .Where(kv => kv.Key < day.Date)
            .OrderBy(kv => kv.Key)
            .SelectMany(kv => kv.Value)
            .ToList();

        foreach (var stationGroup in previousHours.GroupBy(h => h.Station ?? "", StringComparer.OrdinalIgnoreCase))
        {
            var items = stationGroup
                .SelectMany(h => h.Items)
                .GroupBy(x => new { x.SongId, x.Start, x.Type })
                .Select(g => g.First())
                .OrderBy(x => x.Start)
                .ToList();
            _periodHistoryByStation[stationGroup.Key] = items;
        }
    }

    void ClearPeriodHistoryCache()
    {
        _periodHistoryCacheDate = null;
        _periodHistoryByStation.Clear();
    }

    IEnumerable<PlaylistItem> PlannedItemsBefore(DateTime when, string stationName, HourBlock? currentHour)
    {
        if (_buildingPeriod && _periodHistoryCacheDate == when.Date)
        {
            _periodHistoryByStation.TryGetValue(stationName, out var baseItems);
            baseItems ??= new List<PlaylistItem>();

            IEnumerable<PlaylistItem> current = _hours
                .Where(h => h.Station == stationName)
                .SelectMany(h => h.Items)
                .Where(x => x.Start < when);

            // Normaal zit currentHour al in _hours. Alleen losse analyse-/herplanuren
            // moeten apart worden toegevoegd.
            if (currentHour is not null && !_hours.Contains(currentHour))
                current = current.Concat(currentHour.Items.Where(x => x.Start < when));

            var currentItems = current
                .GroupBy(x => new { x.SongId, x.Start, x.Type })
                .Select(g => g.First())
                .OrderBy(x => x.Start);

            // baseItems zijn altijd van een vorige kalenderdag en dus al chronologisch
            // vóór currentItems. Geen globale OrderBy/GroupBy over alle vorige dagen nodig.
            return baseItems.Concat(currentItems);
        }

        var all = _hours.Where(h => h.Station == stationName).SelectMany(h => h.Items).Where(x => x.Start < when);
        if (_periodPlans.Count > 0)
            all = all.Concat(_periodPlans.Where(kv => kv.Key < when.Date).SelectMany(kv => kv.Value).Where(h => h.Station == stationName).SelectMany(h => h.Items).Where(x => x.Start < when));
        if (currentHour is not null && !_hours.Contains(currentHour)) all = all.Concat(currentHour.Items.Where(x => x.Start < when));
        return all.GroupBy(x => new { x.SongId, x.Start, x.Type }).Select(g => g.First()).OrderBy(x => x.Start);
    }

    bool PassesHardRules(Song song, DateTime when, string stationName, HourBlock? currentHour, IReadOnlyList<PlaylistItem>? previousSnapshot = null, IReadOnlyList<(PlaylistItem Item, Song Song)>? previousMusicSnapshot = null, PlanningFastSnapshot? fastSnapshot = null, IReadOnlyList<SchedulerRule>? activeRulesSnapshot = null)
    {
        var previous = fastSnapshot?.Previous ?? previousSnapshot ?? PlannedItemsBefore(when, stationName, currentHour).ToList();

        // 1.4.82 – seizoensplanning is een echte plannerlaag: exclusieve/blokkeerprofielen
        // en optionele uur-/afstandslimieten worden vóór de gewone regels toegepast.
        if (!PassesSeasonalPlanning182(song, when, stationName, previous)) return false;

        // Universele itemplanning (1.4.28) blijft voor muziek altijd actief. Voor imaging
        // bepaalt het aparte 1.4.38-profiel welke eigen itembeperkingen gerespecteerd worden.
        var isMusicItem = IsMusicItemType(song.ItemType);
        if ((isMusicItem || _settings.ImagingRespectItemAvailability)
            && !song.IsAllowedByItemPlanning(when, stationName, currentHour?.TemplateName, currentHour?.MusicTemplateName)) return false;
        if ((isMusicItem || _settings.ImagingRespectItemMinimumRest) && song.PlanningMinimumRestMinutes > 0)
        {
            if ((fastSnapshot?.HasSongWithin(song.Id, when, song.PlanningMinimumRestMinutes)
                 ?? previous.Any(x => x.SongId == song.Id && (when - x.Start).TotalMinutes < song.PlanningMinimumRestMinutes))) return false;
            var lastHistory = song.Occurrences.Where(x => x.Kind == OccurrenceKind.History && (x.Station == stationName || stationName == "Alle zenders") && x.When < when).OrderByDescending(x => x.When).FirstOrDefault();
            if (lastHistory is not null && (when - lastHistory.When).TotalMinutes < song.PlanningMinimumRestMinutes) return false;
        }
        if ((isMusicItem || _settings.ImagingRespectItemMaxPerHour) && song.PlanningMaxPerHour > 0)
        {
            var hourStart = new DateTime(when.Year, when.Month, when.Day, when.Hour, 0, 0, when.Kind);
            var plannedCountThisHour = fastSnapshot?.SongCountThisHour(song.Id, when)
                ?? previous.Count(x => x.SongId == song.Id && x.Start >= hourStart && x.Start < hourStart.AddHours(1));
            if (plannedCountThisHour >= song.PlanningMaxPerHour) return false;
        }

        IReadOnlyList<(PlaylistItem Item, Song Song)>? metadataPrevious = fastSnapshot?.PreviousMusic ?? previousMusicSnapshot;
        foreach (var rule in (activeRulesSnapshot ?? ActiveRules(when, song, stationName, currentHour).ToList()).Where(x => x.HardRule))
        {
            if (IsMetadataSchedulingRule(rule.Kind))
            {
                metadataPrevious ??= PreviousMusicSongs(previous);
                if (MetadataRuleViolates(rule, song, when, previous, metadataPrevious, fastSnapshot)) return false;
            }
            // 1.4.86: alle overige zichtbare catalogusregels krijgen hier hun echte runtime-pad.
            if (RuleRuntimeHardViolation186(rule, song, when, stationName, currentHour, previous, out _)) return false;
            switch (rule.Kind)
            {
                case RuleKind.MinimumTitleSeparation:
                case RuleKind.MinimumSongRest:
                case RuleKind.MinimumTrackSeparationInFolder:
                    if ((fastSnapshot?.HasSongWithin(song.Id, when, rule.Value)
                         ?? previous.Any(x => x.SongId == song.Id && (when - x.Start).TotalMinutes < rule.Value))) return false;
                    var titleHistory = song.Occurrences.Where(x => x.Kind == OccurrenceKind.History && x.When < when && (x.Station == stationName || stationName == "Alle zenders")).OrderByDescending(x => x.When).FirstOrDefault();
                    if (titleHistory is not null && (when - titleHistory.When).TotalMinutes < rule.Value) return false;
                    break;
                case RuleKind.MinimumArtistSeparation:
                    {
                        var plannedConflict = fastSnapshot?.ArtistWithin(song.Artist, when, rule.Value)
                            ?? previous.Any(x => PlannedMusicHasArtist(x, song.Artist) && (when - x.Start).TotalMinutes < rule.Value);
                        if (plannedConflict) return false;
                        var artistHistory = LatestArtistHistoryBefore(song, when, stationName);
                        if (artistHistory.HasValue && (when - artistHistory.Value).TotalMinutes < rule.Value) return false;
                    }
                    break;
                case RuleKind.MinimumArtistGroupSeparation:
                    if (!string.IsNullOrWhiteSpace(song.ArtistGroup) &&
                        (fastSnapshot?.ArtistGroupWithin(song.ArtistGroup, when, rule.Value)
                         ?? previous.Any(x => string.Equals(CachedSong(x.SongId)?.ArtistGroup, song.ArtistGroup, StringComparison.OrdinalIgnoreCase) && (when - x.Start).TotalMinutes < rule.Value))) return false;
                    break;
                case RuleKind.MinimumTitleGroupSeparation:
                    if (!string.IsNullOrWhiteSpace(song.TitleGroup) &&
                        (fastSnapshot?.TitleGroupWithin(song.TitleGroup, when, rule.Value)
                         ?? previous.Any(x => string.Equals(CachedSong(x.SongId)?.TitleGroup, song.TitleGroup, StringComparison.OrdinalIgnoreCase) && (when - x.Start).TotalMinutes < rule.Value))) return false;
                    break;
                case RuleKind.MaximumSameCategoryInRow:
                    if (previous.Reverse<PlaylistItem>().Take(rule.Value).Count(x => x.Category.Equals(song.Category, StringComparison.OrdinalIgnoreCase)) >= rule.Value) return false;
                    break;
                case RuleKind.MaximumArtistPlaysPerHour:
                    if ((fastSnapshot?.ArtistCountThisHour(song.Artist)
                         ?? previous.Count(x => x.Start >= when.Date.AddHours(when.Hour) && PlannedMusicHasArtist(x, song.Artist))) >= rule.Value) return false;
                    break;
                case RuleKind.MaximumPlaysPerDay:
                    if ((fastSnapshot?.SongCountToday(song.Id, when)
                         ?? previous.Count(x => x.Start.Date == when.Date && x.SongId == song.Id)) >= rule.Value) return false;
                    break;
                case RuleKind.MaximumSongDuration:
                    if (song.Duration.TotalSeconds > rule.Value) return false;
                    break;
                case RuleKind.MinimumSongDuration:
                    if (song.Duration.TotalSeconds < rule.Value) return false;
                    break;
                case RuleKind.DaypartRestriction:
                    if (rule.SecondaryValue > 0)
                    {
                        var allowed = rule.Value <= rule.SecondaryValue ? when.Hour >= rule.Value && when.Hour < rule.SecondaryValue : when.Hour >= rule.Value || when.Hour < rule.SecondaryValue;
                        if (!allowed) return false;
                    }
                    break;
                case RuleKind.SlidingDayOffsetWindow:
                    {
                        var windowMinutes = Math.Max(0, rule.Value) * 60.0;
                        if (windowMinutes <= 0) break;
                        var previousDay = when.Date.AddDays(-1);
                        double ClockDistance(DateTime t)
                        {
                            var diff = Math.Abs(when.TimeOfDay.TotalMinutes - t.TimeOfDay.TotalMinutes);
                            return Math.Min(diff, 1440 - diff);
                        }
                        var plannedConflict = previous.Any(x => x.SongId == song.Id && x.Start.Date == previousDay && ClockDistance(x.Start) < windowMinutes);
                        var historyConflict = song.Occurrences.Any(x => x.Kind == OccurrenceKind.History && x.When < when && x.When.Date == previousDay && (stationName == "Alle zenders" || x.Station == stationName) && ClockDistance(x.When) < windowMinutes);
                        if (plannedConflict || historyConflict) return false;
                    }
                    break;
                case RuleKind.PreventDuplicateAudio:
                    if (fastSnapshot?.HasSongEver(song.Id) ?? previous.Any(x => x.SongId == song.Id)) return false;
                    break;
                case RuleKind.SongJourney:
                    {
                        var profile = song.GetProfile(stationName);
                        if (!profile.JourneyEnabled || !profile.JourneyStartDate.HasValue) break;
                        var ageDays = Math.Max(0, (when.Date - profile.JourneyStartDate.Value.Date).Days);
                        int start, end;
                        if (ageDays < Math.Max(1, profile.JourneyDayPhase1)) { start = profile.JourneyPhase1StartHour; end = profile.JourneyPhase1EndHour; }
                        else if (ageDays < Math.Max(profile.JourneyDayPhase1 + 1, profile.JourneyDayPhase2)) { start = profile.JourneyPhase2StartHour; end = profile.JourneyPhase2EndHour; }
                        else break;
                        var allowed = start <= end ? when.Hour >= start && when.Hour < end : when.Hour >= start || when.Hour < end;
                        if (!allowed) return false;
                    }
                    break;
                case RuleKind.SameHourOfDayProtection:
                    {
                        var days = Math.Max(1, rule.Value);
                        var tolerance = Math.Max(0, rule.SecondaryValue == 0 ? 30 : rule.SecondaryValue);
                        bool SameHour(DateTime t)
                        {
                            var target = when.TimeOfDay.TotalMinutes;
                            var played = t.TimeOfDay.TotalMinutes;
                            var diff = Math.Abs(target - played);
                            diff = Math.Min(diff, 1440 - diff);
                            return diff <= tolerance;
                        }
                        if (song.Occurrences.Any(x => x.Kind == OccurrenceKind.History && x.When >= when.Date.AddDays(-days) && x.When < when && SameHour(x.When))) return false;
                        var plannedSameSongForClock = fastSnapshot?.ItemsForSong(song.Id) ?? previous.Where(x => x.SongId == song.Id).ToList();
                        if (plannedSameSongForClock.Any(x => x.Start >= when.Date.AddDays(-days) && SameHour(x.Start))) return false;
                    }
                    break;
            }
        }
        return isMusicItem || _settings.ImagingRespectItemAvailability ? song.IsAllowedAt(when.Hour) : true;
    }

    double ScoreSong(Song s, DateTime when, string stationName, HourBlock? currentHour = null, IReadOnlyList<PlaylistItem>? previousSnapshot = null, MusicBlockPosition? planningPosition = null, string? planningContext = null, IReadOnlyList<(PlaylistItem Item, Song Song)>? previousMusicSnapshot = null, PlanningFastSnapshot? fastSnapshot = null, IReadOnlyList<SchedulerRule>? activeRulesSnapshot = null)
    {
        var station = StationSettings(stationName);
        var isMusicItem = IsMusicItemType(s.ItemType);
        var useRotationDemand = isMusicItem ? _settings.MusicApplyRotationExposureRules : _settings.ImagingApplyRotationExposureRules;
        var useMetadataFlow = isMusicItem ? _settings.MusicApplyMetadataFlowRules : _settings.ImagingApplyMetadataFlowRules;
        var profile = useRotationDemand ? s.GetProfile(stationName) : null;
        var target = useRotationDemand ? Math.Max(15, profile!.TargetRotationMinutes > 0 ? profile.TargetRotationMinutes : station.DefaultTargetRotationMinutes) : 240;
        var minimum = useRotationDemand ? Math.Max(0, profile!.MinimumRotationMinutes > 0 ? profile.MinimumRotationMinutes : station.DefaultMinimumRotationMinutes) : 0;
        var maximum = useRotationDemand ? Math.Max(target, profile!.MaximumRotationMinutes > 0 ? profile.MaximumRotationMinutes : station.DefaultMaximumRotationMinutes) : target;
        double score = (profile?.Priority ?? s.Priority) + (useMetadataFlow ? (profile?.Energy ?? s.Energy) * 3 : 0);
        // 100 = neutraal. Hogere/lage itemgewichten beïnvloeden de ranking zonder harde regels te omzeilen.
        score += (Math.Clamp(s.PlanningWeight, 0, 1000) - 100) * 0.12;
        // 1.4.82 – actieve seizoenen verhogen/verlagen alleen de kandidaatvoorkeur.
        // Harde seizoensgrenzen worden hierboven in PassesSeasonalPlanning182 bewaakt.
        score += SeasonalScoreAdjustment182(s, when, stationName);
        var history = s.Occurrences
            .Where(x => x.Kind == OccurrenceKind.History && (stationName == "Alle zenders" || x.Station == stationName))
            .OrderByDescending(x => x.When).ToList();
        var last = history.FirstOrDefault()?.When;
        var previous = fastSnapshot?.Previous ?? previousSnapshot ?? PlannedItemsBefore(when, stationName, currentHour).ToList();
        var plannedSameSong = fastSnapshot is not null
            ? fastSnapshot.ItemsForSong(s.Id).OrderByDescending(x => x.Start).ToList()
            : previous.Where(x => x.SongId == s.Id).OrderByDescending(x => x.Start).ToList();
        var effectiveLast = new[] { last, plannedSameSong.FirstOrDefault()?.Start }.Where(x => x.HasValue).Select(x => x!.Value).OrderByDescending(x => x).FirstOrDefault();
        var hasLast = last.HasValue || plannedSameSong.Count > 0;

        // Positiebalans: dezelfde song mag niet telkens in hetzelfde template-slot of
        // direct na een reclameblok terugkomen. Dit is bewust een score/voorkeur en geen
        // harde blokkade, zodat kleine categorieën nog altijd planbaar blijven.
        if (planningPosition is not null)
        {
            var recent = plannedSameSong.Where(x => x.Start >= when.AddDays(-7)).ToList();
            var sameSlot = recent.Count(x => x.PlanningBlockNumber == planningPosition.BlockNumber
                && x.PlanningPositionOrder == planningPosition.Order && x.PlanningPositionOrder > 0);
            score -= sameSlot * 52;
            var context = planningContext ?? "";
            if (!string.IsNullOrWhiteSpace(context) && !context.Equals("Normal", StringComparison.OrdinalIgnoreCase))
            {
                var sameContext = recent.Count(x => x.PlanningContext.Equals(context, StringComparison.OrdinalIgnoreCase));
                score -= sameContext * (context.Equals("AfterAdvertising", StringComparison.OrdinalIgnoreCase) ? 85 : 38);
            }
            // Kleine dag-/slotfase zodat gelijke kandidaten niet iedere dag op exact dezelfde
            // structurele plaats blijven winnen.
            score += (StablePlanningFraction(s.Id, when.Date, stationName, planningPosition.BlockNumber * 1000 + planningPosition.Order) - 0.5) * 14;
        }

        if (useRotationDemand)
        {
            if (!hasLast) score += 75;
            else
            {
                var rest = Math.Max(0, (when - effectiveLast).TotalMinutes);
                // Geen vaste carrousel: elke song krijgt een vloeiende demand-curve rond zijn eigen doelrotatie.
                var dueRatio = rest / target;
                score += Math.Clamp((dueRatio - 0.55) * 80.0, -90, 115);
                if (rest < minimum) score -= 180 * (1.0 - rest / Math.Max(1, minimum));
                if (rest > maximum) score += Math.Min(80, (rest - maximum) / Math.Max(30, target) * 35);
            }
        }

        if (useRotationDemand && station.BalancedRotationEnabled)
        {
            // Exposurebalans: songs uit een grote recurrentmap hoeven niet allemaal eerst één keer te passeren,
            // maar veel vaker gebruikte songs krijgen tijdelijk minder vraag.
            var dayStart = when.AddHours(-24);
            var weekStart = when.AddDays(-7);
            var plays24h = history.Count(x => x.When >= dayStart) + plannedSameSong.Count(x => x.Start >= dayStart);
            var plays7d = history.Count(x => x.When >= weekStart) + plannedSameSong.Count(x => x.Start >= weekStart);
            score -= plays24h * 24;
            score -= plays7d * 3.5;

            // Anti-klokcyclus: vermijd dat dezelfde hit elke vier uur en elke dag ongeveer op hetzelfde uur terugkomt.
            if (station.SameHourProtectionDays > 0 && station.SameHourToleranceMinutes > 0)
            {
                var cutoff = when.Date.AddDays(-station.SameHourProtectionDays);
                double ClockDistanceMinutes(DateTime value)
                {
                    var diff = Math.Abs(when.TimeOfDay.TotalMinutes - value.TimeOfDay.TotalMinutes);
                    return Math.Min(diff, 1440 - diff);
                }
                var sameClockCount = history.Count(x => x.When >= cutoff && x.When < when && ClockDistanceMinutes(x.When) <= station.SameHourToleranceMinutes)
                    + plannedSameSong.Count(x => x.Start >= cutoff && ClockDistanceMinutes(x.Start) <= station.SameHourToleranceMinutes);
                score -= sameClockCount * 55;
            }

            // Stabiele dagelijkse faseverschuiving voorkomt dat dezelfde kandidaten steeds in exact dezelfde volgorde winnen.
            var hash = HashCode.Combine(s.Id, stationName.ToUpperInvariant(), when.Date.DayOfYear, when.Year);
            var phase = ((hash & 0x7fffffff) % 10001) / 10000.0 - 0.5;
            score += phase * Math.Clamp(station.RotationRandomnessPercent, 0, 100) * 0.9;
        }

        IReadOnlyList<(PlaylistItem Item, Song Song)>? metadataPrevious = fastSnapshot?.PreviousMusic ?? previousMusicSnapshot;
        var scoreRules186 = activeRulesSnapshot ?? ActiveRules(when, s, stationName, currentHour).ToList();
        // 1.4.86: scoring-/optimumregels uit de volledige zichtbare catalogus worden ook
        // uitgevoerd wanneer hun betekenis een voorkeur i.p.v. een harde blokkering is.
        foreach (var runtimeRule186 in scoreRules186)
            score += RuleRuntimeScoreAdjustment186(runtimeRule186, s, when, stationName, currentHour, previous);

        foreach (var rule in scoreRules186.Where(x => !x.HardRule))
        {
            var penalty = Math.Max(1, rule.Penalty);
            if (IsMetadataSchedulingRule(rule.Kind))
            {
                metadataPrevious ??= PreviousMusicSongs(previous);
                if (MetadataRuleViolates(rule, s, when, previous, metadataPrevious, fastSnapshot))
                {
                    score -= penalty;
                    continue;
                }
            }
            switch (rule.Kind)
            {
                case RuleKind.MinimumArtistSeparation:
                    {
                        var plannedConflict = fastSnapshot?.ArtistWithin(s.Artist, when, rule.Value)
                            ?? previous.Any(x => PlannedMusicHasArtist(x, s.Artist) && (when - x.Start).TotalMinutes < rule.Value);
                        var artistHistory = LatestArtistHistoryBefore(s, when, stationName);
                        if (plannedConflict || (artistHistory.HasValue && (when - artistHistory.Value).TotalMinutes < rule.Value)) score -= penalty;
                    }
                    break;
                case RuleKind.MinimumTitleSeparation:
                    if (fastSnapshot?.HasSongWithin(s.Id, when, rule.Value)
                        ?? previous.Any(x => x.SongId == s.Id && (when - x.Start).TotalMinutes < rule.Value)) score -= penalty;
                    break;
                case RuleKind.MinimumTrackSeparationInFolder:
                    if (fastSnapshot?.HasSongWithin(s.Id, when, rule.Value)
                        ?? previous.Any(x => x.SongId == s.Id && (when - x.Start).TotalMinutes < rule.Value)) score -= penalty;
                    break;
                case RuleKind.MaximumArtistPlaysPerHour:
                    if ((fastSnapshot?.ArtistCountThisHour(s.Artist)
                         ?? previous.Count(x => x.Start >= when.Date.AddHours(when.Hour) && PlannedMusicHasArtist(x, s.Artist))) >= rule.Value) score -= penalty;
                    break;
                case RuleKind.MaximumSameCategoryInRow:
                    if (previous.Reverse<PlaylistItem>().Take(rule.Value).All(x => x.Category.Equals(s.Category, StringComparison.OrdinalIgnoreCase))) score -= penalty;
                    break;
                case RuleKind.EnergyTarget:
                    score -= Math.Abs(s.Energy - rule.Value) * penalty / 5.0;
                    break;
                case RuleKind.PopularityTarget:
                    score -= Math.Abs(s.PopularityScore - rule.Value) * penalty / 100.0;
                    break;
                case RuleKind.BpmTarget:
                    if (s.Bpm > 0) score -= Math.Abs(s.Bpm - rule.Value) * penalty / 40.0;
                    else score -= penalty;
                    break;
                case RuleKind.BpmSegueProtection:
                    var priorSong = previous.LastOrDefault(x => x.SongId.HasValue);
                    var prior = priorSong is null ? null : CachedSong(priorSong.SongId);
                    if (prior is not null && prior.Bpm > 0 && s.Bpm > 0 && Math.Abs(prior.Bpm - s.Bpm) > rule.Value) score -= penalty;
                    break;
                case RuleKind.SlidingDayOffsetWindow:
                    {
                        var windowMinutes = Math.Max(0, rule.Value) * 60.0;
                        if (windowMinutes <= 0) break;
                        var previousDay = when.Date.AddDays(-1);
                        double ClockDistance(DateTime t)
                        {
                            var diff = Math.Abs(when.TimeOfDay.TotalMinutes - t.TimeOfDay.TotalMinutes);
                            return Math.Min(diff, 1440 - diff);
                        }
                        var plannedConflict = previous.Any(x => x.SongId == s.Id && x.Start.Date == previousDay && ClockDistance(x.Start) < windowMinutes);
                        var historyConflict = s.Occurrences.Any(x => x.Kind == OccurrenceKind.History && x.When < when && x.When.Date == previousDay && (stationName == "Alle zenders" || x.Station == stationName) && ClockDistance(x.When) < windowMinutes);
                        if (plannedConflict || historyConflict) score -= penalty;
                    }
                    break;
                case RuleKind.PreferHighestPriority: score += s.Priority * Math.Max(1, rule.Value) / 100.0; break;
                case RuleKind.PreferLeastRested:
                case RuleKind.OptimumSongRest:
                    if (last.HasValue) score += Math.Min(60, (when - last.Value).TotalMinutes / 30.0); break;
                case RuleKind.SongJourney:
                    {
                        var journeyProfile = s.GetProfile(stationName);
                        if (!journeyProfile.JourneyEnabled || !journeyProfile.JourneyStartDate.HasValue) break;
                        var ageDays = Math.Max(0, (when.Date - journeyProfile.JourneyStartDate.Value.Date).Days);
                        var preferredStart = ageDays < journeyProfile.JourneyDayPhase1 ? journeyProfile.JourneyPhase1StartHour : journeyProfile.JourneyPhase2StartHour;
                        var preferredEnd = ageDays < journeyProfile.JourneyDayPhase1 ? journeyProfile.JourneyPhase1EndHour : journeyProfile.JourneyPhase2EndHour;
                        var allowed = preferredStart <= preferredEnd ? when.Hour >= preferredStart && when.Hour < preferredEnd : when.Hour >= preferredStart || when.Hour < preferredEnd;
                        score += allowed ? penalty / 2.0 : -penalty;
                    }
                    break;
                case RuleKind.SameHourOfDayProtection:
                    {
                        var days = Math.Max(1, rule.Value);
                        var tolerance = Math.Max(0, rule.SecondaryValue == 0 ? 30 : rule.SecondaryValue);
                        bool SameHour(DateTime t)
                        {
                            var diff = Math.Abs(when.TimeOfDay.TotalMinutes - t.TimeOfDay.TotalMinutes);
                            diff = Math.Min(diff, 1440 - diff);
                            return diff <= tolerance;
                        }
                        if (s.Occurrences.Any(x => x.Kind == OccurrenceKind.History && x.When >= when.Date.AddDays(-days) && x.When < when && SameHour(x.When))) score -= penalty;
                    }
                    break;
            }
        }
        var liveJitter = Math.Clamp(station.RotationRandomnessPercent, 0, 100) / 100.0 * 3.0;
        return score + Random.Shared.NextDouble() * liveJitter;
    }

    int CountRuleViolations(HourBlock h)
    {
        var count = 0;
        var music = h.Items.Where(x => x.SongId.HasValue).OrderBy(x => x.Start).ToList();
        for (var i = 0; i < music.Count; i++)
        {
            var song = CachedSong(music[i].SongId);
            if (song is not null && !PassesHardRules(song, music[i].Start, h.Station, h)) count++;
        }
        return count;
    }

    IEnumerable<Song> CandidateSongs(MusicBlockPosition p, DateTime when)
    {
        var folderPath = p.IncludeFolders?.Trim() ?? "";
        var requiredFolderId = p.FolderId;

        IEnumerable<Song> source;
        if (requiredFolderId.HasValue && _databaseFolderIdIndex.TryGetValue(requiredFolderId.Value, out var byId))
            source = byId;
        else if (!requiredFolderId.HasValue && !string.IsNullOrWhiteSpace(folderPath) && _databaseFolderIndex.TryGetValue(folderPath, out var byPath))
            source = byPath;
        else
        {
            bool HasFolderId(Song song, long folderId) => !string.IsNullOrWhiteSpace(song.FolderIdsCsv) && song.FolderIdsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Any(token => long.TryParse(token, out var id) && id == folderId);
            bool InExactFolder(Song song)
            {
                if (requiredFolderId.HasValue) return HasFolderId(song, requiredFolderId.Value);
                if (string.IsNullOrWhiteSpace(folderPath)) return false;
                if (song.Category.Equals(folderPath, StringComparison.OrdinalIgnoreCase)) return true;
                return song.AllFolders.Split(" | ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Any(x => x.Equals(folderPath, StringComparison.OrdinalIgnoreCase));
            }
            source = _songs.Where(InExactFolder);
        }

        return source.Where(song => song.Active
            && (string.IsNullOrWhiteSpace(song.ItemType) || song.ItemType.Equals("Muziek", StringComparison.OrdinalIgnoreCase))
            && song.Energy >= p.MinEnergy && song.Energy <= p.MaxEnergy
            && song.Duration.TotalSeconds > 0 && song.Duration.TotalSeconds <= p.MaxDurationSeconds);
    }
    static PlaylistItem Clone(PlaylistItem x) => new() { SongId = x.SongId, Start = x.Start, Type = x.Type, Artist = x.Artist, Title = x.Title, Category = x.Category, Station = x.Station, Source = x.Source, FileName = x.FileName, TrafficBlockNumber = x.TrafficBlockNumber, TemplateAdvertisingBlockNumber = x.TemplateAdvertisingBlockNumber, TrafficBlockStart = x.TrafficBlockStart, TrafficSourceFile = x.TrafficSourceFile, Duration = x.Duration, Locked = x.Locked, Notes = x.Notes, PresenterText = x.PresenterText, DjNotes = x.DjNotes, IntroText = x.IntroText, OutroText = x.OutroText, ListName = x.ListName, ListKey = x.ListKey, ListOrder = x.ListOrder, IsListItem = x.IsListItem, FadeInSeconds = x.FadeInSeconds, FadeOutSeconds = x.FadeOutSeconds, OverlapSeconds = x.OverlapSeconds, StartNextOffsetSeconds = x.StartNextOffsetSeconds, GainDb = x.GainDb, Muted = x.Muted, Solo = x.Solo, TransitionCurve = x.TransitionCurve, IsPlanningError = x.IsPlanningError, ErrorReason = x.ErrorReason, ErrorLocation = x.ErrorLocation, PlanningBlockName = x.PlanningBlockName, PlanningBlockNumber = x.PlanningBlockNumber, PlanningPositionOrder = x.PlanningPositionOrder, PlanningIncludeFolders = x.PlanningIncludeFolders, PlanningContext = x.PlanningContext, ExternalProfileId=x.ExternalProfileId, ExternalKind=x.ExternalKind, ExternalStatus=x.ExternalStatus, ExternalSourceFolder=x.ExternalSourceFolder, ExternalFilePattern=x.ExternalFilePattern, ExternalUseNewestFile=x.ExternalUseNewestFile, ExternalResolveAtPlayout=x.ExternalResolveAtPlayout, ExternalMaxAgeMinutes=x.ExternalMaxAgeMinutes, ExternalPreloadMinutes=x.ExternalPreloadMinutes, ExternalPollSeconds=x.ExternalPollSeconds, ExternalFallbackMode=x.ExternalFallbackMode, ExternalFallbackFileName=x.ExternalFallbackFileName, ExternalDjName=x.ExternalDjName, ExternalRdsText=x.ExternalRdsText, ExternalTargetDate=x.ExternalTargetDate, ExternalExpectedDurationSeconds=x.ExternalExpectedDurationSeconds };
    static int SameTimePlaylistPriority(PlaylistItem item)
    {
        // 1.4.52: de Tune of the Week is een ondeelbaar jingle+song-paar.
        // Bij exact gelijke kloktijden moeten technische/fixed items eerst komen,
        // daarna de exclusieve Tune-jingle, en op de volgende tijd de Tune-song als eerste.
        // Zo kan een Advertising-placeholder met duur 0 nooit visueel tussen de Tune-jingle
        // en de Tune-song terechtkomen.
        // Zero-duration technische/fixed ankers (vooral een lege Advertising-placeholder)
        // moeten vóór het beschermde paar sorteren. In 1.4.89 stond zo'n placeholder op
        // dezelfde tijd NA de TOTW-jingle en dus visueel/operationeel ertussen.
        if (item.Duration <= TimeSpan.Zero && (item.Locked
            || item.Type.Equals("Advertising", StringComparison.OrdinalIgnoreCase)
            || item.Type.Equals("TOTH", StringComparison.OrdinalIgnoreCase)
            || item.Type.Equals("Commando", StringComparison.OrdinalIgnoreCase)
            || item.Source.Contains("Advertising", StringComparison.OrdinalIgnoreCase))) return -300;
        if (item.Source.Equals("Tune of the Week – jingle", StringComparison.OrdinalIgnoreCase)) return -200;
        if (item.Source.Equals("Tune of the Week – song", StringComparison.OrdinalIgnoreCase)) return -100;
        return 0;
    }

    static void SortHour(HourBlock h)
    {
        var sorted = h.Items
            .Select((item, index) => new { item, index })
            .OrderBy(x => x.item.Start)
            .ThenBy(x => SameTimePlaylistPriority(x.item))
            .ThenBy(x => x.index) // stabiele volgorde voor alle overige items
            .Select(x => x.item)
            .ToList();
        h.Items.Clear();
        foreach (var x in sorted) h.Items.Add(x);
    }
    void PlaylistMoveUp_Click(object sender, RoutedEventArgs e) { if (HoursGrid.SelectedItem is not HourBlock h || PlaylistGrid.SelectedItem is not PlaylistItem x) return; var i = h.Items.IndexOf(x); if (i > 0) h.Items.Move(i, i - 1); }
    void PlaylistMoveDown_Click(object sender, RoutedEventArgs e) { if (HoursGrid.SelectedItem is not HourBlock h || PlaylistGrid.SelectedItem is not PlaylistItem x) return; var i = h.Items.IndexOf(x); if (i >= 0 && i < h.Items.Count - 1) h.Items.Move(i, i + 1); }
    void PlaylistLock_Click(object sender, RoutedEventArgs e) { if (PlaylistGrid.SelectedItem is PlaylistItem x) { x.Locked = !x.Locked; PlaylistGrid.Items.Refresh(); } }
    void PlaylistDelete_Click(object sender, RoutedEventArgs e) { if (HoursGrid.SelectedItem is HourBlock h && PlaylistGrid.SelectedItem is PlaylistItem x) h.Items.Remove(x); }
    void ExportDay_Click(object sender, RoutedEventArgs e)
    {
        var folder = string.IsNullOrWhiteSpace(ExportFolderEdit.Text) ? Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory) : ExportFolderEdit.Text; Directory.CreateDirectory(folder); var file = IOPath.Combine(folder, $"{CurrentStation.Replace(' ', '_')}_{PlanningDate:yyyyMMdd}_test.csv");
        File.WriteAllLines(file, new[] { "start;type;artist;title;category;duration;locked;source" }.Concat(_hours.SelectMany(h => h.Items).OrderBy(x => x.Start).Select(x => $"{x.Start:yyyy-MM-dd HH:mm:ss};{x.Type};{x.Artist};{x.Title};{x.Category};{x.DurationText};{x.Locked};{x.Source}"))); StatusText.Text = "Testexport: " + file;
    }

    void AddMusicBlock_Click(object sender, RoutedEventArgs e) { var b = new MusicBlockTemplate { Name = "Nieuw muziekblok", StationName = CurrentStation }; _musicBlocks.Add(b); _musicBlocksDirty = true; MusicBlocksList.SelectedItem = b; RefreshTemplateChoices(); }
    void DuplicateMusicBlock_Click(object sender, RoutedEventArgs e) { if (MusicBlocksList.SelectedItem is not MusicBlockTemplate b) return; var n = new MusicBlockTemplate { Name = b.Name + " kopie", StationName = b.StationName, Description = b.Description }; foreach (var p in b.Positions) n.Positions.Add(new MusicBlockPosition { BlockNumber = p.BlockNumber, FolderId = p.FolderId, Order = p.Order, IncludeFolders = p.IncludeFolders, Weight = p.Weight, MinEnergy = p.MinEnergy, MaxEnergy = p.MaxEnergy, MaxDurationSeconds = p.MaxDurationSeconds, Optional = p.Optional, Notes = p.Notes }); _musicBlocks.Add(n); _musicBlocksDirty = true; MusicBlocksList.SelectedItem = n; RefreshTemplateChoices(); }
    void MusicBlocksList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        CommitGridEditor(MusicPositionsGrid);
        if (MusicBlocksList.SelectedItem is not MusicBlockTemplate b) return;
        MusicBlockNameEdit.Text = b.Name;
        if (MusicBlockOwnerText is not null) MusicBlockOwnerText.Text = $"Bibliotheektemplate • bron/eigenaar: {b.StationName}";
        RefreshMusicBlockPositions();
    }

    void MusicTemplateBlockSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _selectedMusicTemplateBlock = Math.Clamp(MusicTemplateBlockSelector.SelectedIndex + 1, 1, 4);
        RefreshMusicBlockPositions();
    }

    void RefreshMusicBlockPositions()
    {
        if (MusicBlocksList.SelectedItem is not MusicBlockTemplate b) return;
        var view = new ObservableCollection<MusicBlockPosition>(b.Positions.Where(x => x.BlockNumber == _selectedMusicTemplateBlock).OrderBy(x => x.Order));
        MusicPositionsGrid.ItemsSource = view;
        if (MusicTemplateBlockSummary is not null)
            MusicTemplateBlockSummary.Text = string.Join(" • ", Enumerable.Range(1, 4).Select(n => $"Blok {n}: {b.Positions.Count(x => x.BlockNumber == n)}"));
    }
    void MusicBlockNameEdit_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (MusicBlocksList.SelectedItem is not MusicBlockTemplate b) return;
        var newName = MusicBlockNameEdit.Text.Trim();
        if (string.IsNullOrWhiteSpace(newName) || b.Name.Equals(newName, StringComparison.Ordinal)) return;
        var oldName = b.Name;
        b.Name = newName;
        PropagateMusicBlockRename(oldName, newName);
        _musicBlocksDirty = true;
        MusicBlocksList.Items.Refresh();
        RefreshTemplateChoices();
        StatusText.Text = $"Muziekblok hernoemd naar '{newName}' • rooster/playlists zijn direct bijgewerkt • nog opslaan voor blijvende opslag.";
    }
    void AddMusicPosition_Click(object sender, RoutedEventArgs e)
    {
        if (MusicBlocksList.SelectedItem is not MusicBlockTemplate b) return;
        b.Positions.Add(new MusicBlockPosition
        {
            BlockNumber = _selectedMusicTemplateBlock,
            Order = b.Positions.Count(x => x.BlockNumber == _selectedMusicTemplateBlock) + 1,
            IncludeFolders = _folders.OrderBy(x => x.FullPath).Select(x => string.IsNullOrWhiteSpace(x.FullPath) ? x.Name : x.FullPath).FirstOrDefault() ?? ""
        });
        _musicBlocksDirty = true;
        RefreshMusicBlockPositions();
    }
    void DeleteMusicPosition_Click(object sender, RoutedEventArgs e)
    {
        if (MusicBlocksList.SelectedItem is MusicBlockTemplate b && MusicPositionsGrid.SelectedItem is MusicBlockPosition p)
        {
            b.Positions.Remove(p);
            RenumberBlock(b, _selectedMusicTemplateBlock);
            _musicBlocksDirty = true;
            RefreshMusicBlockPositions();
        }
    }
    void MusicPositionUp_Click(object sender, RoutedEventArgs e)
    {
        if (MusicBlocksList.SelectedItem is not MusicBlockTemplate b || MusicPositionsGrid.SelectedItem is not MusicBlockPosition p) return;
        var ordered = b.Positions.Where(x => x.BlockNumber == _selectedMusicTemplateBlock).OrderBy(x => x.Order).ToList();
        var i = ordered.IndexOf(p); if (i <= 0) return;
        (p.Order, ordered[i - 1].Order) = (ordered[i - 1].Order, p.Order);
        _musicBlocksDirty = true;
        RefreshMusicBlockPositions();
    }
    void MusicPositionDown_Click(object sender, RoutedEventArgs e)
    {
        if (MusicBlocksList.SelectedItem is not MusicBlockTemplate b || MusicPositionsGrid.SelectedItem is not MusicBlockPosition p) return;
        var ordered = b.Positions.Where(x => x.BlockNumber == _selectedMusicTemplateBlock).OrderBy(x => x.Order).ToList();
        var i = ordered.IndexOf(p); if (i < 0 || i >= ordered.Count - 1) return;
        (p.Order, ordered[i + 1].Order) = (ordered[i + 1].Order, p.Order);
        _musicBlocksDirty = true;
        RefreshMusicBlockPositions();
    }

    static void RenumberBlock(MusicBlockTemplate block, int blockNumber)
    {
        var n = 1;
        foreach (var position in block.Positions.Where(x => x.BlockNumber == blockNumber).OrderBy(x => x.Order)) position.Order = n++;
    }
    static void Renumber(ObservableCollection<MusicBlockPosition> p) { for (int i = 0; i < p.Count; i++) p[i].Order = i + 1; }
    void PreviewMusicBlock_Click(object sender, RoutedEventArgs e)
    {
        FinishMusicBlockEditor();
        if (MusicBlocksList.SelectedItem is not MusicBlockTemplate b) return;

        var rows = new List<object>();
        var when = PlanningDate.Date.AddHours(12);
        var stationName = CurrentStation;

        foreach (var position in b.Positions
                     .Where(x => x.BlockNumber == _selectedMusicTemplateBlock)
                     .OrderBy(x => x.Order))
        {
            var candidates = BuildCandidatePool(position, when, stationName);
            var song = SelectBestCandidate(candidates, when, stationName);

            rows.Add(new
            {
                position.Order,
                Artist = song?.Artist ?? "—",
                Title = song?.Title ?? "Geen kandidaat",
                Category = song?.Category ?? position.IncludeFolders
            });

            if (song != null) when += song.Duration;
        }

        MusicBlockPreviewGrid.ItemsSource = rows;
    }

    void AddHourTemplate_Click(object sender, RoutedEventArgs e)
    {
        // Een actieve zoekfilter kon het zojuist aangemaakte template meteen verbergen.
        // Maak de filter daarom leeg, herstel de station-view en selecteer het nieuwe item pas daarna.
        if (HourTemplateSearchBox is not null) HourTemplateSearchBox.Text = "";
        HourTemplatesList.ItemsSource = _hourTemplatesStationView;
        var baseName = "Nieuw uurtemplate";
        var name = baseName;
        var suffix = 2;
        while (_hourTemplates.Any(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) name = $"{baseName} {suffix++}";
        var h = new HourTemplateModel { Name = name, StationName = CurrentStation, TargetDurationMinutes = 60, FillToTargetDuration = true, RepeatLastMusicBlock = true };
        _hourTemplates.Add(h);
        _hourTemplatesDirty = true;
        _hourTemplatesStationView?.Refresh();
        RefreshTemplateChoices();
        HourTemplatesList.SelectedItem = h;
        HourTemplatesList.ScrollIntoView(h);
        HourTemplateNameEdit.Focus();
        HourTemplateNameEdit.SelectAll();
        StatusText.Text = $"Nieuw uurtemplate aangemaakt: {h.Name}.";
    }
    void DuplicateHourTemplate_Click(object sender, RoutedEventArgs e) { if (HourTemplatesList.SelectedItem is not HourTemplateModel h) return; var n = new HourTemplateModel { Name = h.Name + " kopie", StationName = h.StationName, TargetDurationMinutes = h.TargetDurationMinutes, FillToTargetDuration = h.FillToTargetDuration, RepeatLastMusicBlock = h.RepeatLastMusicBlock }; foreach (var x in h.Elements) n.Elements.Add(new HourTemplateElement { Order = x.Order, Type = x.Type, Reference = x.Reference, MusicTemplateName = x.MusicTemplateName, UseRosterMusicTemplate = x.UseRosterMusicTemplate, MusicBlockNumber = x.MusicBlockNumber, AdvertisingBlock = x.AdvertisingBlock, ListName = x.ListName, ListPosition = x.ListPosition, TargetMinute = x.TargetMinute, Timing = x.Timing, Locked = x.Locked, Optional = x.Optional, Notes = x.Notes, ExternalProfileId = x.ExternalProfileId, ComingUpTarget = x.ComingUpTarget, ComingUpMaxSeconds = x.ComingUpMaxSeconds }); _hourTemplates.Add(n); _hourTemplatesDirty = true; HourTemplatesList.SelectedItem = n; RefreshTemplateChoices(); }
    void HourTemplatesList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        CommitGridEditor(HourElementsGrid);
        if (HourTemplatesList.SelectedItem is not HourTemplateModel h) return;

        // De collectievolgorde is de echte templatevolgorde. Oude imports konden
        // onjuiste of dubbele Order-waarden bevatten; herstel die bij het openen.
        RenumberHourElements(h);
        _loadingHourTemplateEditor = true;
        try
        {
            HourTemplateNameEdit.Text = h.Name;
            if (HourTemplateOwnerText is not null) HourTemplateOwnerText.Text = $"Bibliotheektemplate • bron/eigenaar: {h.StationName}";
            HourTemplateTargetMinutesEdit.Text = Math.Clamp(h.TargetDurationMinutes, 1, 120).ToString();
            HourTemplateFillToTargetCheck.IsChecked = h.FillToTargetDuration;
            HourTemplateRepeatLastBlockCheck.IsChecked = h.RepeatLastMusicBlock;
        }
        finally { _loadingHourTemplateEditor = false; }
        HourElementsGrid.ItemsSource = h.Elements;
        HourElementsGrid.Items.Refresh();

        if (h.Elements.Count > 0)
        {
            HourElementsGrid.SelectedIndex = 0;
            HourElementsGrid.ScrollIntoView(h.Elements[0]);
        }
        else
        {
            ClearHourElementEditor();
        }
    }
    void HourTemplateNameEdit_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_loadingHourTemplateEditor || HourTemplatesList.SelectedItem is not HourTemplateModel h) return;
        var newName = HourTemplateNameEdit.Text.Trim();
        if (string.IsNullOrWhiteSpace(newName) || h.Name.Equals(newName, StringComparison.Ordinal)) return;
        var oldName = h.Name;
        h.Name = newName;
        PropagateHourTemplateRename(oldName, newName);
        _hourTemplatesDirty = true;
        HourTemplatesList.Items.Refresh();
        RefreshTemplateChoices();
        StatusText.Text = $"Uurtemplate hernoemd naar '{newName}' • rooster/playlists zijn direct bijgewerkt • nog opslaan voor blijvende opslag.";
    }
    void HourTemplateTargetMinutesEdit_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_loadingHourTemplateEditor || HourTemplatesList.SelectedItem is not HourTemplateModel h) return;
        if (int.TryParse(HourTemplateTargetMinutesEdit.Text, out var minutes))
        {
            h.TargetDurationMinutes = Math.Clamp(minutes, 1, 120);
            _hourTemplatesDirty = true;
        }
    }
    void HourTemplateFillOptions_Changed(object sender, RoutedEventArgs e)
    {
        if (_loadingHourTemplateEditor || HourTemplatesList.SelectedItem is not HourTemplateModel h) return;
        h.FillToTargetDuration = HourTemplateFillToTargetCheck.IsChecked == true;
        h.RepeatLastMusicBlock = HourTemplateRepeatLastBlockCheck.IsChecked == true;
        _hourTemplatesDirty = true;
    }
    void AddHourElement_Click(object sender, RoutedEventArgs e)
    {
        if (HourTemplatesList.SelectedItem is not HourTemplateModel h || sender is not WpfButton b) return;
        var type = b.Tag?.ToString() ?? "Muziekblok";
        var nextAdBlock = h.Elements.Where(x => x.Type.Equals("Advertising", StringComparison.OrdinalIgnoreCase)).Select(x => x.AdvertisingBlock).DefaultIfEmpty(0).Max() + 1;
        var element = new HourTemplateElement
        {
            Order = h.Elements.Count + 1,
            Type = type,
            AdvertisingBlock = Math.Clamp(nextAdBlock, 1, 20),
            Reference = type == "Muziekblok" ? "Muziekblok 1"
                : type == "Advertising" ? $"Advertising blok {Math.Clamp(nextAdBlock, 1, 20)}"
                : type is "Lijstpositie" or "Hookoverzicht" ? "Top 50"
                : type == "Coming up hook" ? "Eerste song na volgende reclame"
                : type == "Random uit map" ? ""
                : IsExternalTemplateElementType1504(type) ? FirstExternalProfileName1504(type)
                : type,
            MusicTemplateName = "",
            UseRosterMusicTemplate = type == "Muziekblok" ? true : null,
            MusicBlockNumber = 1,
            ListName = type is "Lijstpositie" or "Hookoverzicht" ? "Top 50" : "",
            ListPosition = type == "Lijstpositie" ? 50 : type == "Hookoverzicht" ? 10 : 1,
            ComingUpTarget = type == "Coming up hook" ? "Eerste song na volgende reclame" : "Eerste song na volgende reclame",
            ComingUpMaxSeconds = 8,
            TargetMinute = 0,
            Timing = "Volgorde",
            Locked = type is "Advertising" or "Regional" or "Commando" or "Lijstpositie" or "Hookoverzicht" or "Coming up hook"
                || IsExternalTemplateElementType1504(type)
        };
        h.Elements.Add(element);
        _hourTemplatesDirty = true;
        HourElementsGrid.SelectedItem = element;
        HourElementsGrid.ScrollIntoView(element);
    }

    void HourElementUp_Click(object sender, RoutedEventArgs e)
    {
        if (HourTemplatesList.SelectedItem is not HourTemplateModel h || HourElementsGrid.SelectedItem is not HourTemplateElement el) return;
        var i = h.Elements.IndexOf(el); if (i <= 0) return; h.Elements.Move(i, i - 1); RenumberHourElements(h); _hourTemplatesDirty = true; HourElementsGrid.SelectedItem = el;
    }
    void HourElementDown_Click(object sender, RoutedEventArgs e)
    {
        if (HourTemplatesList.SelectedItem is not HourTemplateModel h || HourElementsGrid.SelectedItem is not HourTemplateElement el) return;
        var i = h.Elements.IndexOf(el); if (i < 0 || i >= h.Elements.Count - 1) return; h.Elements.Move(i, i + 1); RenumberHourElements(h); _hourTemplatesDirty = true; HourElementsGrid.SelectedItem = el;
    }
    void HourElementDelete_Click(object sender, RoutedEventArgs e)
    {
        if (HourTemplatesList.SelectedItem is not HourTemplateModel h || HourElementsGrid.SelectedItem is not HourTemplateElement el) return;
        h.Elements.Remove(el); RenumberHourElements(h); _hourTemplatesDirty = true;
    }
    static void RenumberHourElements(HourTemplateModel h) { for (var i = 0; i < h.Elements.Count; i++) h.Elements[i].Order = i + 1; }
    void HourTemplateSearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        var q = HourTemplateSearchBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(q))
        {
            HourTemplatesList.ItemsSource = _hourTemplatesStationView;
            _hourTemplatesStationView?.Refresh();
            return;
        }
        HourTemplatesList.ItemsSource = _hourTemplates
            .Where(x => HourTemplateMatchesStation(x, CurrentStation))
            .Where(x => x.Name.Contains(q, StringComparison.OrdinalIgnoreCase) || x.StationName.Contains(q, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(x => StationNamesEqual(x.StationName, CurrentStation))
            .ThenBy(x => x.Name).ToList();
    }

    void MusicBlockSearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        var q = MusicBlockSearchBox.Text.Trim();
        MusicBlocksList.ItemsSource = _musicBlocks
            .Where(x => string.IsNullOrWhiteSpace(q) || x.Name.Contains(q, StringComparison.OrdinalIgnoreCase) || x.StationName.Contains(q, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(x => StationNamesEqual(x.StationName, CurrentStation))
            .ThenBy(x => x.Name).ToList();
    }

    void RefreshTemplateReferenceChoices()
    {
        // Houd deze vaste lijst klein. Songkeuzes worden pas op aanvraag opgebouwd
        // zodat het selecteren van een uurtemplate niet door tienduizenden songs loopt.
        _templateReferenceChoices.Clear();
        foreach (var block in _musicBlocks.OrderByDescending(x => StationNamesEqual(x.StationName, CurrentStation)).ThenBy(x => x.Name))
            _templateReferenceChoices.Add(new TemplateReferenceChoice { Type = "Muziekblok", Value = block.Name, Display = $"Muziektemplate • {block.Name} [{block.StationName}]", SearchText = $"{block.Name} {block.StationName}" });
        foreach (var folder in _folders
                     .Where(x => !string.IsNullOrWhiteSpace(x.FullPath) || !string.IsNullOrWhiteSpace(x.Name))
                     .OrderBy(x => string.IsNullOrWhiteSpace(x.FullPath) ? x.Name : x.FullPath))
        {
            var path = string.IsNullOrWhiteSpace(folder.FullPath) ? folder.Name : folder.FullPath;
            _templateReferenceChoices.Add(new TemplateReferenceChoice
            {
                Type = "Random uit map",
                Value = path,
                Display = $"Map • {path} ({folder.SongCount})",
                SearchText = $"map folder willekeurig random {folder.Name} {folder.FullPath}"
            });
        }
        // 1.4.69: dezelfde virtuele folders die je in Database ziet, zijn ook rechtstreeks
        // als bron selecteerbaar voor een uurtemplate-element 'Random uit map'.
        AddVirtualPlanningReferenceChoices169();

        var weeklyFamilies = _rankedLists.Where(x => x.IsWeeklyChart && !string.IsNullOrWhiteSpace(x.ChartName))
            .Select(x => x.ChartName.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList();
        if (!weeklyFamilies.Contains("Top 50", StringComparer.OrdinalIgnoreCase)) weeklyFamilies.Insert(0, "Top 50");
        foreach (var family in weeklyFamilies)
        {
            _templateReferenceChoices.Add(new TemplateReferenceChoice { Type = "Lijstpositie", Value = family, Display = $"Wekelijkse lijst • {family}", SearchText = $"lijst hitlijst chart top {family}" });
            _templateReferenceChoices.Add(new TemplateReferenceChoice { Type = "Hookoverzicht", Value = family, Display = $"Hookoverzicht • {family}", SearchText = $"hook overzicht lijst hitlijst chart top {family}" });
        }
        foreach (var list in _rankedLists.Where(x => !x.IsWeeklyChart && !string.IsNullOrWhiteSpace(x.Name)).OrderBy(x => x.Name))
        {
            _templateReferenceChoices.Add(new TemplateReferenceChoice { Type = "Lijstpositie", Value = list.Name, Display = $"Lijst • {list.Name}", SearchText = $"lijst {list.Name}" });
            _templateReferenceChoices.Add(new TemplateReferenceChoice { Type = "Hookoverzicht", Value = list.Name, Display = $"Hookoverzicht • {list.Name}", SearchText = $"hook overzicht lijst {list.Name}" });
        }
        for (var blockNumber = 1; blockNumber <= 20; blockNumber++)
            _templateReferenceChoices.Add(new TemplateReferenceChoice { Type = "Advertising", Value = $"Advertising blok {blockNumber}", Display = $"Advertising • blok {blockNumber}", SearchText = $"advertising reclame blok {blockNumber}" });
        foreach (var template in _templates.Where(x => x.Kind == TemplateKind.Playlist).OrderBy(x => x.Name))
            _templateReferenceChoices.Add(new TemplateReferenceChoice { Type = "Subplaylist", Value = template.Name, Display = $"Subplaylist • {template.Name}", SearchText = template.Name });
        EnsureExternalSettings1504();
        foreach (var external in _settings.ExternalItemProfiles.Where(x => x.Enabled && ExternalProfileMatchesStation1504(x, CurrentStation)).OrderBy(x => x.Kind).ThenBy(x => x.Name))
        {
            var externalType = ExternalElementTypeForProfile1504(external);
            _templateReferenceChoices.Add(new TemplateReferenceChoice
            {
                Type = externalType,
                Value = external.Name,
                Display = $"{external.Kind} • {external.Name} [{external.StationName}]",
                SearchText = $"extern show nieuws recorded dj {external.Name} {external.Kind} {external.SourceFolder} {external.FilePattern}",
                ExternalId = external.Id.ToString("N")
            });
        }
        foreach (var fixedItem in new[] { "NEXT HOUR", "START NEXT HOUR", "NEWS", "ADVERT", "REGIONAL", "WAIT", "START SCRIPT" })
            _templateReferenceChoices.Add(new TemplateReferenceChoice { Type = "Commando", Value = fixedItem, Display = $"Commando • {fixedItem}", SearchText = fixedItem });
        foreach (var target in new[] { "Eerste song na volgende reclame", "Volgende muzieksong", "2e muzieksong vooruit", "3e muzieksong vooruit" })
            _templateReferenceChoices.Add(new TemplateReferenceChoice { Type = "Coming up hook", Value = target, Display = $"Coming up • {target}", SearchText = $"coming up hook teaser toekomst toekomstige song reclame pub {target}" });
        RefreshHourReferenceResults();
    }

    void RefreshHourReferenceResults()
    {
        if (!IsLoaded || HourReferenceResults is null || HourReferenceBox is null) return;

        var type = HourElementTypeBox.SelectedItem?.ToString() ?? (HourElementsGrid.SelectedItem as HourTemplateElement)?.Type ?? "";
        var q = HourReferenceSearchBox.Text.Trim();
        IEnumerable<TemplateReferenceChoice> rows;

        if (type is "Specifiek item" or "Jingle" or "Promo" or "Voicetrack" or "Nieuws")
        {
            IEnumerable<Song> songs = _songs.Where(x => x.Active);
            if (type is "Jingle" or "Promo")
                songs = songs.Where(x => IsLikelyTothJingle(x) || x.Category.Contains("jingle", StringComparison.OrdinalIgnoreCase) || x.AllFolders.Contains("jingle", StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrWhiteSpace(q))
                songs = songs.Where(x => x.Artist.Contains(q, StringComparison.OrdinalIgnoreCase)
                                      || x.Title.Contains(q, StringComparison.OrdinalIgnoreCase)
                                      || x.AllFolders.Contains(q, StringComparison.OrdinalIgnoreCase)
                                      || x.Id.ToString().Contains(q, StringComparison.OrdinalIgnoreCase));

            var songRows = songs.OrderBy(x => x.Artist).ThenBy(x => x.Title).Take(250)
                .Select(x => new TemplateReferenceChoice
                {
                    Type = type,
                    // Bewaar altijd een expliciete Item-ID referentie. Ook negatieve Local-ID's
                    // van audio die rechtstreeks in Rotation One is toegevoegd blijven zo planbaar.
                    Value = $"Item-ID {x.Id}",
                    Display = $"Song • {x.Artist} – {x.Title} • {x.AllFolders} [{(x.Id < 0 ? "Local-ID" : "ID")} {x.Id}]",
                    SearchText = $"{x.Artist} {x.Title} {x.AllFolders} {x.FileName} {x.LocalFileName}"
                }).ToList();

            // Een reeds gekozen specifiek/lokaal item moet zichtbaar blijven, ook wanneer
            // het alfabetisch buiten de eerste 250 zoekresultaten valt.
            if (HourElementsGrid.SelectedItem is HourTemplateElement selectedElement)
            {
                var selectedSong = ResolveHourTemplateReferencedSong(selectedElement.Reference);
                if (selectedSong is not null && !songRows.Any(x => x.Value.Equals($"Item-ID {selectedSong.Id}", StringComparison.OrdinalIgnoreCase)))
                {
                    songRows.Insert(0, new TemplateReferenceChoice
                    {
                        Type = type,
                        Value = $"Item-ID {selectedSong.Id}",
                        Display = $"Song • {selectedSong.Artist} – {selectedSong.Title} • {selectedSong.AllFolders} [{(selectedSong.Id < 0 ? "Local-ID" : "ID")} {selectedSong.Id}]",
                        SearchText = $"{selectedSong.Artist} {selectedSong.Title} {selectedSong.AllFolders} {selectedSong.FileName} {selectedSong.LocalFileName}"
                    });
                }
            }
            rows = songRows;
        }
        else
        {
            rows = _templateReferenceChoices.Where(x => string.IsNullOrWhiteSpace(type)
                || x.Type.Equals(type, StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrWhiteSpace(q))
                rows = rows.Where(x => x.Display.Contains(q, StringComparison.OrdinalIgnoreCase)
                                    || x.SearchText.Contains(q, StringComparison.OrdinalIgnoreCase));
            rows = rows.Take(250).ToList();
        }

        var result = rows.ToList();
        // Ook bij een grote virtuele bibliotheek moet de reeds opgeslagen referentie
        // zichtbaar blijven wanneer die buiten de eerste 250 standaardresultaten valt.
        if (HourElementsGrid.SelectedItem is HourTemplateElement selectedReferenceElement)
        {
            var storedReference = selectedReferenceElement.Type.Equals("Muziekblok", StringComparison.OrdinalIgnoreCase)
                ? selectedReferenceElement.MusicTemplateName
                : selectedReferenceElement.Type is "Lijstpositie" or "Hookoverzicht"
                    ? selectedReferenceElement.ListName
                : selectedReferenceElement.Type.Equals("Coming up hook", StringComparison.OrdinalIgnoreCase)
                    ? selectedReferenceElement.ComingUpTarget
                    : selectedReferenceElement.Reference;
            var storedChoice = _templateReferenceChoices.FirstOrDefault(x =>
                x.Type.Equals(type, StringComparison.OrdinalIgnoreCase)
                && x.Value.Equals(storedReference ?? "", StringComparison.OrdinalIgnoreCase));
            if (storedChoice is not null && !result.Any(x => x.Value.Equals(storedChoice.Value, StringComparison.OrdinalIgnoreCase)))
                result.Insert(0, storedChoice);
        }
        HourReferenceResults.ItemsSource = result;
        HourReferenceBox.ItemsSource = result;
        HourReferenceBox.DisplayMemberPath = nameof(TemplateReferenceChoice.Display);
    }

    void HourElementsGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (HourElementsGrid.SelectedItem is not HourTemplateElement element)
        {
            ClearHourElementEditor();
            return;
        }

        _updatingHourElementEditor = true;
        try
        {
            if (element.Type.Equals("Muziekblok", StringComparison.OrdinalIgnoreCase))
            {
                if (string.IsNullOrWhiteSpace(element.MusicTemplateName) &&
                    _musicBlocks.Any(x => x.Name.Equals(element.Reference, StringComparison.OrdinalIgnoreCase)))
                    element.MusicTemplateName = element.Reference;

                if (element.MusicBlockNumber <= 0)
                    element.MusicBlockNumber = Math.Max(1, ParseBlockNumber(element.Reference));
            }
            else if (element.Type.Equals("Advertising", StringComparison.OrdinalIgnoreCase))
            {
                element.AdvertisingBlock = ResolveAdvertisingBlockNumber(element);
                element.Reference = $"Advertising blok {element.AdvertisingBlock}";
            }
            else if (element.Type.Equals("Lijstpositie", StringComparison.OrdinalIgnoreCase) || element.Type.Equals("Hookoverzicht", StringComparison.OrdinalIgnoreCase))
            {
                var isHook = element.Type.Equals("Hookoverzicht", StringComparison.OrdinalIgnoreCase);
                var legacyBrokenHook = isHook
                    && (string.Equals(element.Reference, "Hookoverzicht", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(element.ListName, "Hookoverzicht", StringComparison.OrdinalIgnoreCase));
                if (legacyBrokenHook)
                {
                    element.ListName = "Top 50";
                    element.ListPosition = 10;
                }
                else
                {
                    if (string.IsNullOrWhiteSpace(element.ListName)) element.ListName = string.IsNullOrWhiteSpace(element.Reference) ? "Top 50" : element.Reference;
                    element.ListPosition = Math.Clamp(element.ListPosition <= 0 ? (isHook ? 10 : 1) : element.ListPosition, 1, 500);
                }
                element.Reference = element.ListName;
            }
            else if (element.Type.Equals("Coming up hook", StringComparison.OrdinalIgnoreCase))
            {
                if (string.IsNullOrWhiteSpace(element.ComingUpTarget))
                    element.ComingUpTarget = string.IsNullOrWhiteSpace(element.Reference) ? "Eerste song na volgende reclame" : element.Reference;
                element.Reference = element.ComingUpTarget;
                element.ComingUpMaxSeconds = Math.Clamp(element.ComingUpMaxSeconds <= 0 ? 8 : element.ComingUpMaxSeconds, 1, 10);
                element.Locked = true;
            }

            HourElementTypeBox.SelectedItem = _hourElementTypes.FirstOrDefault(x => x.Equals(element.Type, StringComparison.OrdinalIgnoreCase));
            var usesNumberSelector = element.Type.Equals("Muziekblok", StringComparison.OrdinalIgnoreCase) || element.Type.Equals("Lijstpositie", StringComparison.OrdinalIgnoreCase) || element.Type.Equals("Hookoverzicht", StringComparison.OrdinalIgnoreCase) || element.Type.Equals("Coming up hook", StringComparison.OrdinalIgnoreCase);
            HourMusicBlockNumberBox.IsEnabled = usesNumberSelector;
            HourMusicBlockNumberBox.ItemsSource = element.Type.Equals("Lijstpositie", StringComparison.OrdinalIgnoreCase) || element.Type.Equals("Hookoverzicht", StringComparison.OrdinalIgnoreCase)
                ? Enumerable.Range(1, 500).ToList()
                : element.Type.Equals("Coming up hook", StringComparison.OrdinalIgnoreCase) ? Enumerable.Range(1, 10).ToList()
                : Enumerable.Range(1, 20).ToList();
            HourMusicBlockNumberBox.SelectedItem = element.Type.Equals("Muziekblok", StringComparison.OrdinalIgnoreCase)
                ? Math.Clamp(element.MusicBlockNumber, 1, 20)
                : (element.Type.Equals("Lijstpositie", StringComparison.OrdinalIgnoreCase) || element.Type.Equals("Hookoverzicht", StringComparison.OrdinalIgnoreCase)) ? Math.Clamp(element.ListPosition, 1, 500)
                : element.Type.Equals("Coming up hook", StringComparison.OrdinalIgnoreCase) ? Math.Clamp(element.ComingUpMaxSeconds, 1, 10) : null;
            var usesRoster = element.UseRosterMusicTemplate == true
                || (element.UseRosterMusicTemplate is null && string.IsNullOrWhiteSpace(element.MusicTemplateName));
            HourMusicSourceBox.IsEnabled = element.Type.Equals("Muziekblok", StringComparison.OrdinalIgnoreCase);
            HourMusicSourceBox.SelectedIndex = element.Type.Equals("Muziekblok", StringComparison.OrdinalIgnoreCase)
                ? (usesRoster ? 0 : 1)
                : -1;
            HourReferenceBox.IsEnabled = !usesRoster || !element.Type.Equals("Muziekblok", StringComparison.OrdinalIgnoreCase);
            HourReferenceBox.IsEditable = element.Type.Equals("Lijstpositie", StringComparison.OrdinalIgnoreCase) || element.Type.Equals("Hookoverzicht", StringComparison.OrdinalIgnoreCase);
            HourReferenceResults.IsEnabled = HourReferenceBox.IsEnabled;
            HourReferenceSearchBox.IsEnabled = HourReferenceBox.IsEnabled;

            RefreshHourReferenceResults();
            var referenceValue = element.Type.Equals("Muziekblok", StringComparison.OrdinalIgnoreCase)
                ? element.MusicTemplateName
                : (element.Type.Equals("Lijstpositie", StringComparison.OrdinalIgnoreCase) || element.Type.Equals("Hookoverzicht", StringComparison.OrdinalIgnoreCase)) ? element.ListName
                : element.Type.Equals("Coming up hook", StringComparison.OrdinalIgnoreCase) ? element.ComingUpTarget
                : element.Reference;
            var referencedSong = element.Type is "Specifiek item" or "Jingle" or "Promo" or "Voicetrack" or "Nieuws"
                ? ResolveHourTemplateReferencedSong(referenceValue)
                : null;
            var selectedChoice = HourReferenceResults.Items.Cast<TemplateReferenceChoice>().FirstOrDefault(x =>
                x.Type.Equals(element.Type, StringComparison.OrdinalIgnoreCase) &&
                (x.Value.Equals(referenceValue, StringComparison.OrdinalIgnoreCase)
                 || (!string.IsNullOrWhiteSpace(element.ExternalProfileId) && x.ExternalId.Equals(element.ExternalProfileId, StringComparison.OrdinalIgnoreCase))
                 || (referencedSong is not null && x.Value.Equals($"Item-ID {referencedSong.Id}", StringComparison.OrdinalIgnoreCase))));
            selectedChoice ??= _templateReferenceChoices.FirstOrDefault(x =>
                x.Type.Equals(element.Type, StringComparison.OrdinalIgnoreCase) &&
                (x.Value.Equals(referenceValue, StringComparison.OrdinalIgnoreCase)
                 || (!string.IsNullOrWhiteSpace(element.ExternalProfileId) && x.ExternalId.Equals(element.ExternalProfileId, StringComparison.OrdinalIgnoreCase))));
            HourReferenceBox.SelectedItem = selectedChoice;
            HourReferenceResults.SelectedItem = selectedChoice;
            UpdateHourElementEditorPresentation(element);
            RefreshHourHookOverviewEditor(element);
        }
        finally
        {
            _updatingHourElementEditor = false;
        }

    }

    void ClearHourElementEditor()
    {
        _updatingHourElementEditor = true;
        try
        {
            HourElementTypeBox.SelectedIndex = -1;
            HourReferenceBox.ItemsSource = null;
            HourReferenceBox.SelectedIndex = -1;
            HourReferenceBox.IsEditable = false;
            HourMusicSourceBox.SelectedIndex = -1;
            HourMusicSourceBox.IsEnabled = false;
            HourMusicBlockNumberBox.SelectedIndex = -1;
            HourReferenceResults.ItemsSource = null;
            HourReferenceSearchBox.Text = "";
            UpdateHourElementEditorPresentation(null);
            RefreshHourHookOverviewEditor(null);
        }
        finally
        {
            _updatingHourElementEditor = false;
        }
    }

    void HourElementTypeBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_updatingHourElementEditor) return;

        if (HourElementsGrid.SelectedItem is HourTemplateElement element && HourElementTypeBox.SelectedItem is string type)
        {
            element.Type = type;
            if (type == "Muziekblok")
            {
                element.MusicBlockNumber = Math.Max(1, element.MusicBlockNumber);
                element.UseRosterMusicTemplate ??= true;
                if (element.UseRosterMusicTemplate == true)
                    element.MusicTemplateName = "";
                element.Reference = $"Muziekblok {element.MusicBlockNumber}";
            }
            else if (type == "Advertising")
            {
                element.AdvertisingBlock = Math.Clamp(element.AdvertisingBlock <= 0 ? 1 : element.AdvertisingBlock, 1, 20);
                element.Reference = $"Advertising blok {element.AdvertisingBlock}";
                element.Locked = true;
            }
            else if (type == "Lijstpositie" || type == "Hookoverzicht")
            {
                if (string.IsNullOrWhiteSpace(element.ListName)
                    || (type == "Hookoverzicht" && element.ListName.Equals("Hookoverzicht", StringComparison.OrdinalIgnoreCase)))
                    element.ListName = "Top 50";
                element.ListPosition = Math.Clamp(element.ListPosition <= 0 ? (type == "Hookoverzicht" ? 10 : 50) : element.ListPosition, 1, 500);
                element.Reference = element.ListName;
                element.Locked = true;
            }
            else if (type == "Coming up hook")
            {
                element.ComingUpTarget = string.IsNullOrWhiteSpace(element.ComingUpTarget) ? "Eerste song na volgende reclame" : element.ComingUpTarget;
                element.ComingUpMaxSeconds = Math.Clamp(element.ComingUpMaxSeconds <= 0 ? 8 : element.ComingUpMaxSeconds, 1, 10);
                element.Reference = element.ComingUpTarget;
                element.Locked = true;
            }
            else if (type == "Random uit map")
            {
                element.UseRosterMusicTemplate = null;
                element.MusicTemplateName = "";
                element.Reference = _folders
                    .Select(x => string.IsNullOrWhiteSpace(x.FullPath) ? x.Name : x.FullPath)
                    .FirstOrDefault(x => !string.IsNullOrWhiteSpace(x)) ?? "";
                element.Locked = false;
            }
            else if (IsExternalTemplateElementType1504(type))
            {
                element.UseRosterMusicTemplate = null;
                element.MusicTemplateName = "";
                element.ExternalProfileId = "";
                element.Reference = FirstExternalProfileName1504(type);
                element.Locked = true;
            }
            // Geen Items.Refresh() tijdens een actieve DataGrid-edittransactie. De celbinding
            // wordt automatisch bijgewerkt nadat de edit is gecommit.
            var isMusicType = type.Equals("Muziekblok", StringComparison.OrdinalIgnoreCase);
            var useRosterNow = isMusicType && (element.UseRosterMusicTemplate == true
                || (element.UseRosterMusicTemplate is null && string.IsNullOrWhiteSpace(element.MusicTemplateName)));
            HourMusicSourceBox.IsEnabled = isMusicType;
            HourMusicSourceBox.SelectedIndex = isMusicType ? (useRosterNow ? 0 : 1) : -1;
            HourReferenceBox.IsEnabled = !useRosterNow;
            HourReferenceResults.IsEnabled = !useRosterNow;
            HourReferenceSearchBox.IsEnabled = !useRosterNow;
            HourReferenceBox.IsEditable = type.Equals("Lijstpositie", StringComparison.OrdinalIgnoreCase) || type.Equals("Hookoverzicht", StringComparison.OrdinalIgnoreCase);
            HourMusicBlockNumberBox.IsEnabled = type.Equals("Muziekblok", StringComparison.OrdinalIgnoreCase) || type.Equals("Lijstpositie", StringComparison.OrdinalIgnoreCase) || type.Equals("Hookoverzicht", StringComparison.OrdinalIgnoreCase) || type.Equals("Coming up hook", StringComparison.OrdinalIgnoreCase);
            HourMusicBlockNumberBox.ItemsSource = type.Equals("Lijstpositie", StringComparison.OrdinalIgnoreCase) || type.Equals("Hookoverzicht", StringComparison.OrdinalIgnoreCase)
                ? Enumerable.Range(1, 500).ToList()
                : type.Equals("Coming up hook", StringComparison.OrdinalIgnoreCase) ? Enumerable.Range(1, 10).ToList()
                : Enumerable.Range(1, 20).ToList();
            HourMusicBlockNumberBox.SelectedItem = type.Equals("Lijstpositie", StringComparison.OrdinalIgnoreCase) || type.Equals("Hookoverzicht", StringComparison.OrdinalIgnoreCase)
                ? element.ListPosition
                : type.Equals("Coming up hook", StringComparison.OrdinalIgnoreCase) ? element.ComingUpMaxSeconds
                : type.Equals("Muziekblok", StringComparison.OrdinalIgnoreCase) ? element.MusicBlockNumber : null;
            HourElementsGrid.CommitEdit(DataGridEditingUnit.Cell, true);
            HourElementsGrid.CommitEdit(DataGridEditingUnit.Row, true);
            _hourTemplatesDirty = true;
            UpdateHourElementEditorPresentation(element);
            RefreshHourHookOverviewEditor(element);
        }

        Dispatcher.BeginInvoke(new Action(RefreshHourReferenceResults), System.Windows.Threading.DispatcherPriority.Background);
    }

    void HourMusicSourceBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_updatingHourElementEditor || HourElementsGrid.SelectedItem is not HourTemplateElement element || !element.Type.Equals("Muziekblok", StringComparison.OrdinalIgnoreCase)) return;
        var useRoster = HourMusicSourceBox.SelectedIndex == 0;
        element.UseRosterMusicTemplate = useRoster;
        if (useRoster) element.MusicTemplateName = "";
        else if (string.IsNullOrWhiteSpace(element.MusicTemplateName))
            element.MusicTemplateName = ResolveMusicBlocksForStation(CurrentStation).FirstOrDefault()?.Name ?? _musicBlocks.FirstOrDefault()?.Name ?? "";
        HourReferenceBox.IsEnabled = !useRoster;
        HourReferenceResults.IsEnabled = !useRoster;
        HourReferenceSearchBox.IsEnabled = !useRoster;
        RefreshHourReferenceResults();
        HourElementsGrid.Items.Refresh();
        _hourTemplatesDirty = true;
    }

    void HourMusicBlockNumberBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_updatingHourElementEditor || HourElementsGrid.SelectedItem is not HourTemplateElement element) return;
        var raw = HourMusicBlockNumberBox.SelectedItem;
        var value = raw is int direct ? direct : raw is ComboBoxItem item && int.TryParse(item.Content?.ToString(), out var parsed) ? parsed : 0;
        if (value <= 0) return;
        if (element.Type.Equals("Muziekblok", StringComparison.OrdinalIgnoreCase))
        {
            element.MusicBlockNumber = Math.Clamp(value, 1, 20);
            element.Reference = $"Muziekblok {element.MusicBlockNumber}";
        }
        else if (element.Type.Equals("Lijstpositie", StringComparison.OrdinalIgnoreCase) || element.Type.Equals("Hookoverzicht", StringComparison.OrdinalIgnoreCase))
        {
            element.ListPosition = Math.Clamp(value, 1, 500);
            element.Reference = string.IsNullOrWhiteSpace(element.ListName) ? "Top 50" : element.ListName;
        }
        else if (element.Type.Equals("Coming up hook", StringComparison.OrdinalIgnoreCase))
        {
            element.ComingUpMaxSeconds = Math.Clamp(value, 1, 10);
            element.Reference = string.IsNullOrWhiteSpace(element.ComingUpTarget) ? "Eerste song na volgende reclame" : element.ComingUpTarget;
        }
        HourElementsGrid.Items.Refresh();
        _hourTemplatesDirty = true;
        UpdateHourElementEditorPresentation(element);
        RefreshHourHookOverviewEditor(element);
    }

    void HourReferenceSearchBox_TextChanged(object sender, TextChangedEventArgs e) => RefreshHourReferenceResults();

    void HourReferenceResults_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (HourReferenceResults.SelectedItem is TemplateReferenceChoice choice) HourReferenceBox.SelectedItem = choice;
    }
    void HourReferenceBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_updatingHourElementEditor) return;
        if (HourReferenceBox.SelectedItem is TemplateReferenceChoice choice && HourElementsGrid.SelectedItem is HourTemplateElement element)
            ApplyTemplateReference(element, choice);
    }
    void ApplyTemplateReference(HourTemplateElement element, TemplateReferenceChoice choice)
    {
        if (choice.Type == "Specifiek item") element.Type = "Specifiek item";
        if (element.Type.Equals("Muziekblok", StringComparison.OrdinalIgnoreCase))
        {
            element.UseRosterMusicTemplate = false;
            element.MusicTemplateName = choice.Value;
            element.MusicBlockNumber = Math.Max(1, element.MusicBlockNumber);
            element.Reference = $"Muziekblok {element.MusicBlockNumber}";
        }
        else if (element.Type.Equals("Lijstpositie", StringComparison.OrdinalIgnoreCase) || element.Type.Equals("Hookoverzicht", StringComparison.OrdinalIgnoreCase))
        {
            element.ListName = choice.Value;
            element.Reference = choice.Value;
            element.ListPosition = Math.Clamp(element.ListPosition <= 0 ? 1 : element.ListPosition, 1, 500);
            element.Locked = true;
        }
        else if (element.Type.Equals("Coming up hook", StringComparison.OrdinalIgnoreCase))
        {
            element.ComingUpTarget = choice.Value;
            element.Reference = choice.Value;
            element.ComingUpMaxSeconds = Math.Clamp(element.ComingUpMaxSeconds <= 0 ? 8 : element.ComingUpMaxSeconds, 1, 10);
            element.Locked = true;
        }
        else element.Reference = choice.Value;
        if (IsExternalTemplateElementType1504(element.Type))
        {
            element.ExternalProfileId = choice.ExternalId;
            element.Locked = true;
        }
        element.Notes = choice.Display;
        if (element.Type.Equals("Advertising", StringComparison.OrdinalIgnoreCase))
        {
            var m = System.Text.RegularExpressions.Regex.Match(choice.Value, @"(\d+)");
            element.AdvertisingBlock = m.Success && int.TryParse(m.Groups[1].Value, out var n) ? Math.Clamp(n, 1, 20) : 1;
            element.Reference = $"Advertising blok {element.AdvertisingBlock}";
            element.Locked = true;
        }
        HourElementsGrid.Items.Refresh();
        _hourTemplatesDirty = true;
        UpdateHourElementEditorPresentation(element);
        RefreshHourHookOverviewEditor(element);
    }

    void ApplyHourReference_Click(object sender, RoutedEventArgs e)
    {
        if (HourElementsGrid.SelectedItem is not HourTemplateElement element)
        {
            System.Windows.MessageBox.Show("Selecteer eerst een regel in het uurtemplate.", "Referentie toepassen", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        // Een rooster-muziekblok heeft bewust geen concrete referentie nodig. Alleen het
        // bloknummer wordt opgeslagen; het toewijzingsrooster kiest later het muzieksjabloon.
        if (element.Type.Equals("Muziekblok", StringComparison.OrdinalIgnoreCase)
            && (element.UseRosterMusicTemplate == true
                || (element.UseRosterMusicTemplate is null && HourMusicSourceBox.SelectedIndex == 0)))
        {
            element.UseRosterMusicTemplate = true;
            element.MusicTemplateName = "";
            element.MusicBlockNumber = Math.Clamp(element.MusicBlockNumber <= 0 ? 1 : element.MusicBlockNumber, 1, 20);
            element.Reference = $"Muziekblok {element.MusicBlockNumber}";
            element.Notes = $"Rooster (standaard muziektemplate) • blok {element.MusicBlockNumber}";
            HourElementsGrid.Items.Refresh();
            _hourTemplatesDirty = true;
            StatusText.Text = $"Uurtemplate gewijzigd: rooster-muziekblok {element.MusicBlockNumber} • direct actief voor de volgende planning • nog opslaan voor blijvende opslag.";
            return;
        }

        TemplateReferenceChoice? choice = HourReferenceResults.SelectedItem as TemplateReferenceChoice
            ?? HourReferenceBox.SelectedItem as TemplateReferenceChoice;

        if (choice is not null)
        {
            ApplyTemplateReference(element, choice);
        }
        else
        {
            var typed = HourReferenceBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(typed))
            {
                System.Windows.MessageBox.Show("Kies of typ eerst een referentie.", "Referentie toepassen", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            element.Reference = typed;
            if (element.Type.Equals("Lijstpositie", StringComparison.OrdinalIgnoreCase) || element.Type.Equals("Hookoverzicht", StringComparison.OrdinalIgnoreCase))
            {
                element.ListName = typed;
                element.ListPosition = Math.Clamp(element.ListPosition <= 0 ? 1 : element.ListPosition, 1, 500);
                element.Locked = true;
            }
        }

        HourElementsGrid.Items.Refresh();
        _hourTemplatesDirty = true;
        UpdateHourElementEditorPresentation(element);
        RefreshHourHookOverviewEditor(element);
        StatusText.Text = "Uurtemplate gewijzigd • direct actief voor de volgende planning • klik 'Uurtemplate opslaan' voor blijvende opslag.";
    }

    void RefreshRuleScopeChoices()
    {
        var choices = new[] { "Alle" }
            .Concat(_stations.OrderBy(x => x.Name).Select(x => x.Name))
            .Concat(_folders.OrderBy(x => x.FullPath).Select(x => string.IsNullOrWhiteSpace(x.FullPath) ? x.Name : x.FullPath))
            .Concat(ResolveMusicBlocksForStation(CurrentStation).Select(x => x.Name))
            .Concat(ResolveHourTemplatesForStation(CurrentStation).Select(x => x.Name))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        RuleScopeValueColumn.ItemsSource = choices;
    }

    static string RuleCategory(RuleKind kind) => kind switch
    {
        RuleKind.MinimumArtistSeparation or RuleKind.MinimumTitleSeparation or RuleKind.MinimumArtistGroupSeparation or RuleKind.MinimumTitleGroupSeparation or RuleKind.MinimumSongRest or RuleKind.MaximumSongRest or RuleKind.MaximumPlaysPerDay or RuleKind.ArtistKeywordSeparation or RuleKind.TitleKeywordSeparation or RuleKind.AlbumSeparation or RuleKind.PacketSeparation or RuleKind.CrossStationSeparation => "Separation & history",
        RuleKind.HourRotationBalance or RuleKind.DayRotationBalance or RuleKind.WeekdayRotationBalance or RuleKind.CategoryExposureTarget or RuleKind.QuarterHourExposure or RuleKind.ShiftExposure or RuleKind.DayOffsetWindow or RuleKind.SlidingDayOffsetWindow or RuleKind.PlayOffsetWindow or RuleKind.ShiftRotation or RuleKind.HourPositionKick => "Uurrotatie & exposure",
        RuleKind.EnergyFlow or RuleKind.TempoFlow or RuleKind.MoodFlow or RuleKind.GenderBalance or RuleKind.EraBalance or RuleKind.GenreBalance or RuleKind.BpmSegueProtection or RuleKind.SoundCodeSegueProtection or RuleKind.MaximumSameTempoInRow or RuleKind.MaximumSameEnergyInRow or RuleKind.MaximumSameGenreInRow or RuleKind.MaximumSameLanguageInRow or RuleKind.MaximumSameMoodInRow or RuleKind.MaximumSameSoundCodeInRow or RuleKind.PopularityTarget or RuleKind.BpmTarget => "Flow & segue",
        RuleKind.ProtectFixedTime or RuleKind.BacktimeToNextAnchor or RuleKind.HourBoundary or RuleKind.DaypartRestriction or RuleKind.WeekdayRestriction or RuleKind.StartDateRestriction or RuleKind.EndDateRestriction => "Timing & clocks",
        RuleKind.RequireFolder or RuleKind.ExcludeFolder or RuleKind.RequireAttribute or RuleKind.ExcludeAttribute or RuleKind.LibraryQueryFilter or RuleKind.PreventAdjacentVersions or RuleKind.PreventDuplicateAudio or RuleKind.MaximumSongDuration or RuleKind.MinimumSongDuration or RuleKind.MaximumLanguagePlaysPerHour or RuleKind.MinimumLanguageSeparation or RuleKind.MaximumGenrePlaysPerHour or RuleKind.MaximumMoodPlaysPerHour or RuleKind.MaximumEraPlaysPerHour or RuleKind.MaximumGenderPlaysPerHour or RuleKind.MaximumEnergyPlaysPerHour or RuleKind.MaximumSoundCodePlaysPerHour or RuleKind.MinimumBpm or RuleKind.MaximumBpm or RuleKind.MinimumEnergy or RuleKind.MaximumEnergy or RuleKind.MinimumYear or RuleKind.MaximumYear or RuleKind.MinimumPopularity or RuleKind.MaximumPopularity or RuleKind.MinimumLastFmListeners or RuleKind.MaximumLastFmListeners or RuleKind.MinimumLastFmPlayCount or RuleKind.MaximumLastFmPlayCount or RuleKind.MaximumPopularSongsPerHour or RuleKind.RequireMetadataValue or RuleKind.ExcludeMetadataValue or RuleKind.MetadataNumericMinimum or RuleKind.MetadataNumericMaximum or RuleKind.MaximumMetadataValueInRow or RuleKind.MaximumMetadataValuePerHour or RuleKind.MinimumMetadataValueSeparation or RuleKind.MaximumDiscogsCountryPlaysPerHour or RuleKind.MaximumDiscogsLabelPlaysPerHour or RuleKind.MaximumLastFmTagPlaysPerHour or RuleKind.MaximumDiscogsStylePlaysPerHour => "Selectie & attributes",
        RuleKind.OptimumSongRest or RuleKind.OptimumHourExposure or RuleKind.OptimumShiftExposure or RuleKind.OptimumQuarterHourExposure or RuleKind.OptimumSpinConsistency or RuleKind.OptimumRadialSpread or RuleKind.OptimumRulePerformance or RuleKind.PreferLeastRested or RuleKind.PreferHighestPriority or RuleKind.PreferTargetTurnover or RuleKind.RadialSpread => "Optimum goals",
        _ => "Overige regels"
    };

    void RefreshRuleCatalog()
    {
        var q = RuleCatalogSearchBox.Text.Trim();
        var category = (RuleCatalogCategoryBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Alle groepen";
        var rows = _ruleChoices.AsEnumerable();
        if (category != "Alle groepen") rows = rows.Where(x => RuleCategory(x.Value) == category);
        if (!string.IsNullOrWhiteSpace(q)) rows = rows.Where(x => x.Label.Contains(q, StringComparison.OrdinalIgnoreCase) || x.Explanation.Contains(q, StringComparison.OrdinalIgnoreCase));
        RuleCatalogList.ItemsSource = rows.OrderBy(x => RuleCategory(x.Value)).ThenBy(x => x.Label).ToList();
    }

    void RuleCatalogSearchBox_TextChanged(object sender, TextChangedEventArgs e) => RefreshRuleCatalog();
    void RuleCatalogCategoryBox_SelectionChanged(object sender, SelectionChangedEventArgs e) => RefreshRuleCatalog();
    void RuleCatalogList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (RuleCatalogList.SelectedItem is RuleKindChoice choice)
        {
            var engine = PlannerSupportsRule185(choice.Value) ? "✓ Planner-engine: ondersteund" : "⚠ Planner-engine: nog niet geïmplementeerd in deze build";
            RuleHelpText.Text = $"{choice.Label}\n\n{choice.Explanation}\n\nEenheid: {choice.Unit}.\n{engine}\n\nNa toevoegen opent Rotation One een duidelijke editor met alleen de velden die dit regeltype nodig heeft.";
        }
    }
    void AddCatalogRule_Click(object sender, RoutedEventArgs e)
    {
        if ((RulesTree.SelectedItem as TreeViewItem)?.Tag is not RuleTreeItem group || RuleCatalogList.SelectedItem is not RuleKindChoice choice) return;
        var defaultValue = choice.Unit == "minuten" ? 120 : choice.Unit == "aantal" ? 2 : choice.Unit == "BPM" ? 128 : choice.Unit == "1-5" ? 3 : choice.Unit == "jaar" ? DateTime.Today.Year : 50;
        var rule = new SchedulerRule { Name = choice.Label, Kind = choice.Value, Value = defaultValue, HardRule = !RuleCategory(choice.Value).Equals("Optimum goals", StringComparison.OrdinalIgnoreCase), Penalty = RuleCategory(choice.Value) == "Optimum goals" ? 0 : 100 };
        rule.MetadataField = RuleMetadataField(rule);
        if (choice.Value is RuleKind.MaximumSameLanguageInRow or RuleKind.MaximumLanguagePlaysPerHour or RuleKind.MinimumLanguageSeparation) rule.Qualifier = "Nederlands";
        if (choice.Value == RuleKind.MaximumSameLanguageInRow) rule.Value = 1;
        if (choice.Value == RuleKind.MaximumLanguagePlaysPerHour) rule.Value = 5;
        if (choice.Value == RuleKind.MaximumPopularSongsPerHour) { rule.Value = 6; rule.SecondaryValue = 70; }
        if (choice.Value == RuleKind.MaximumSlowSongsPerHour && rule.SecondaryValue == 0) rule.SecondaryValue = 105;
        rule.StationId = group.StationId;
        rule.StationName = group.StationId.HasValue ? StationLabel170(group.StationId) : "";
        rule.StartHour = group.StartHour;
        rule.EndHour = group.EndHour;
        rule.DaysCsv = string.IsNullOrWhiteSpace(group.DaysCsv) ? AllRuleDays170 : group.DaysCsv;
        group.Rules.Add(rule);
        RulesGrid.SelectedItem = rule;
        OpenRuleEditor185(rule);
    }

    void AddRuleSubgroup_Click(object sender, RoutedEventArgs e)
    {
        if ((RulesTree.SelectedItem as TreeViewItem)?.Tag is not RuleTreeItem parent) return;
        var child = CreateRuleGroup170("Nieuwe subgroep", parent.StationId, parent.StartHour, parent.EndHour, parent.DaysCsv);
        child.Scope = parent.Scope;
        parent.Children.Add(child);
        RefreshRulesTree();
        SelectRuleGroupNode170(child.Id);
    }

    void AddTransitionTemplate_Click(object sender, RoutedEventArgs e) { var t = new TemplateDefinition { Id = -DateTime.Now.Ticks, Kind = TemplateKind.Transition, Name = "Nieuwe lokale overgang", SourceTable = "Versuz lokaal" }; _templates.Add(t); RefreshTransitionTemplates(); RefreshTemplateChoices(); }
    void RefreshTransitionTemplates() => TransitionTemplatesList.ItemsSource = _templates.Where(x => x.Kind == TemplateKind.Transition).ToList();
    void RefreshTemplateChoices()
    {
        var folderChoices = new[] { "" }.Concat(_folders.OrderBy(x => x.FullPath).Select(x => string.IsNullOrWhiteSpace(x.FullPath) ? x.Name : x.FullPath)).Distinct().ToList();
        PositionFolderColumn.ItemsSource = folderChoices;
        PositionEnergyMinColumn.ItemsSource = Enumerable.Range(1, 5).ToList();
        PositionEnergyMaxColumn.ItemsSource = Enumerable.Range(1, 5).ToList();
        PositionDurationColumn.ItemsSource = new[] { 120, 150, 180, 210, 240, 270, 300, 360, 420 };
        PlaylistMusicBlockBox.ItemsSource = _musicBlocks.OrderByDescending(x => StationNamesEqual(x.StationName, CurrentStation)).ThenBy(x => x.Name).ToList();
        PlaylistTemplateColumn.ItemsSource = _hourTemplates.OrderByDescending(x => StationNamesEqual(x.StationName, CurrentStation)).ThenBy(x => x.Name).Select(x => x.Name).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var assignmentStation = AssignmentStationBox.SelectedItem?.ToString() ?? CurrentStation;
        MusicTemplateColumn.ItemsSource = _musicBlocks.OrderByDescending(x => StationNamesEqual(x.StationName, assignmentStation)).ThenBy(x => x.Name).Select(x => x.Name).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        TransitionTemplateColumn.ItemsSource = _templates.Where(x => x.Kind == TemplateKind.Transition).Select(x => x.Name).Distinct().ToList();
        RefreshTemplateReferenceChoices();
        RefreshRuleScopeChoices();
    }
    static void CommitGridEditor(DataGrid? grid)
    {
        if (grid is null) return;
        try
        {
            grid.CommitEdit(DataGridEditingUnit.Cell, true);
            grid.CommitEdit(DataGridEditingUnit.Row, true);
            if (grid.ItemsSource is ICollectionView view && view is IEditableCollectionView editable)
            {
                if (editable.IsAddingNew) editable.CommitNew();
                if (editable.IsEditingItem) editable.CommitEdit();
            }
        }
        catch
        {
            // Een save/planning mag niet crashen omdat WPF op exact dat moment nog een
            // cel afsluit. De volgende binding-update blijft dan de bronwaarde bepalen.
            try { grid.CommitEdit(); } catch { }
        }
    }

    void FinishHourTemplateEditor()
    {
        CommitGridEditor(HourElementsGrid);
        if (HourTemplatesList?.SelectedItem is not HourTemplateModel h) return;

        var requestedName = HourTemplateNameEdit?.Text?.Trim() ?? h.Name;
        if (!string.IsNullOrWhiteSpace(requestedName) && !requestedName.Equals(h.Name, StringComparison.Ordinal))
        {
            var oldName = h.Name;
            h.Name = requestedName;
            PropagateHourTemplateRename(oldName, requestedName);
        }
        if (int.TryParse(HourTemplateTargetMinutesEdit?.Text, out var minutes))
            h.TargetDurationMinutes = Math.Clamp(minutes, 1, 120);
        h.FillToTargetDuration = HourTemplateFillToTargetCheck?.IsChecked == true;
        h.RepeatLastMusicBlock = HourTemplateRepeatLastBlockCheck?.IsChecked == true;
        RenumberHourElements(h);
    }

    void FinishMusicBlockEditor()
    {
        CommitGridEditor(MusicPositionsGrid);
        if (MusicBlocksList?.SelectedItem is not MusicBlockTemplate b) return;

        var requestedName = MusicBlockNameEdit?.Text?.Trim() ?? b.Name;
        if (!string.IsNullOrWhiteSpace(requestedName) && !requestedName.Equals(b.Name, StringComparison.Ordinal))
        {
            var oldName = b.Name;
            b.Name = requestedName;
            PropagateMusicBlockRename(oldName, requestedName);
        }
        for (var blockNumber = 1; blockNumber <= 20; blockNumber++) RenumberBlock(b, blockNumber);
    }

    void FinishAllTemplateEditors()
    {
        FinishHourTemplateEditor();
        FinishMusicBlockEditor();
        FinishAssignmentsGridEdit();
    }

    // 1.4.51: één centrale save-commit voor ALLE projecteditors.
    // Een WPF DataGrid/TextBox/ComboBox kan de zichtbare waarde nog in zijn editor
    // vasthouden terwijl het onderliggende model nog de vorige waarde bevat. Daarom
    // loopt iedere project-save eerst door alle bewerkbare schermen.
    void CommitAllProjectEditors()
    {
        FinishAllTemplateEditors();

        foreach (var grid in new DataGrid?[]
        {
            DatabaseSongsGrid, RulesGrid, PathMappingsGrid, RankingEntriesGrid,
            TrafficGrid, PlaylistGrid, DjPlaylistGrid, StationProfilesGrid, PlaylistVersionsGrid,
            CueMarkersGrid, MixMarkersGrid, MixPlaylistGrid
        }) CommitGridEditor(grid);

        // Ook de DJ/draaiboektekst is projectdata. De paarse Opslaan-knop bewaart de
        // tekst die nog zichtbaar in de editor staat, zelfs als 'Tekst opslaan' niet
        // afzonderlijk werd aangeklikt.
        if (_djSelectedItem is not null)
        {
            _djSelectedItem.PresenterText = DjPresenterTextEdit?.Text ?? _djSelectedItem.PresenterText;
            _djSelectedItem.IntroText = DjIntroTextEdit?.Text ?? _djSelectedItem.IntroText;
            _djSelectedItem.OutroText = DjOutroTextEdit?.Text ?? _djSelectedItem.OutroText;
            _djSelectedItem.DjNotes = DjNotesEdit?.Text ?? _djSelectedItem.DjNotes;
        }

        // Geselecteerde database-itemregels zijn een formulier en geen DataGrid-binding.
        // Sla geldige zichtbare waarden mee op wanneer de gebruiker niet eerst expliciet
        // op 'Planningregels opslaan' heeft geklikt.
        if (_selectedSong is not null)
        {
            if (int.TryParse(ItemPlanningWeightEdit?.Text?.Trim(), out var weight) && weight is >= 0 and <= 1000
                && int.TryParse(ItemPlanningRestEdit?.Text?.Trim(), out var rest) && rest >= 0
                && int.TryParse(ItemPlanningMaxPerHourEdit?.Text?.Trim(), out var maxPerHour) && maxPerHour >= 0
                && Song.ValidatePlanningTimeWindows(ItemPlanningWindowsEdit?.Text ?? "", out _))
            {
                _selectedSong.AutoPlanningEnabled = ItemPlanningEnabledCheck?.IsChecked == true;
                _selectedSong.PlanningStationsCsv = string.IsNullOrWhiteSpace(ItemPlanningStationsEdit?.Text) ? "Alle" : ItemPlanningStationsEdit.Text.Trim();
                _selectedSong.PlanningDaysCsv = string.IsNullOrWhiteSpace(ItemPlanningDaysEdit?.Text) ? "Ma,Di,Wo,Do,Vr,Za,Zo" : ItemPlanningDaysEdit.Text.Trim();
                _selectedSong.PlanningTimeWindows = ItemPlanningWindowsEdit?.Text?.Trim() ?? "";
                _selectedSong.PlanningProgramsCsv = string.IsNullOrWhiteSpace(ItemPlanningProgramsEdit?.Text) ? "Alle" : ItemPlanningProgramsEdit.Text.Trim();
                _selectedSong.PlanningValidFrom = ItemPlanningFromPicker?.SelectedDate?.Date;
                _selectedSong.PlanningValidTo = ItemPlanningToPicker?.SelectedDate?.Date;
                _selectedSong.PlanningWeight = weight;
                _selectedSong.PlanningMinimumRestMinutes = rest;
                _selectedSong.PlanningMaxPerHour = maxPerHour;
            }
        }

        // Profieleditors bewaren hun velden normaal via hun eigen knop. Bij de globale
        // paarse Opslaan-knop nemen we de zichtbare waarden óók mee, zodat niets verloren
        // gaat wanneer de gebruiker rechtstreeks van scherm wisselt of afsluit.
        if (TuneProfilesList?.SelectedItem is TuneOfWeekProfile) SaveTuneProfile_Click(this, new RoutedEventArgs());
        if (JingleProfilesList?.SelectedItem is JinglePlanningProfile) SaveJingleProfile_Click(this, new RoutedEventArgs());
        if (TothProfilesList?.SelectedItem is TothProfile) SaveTothProfile_Click(this, new RoutedEventArgs());
        CommitSeasonEditorForProjectSave182();
        CommitIssueEditor184(false);
        CommitExternalEditorsForProjectSave1504();

        // De hitlijstinstellingen rechts zijn eveneens formulierwaarden.
        if (_activeRankedList is not null && ChartNameEdit is not null)
            SaveWeeklyChartSettings_Click(this, new RoutedEventArgs());

        CommitSelectedStationEditorForProjectSave();
    }

    void CommitSelectedStationEditorForProjectSave()
    {
        if (SelectedStation is not Station station || StationNameEdit is null) return;

        var oldName = station.Name;
        var requestedName = StationNameEdit.Text.Trim();
        // Een ongeldige half-ingevulde naam mag een volledige project-save niet blokkeren.
        // In dat geval bewaren we alle overige stationsvelden en behouden we de vorige naam.
        var newName = !string.IsNullOrWhiteSpace(requestedName)
                      && !_stations.Any(x => !ReferenceEquals(x, station) && x.Name.Equals(requestedName, StringComparison.OrdinalIgnoreCase))
            ? requestedName
            : oldName;

        station.Name = newName;
        station.Code = StationCodeEdit?.Text?.Trim() ?? station.Code;
        station.Description = StationDescriptionEdit?.Text?.Trim() ?? station.Description;
        station.DefaultTargetRotationMinutes = ParseStationInt(StationTargetRotationEdit?.Text, station.DefaultTargetRotationMinutes, 15, 10080);
        station.DefaultMinimumRotationMinutes = ParseStationInt(StationMinRotationEdit?.Text, station.DefaultMinimumRotationMinutes, 0, 10080);
        station.DefaultMaximumRotationMinutes = ParseStationInt(StationMaxRotationEdit?.Text, station.DefaultMaximumRotationMinutes, station.DefaultMinimumRotationMinutes, 20160);
        station.SameHourProtectionDays = ParseStationInt(StationSameHourDaysEdit?.Text, station.SameHourProtectionDays, 0, 60);
        station.SameHourToleranceMinutes = ParseStationInt(StationSameHourToleranceEdit?.Text, station.SameHourToleranceMinutes, 0, 180);
        station.RotationRandomnessPercent = ParseStationInt(StationRandomnessEdit?.Text, station.RotationRandomnessPercent, 0, 100);
        station.BalancedRotationEnabled = StationBalancedRotationCheck?.IsChecked == true;
        if (StationNamesEqual(oldName, CurrentStation) || StationNamesEqual(newName, CurrentStation))
            station.AdvertTpiFolder = AdvertFolderEdit?.Text?.Trim() ?? station.AdvertTpiFolder;

        if (!oldName.Equals(newName, StringComparison.OrdinalIgnoreCase))
        {
            foreach (var song in _songs) foreach (var profile in song.StationProfiles.Where(x => x.StationName.Equals(oldName, StringComparison.OrdinalIgnoreCase))) profile.StationName = newName;
            foreach (var a in _assignments.Where(x => x.StationName.Equals(oldName, StringComparison.OrdinalIgnoreCase))) a.StationName = newName;
            foreach (var h in _hourTemplates.Where(x => x.StationName.Equals(oldName, StringComparison.OrdinalIgnoreCase))) h.StationName = newName;
            foreach (var b in _musicBlocks.Where(x => x.StationName.Equals(oldName, StringComparison.OrdinalIgnoreCase))) b.StationName = newName;
            foreach (var t in _tothProfiles.Where(x => x.Station.Equals(oldName, StringComparison.OrdinalIgnoreCase))) t.Station = newName;
            foreach (var t in _tuneProfiles.Where(x => x.Station.Equals(oldName, StringComparison.OrdinalIgnoreCase))) t.Station = newName;
            foreach (var j in _jingleProfiles.Where(x => x.Station.Equals(oldName, StringComparison.OrdinalIgnoreCase))) j.Station = newName;
            foreach (var season in _seasonProfiles.Where(x => x.Station.Equals(oldName, StringComparison.OrdinalIgnoreCase))) season.Station = newName;
            foreach (var traffic in _traffic.Where(x => x.Station.Equals(oldName, StringComparison.OrdinalIgnoreCase))) traffic.Station = newName;
            foreach (var external in _settings.ExternalItemProfiles.Where(x => x.StationName.Equals(oldName, StringComparison.OrdinalIgnoreCase))) external.StationName = newName;
            SyncRuleStationNames170(station);
        }
    }

    void PrepareTemplateEditorsForPlanning()
    {
        // Planning leest rechtstreeks uit de in-memory editors. Door hier zowel templates
        // als het zichtbare jingleprofiel te committen, geldt zelfs een zojuist gekozen
        // station/map/selectiemodus meteen voor Plan uur / Plan dag / Plan periode.
        FinishAllTemplateEditors();
        if (JingleProfilesList?.SelectedItem is JinglePlanningProfile jingleProfile)
            CommitJingleProfileEditor(jingleProfile, false);
        CommitExternalEditorsForProjectSave1504();
        RefreshTemplateChoices();
        RefreshPlanningAssignmentsForStation(CurrentStation);
    }

    static string ReplaceCsvToken(string csv, string oldName, string newName)
    {
        if (string.IsNullOrWhiteSpace(csv) || string.IsNullOrWhiteSpace(oldName)) return csv;
        var parts = csv.Split(',', StringSplitOptions.TrimEntries).ToList();
        var changed = false;
        for (var i = 0; i < parts.Count; i++)
            if (parts[i].Equals(oldName, StringComparison.OrdinalIgnoreCase))
            {
                parts[i] = newName;
                changed = true;
            }
        return changed ? string.Join(',', parts) : csv;
    }

    void RenameRuleScopeReferences(string oldName, string newName, bool musicBlock)
    {
        void Walk(IEnumerable<RuleTreeItem> groups)
        {
            foreach (var group in groups)
            {
                foreach (var rule in group.Rules)
                {
                    var applicable = musicBlock
                        ? rule.Scope is RuleScope.MusicBlock or RuleScope.Program
                        : rule.Scope == RuleScope.Program;
                    if (applicable && rule.ScopeValue.Equals(oldName, StringComparison.OrdinalIgnoreCase))
                        rule.ScopeValue = newName;
                }
                Walk(group.Children);
            }
        }
        Walk(_ruleGroups);
    }

    void PropagateHourTemplateRename(string oldName, string newName)
    {
        if (string.IsNullOrWhiteSpace(oldName) || string.IsNullOrWhiteSpace(newName) || oldName.Equals(newName, StringComparison.OrdinalIgnoreCase)) return;
        foreach (var assignment in _assignments.Where(x => x.PlaylistTemplate.Equals(oldName, StringComparison.OrdinalIgnoreCase))) assignment.PlaylistTemplate = newName;
        foreach (var hour in _hours.Where(x => x.TemplateName.Equals(oldName, StringComparison.OrdinalIgnoreCase))) hour.TemplateName = newName;
        foreach (var plan in _periodPlans.Values)
            foreach (var hour in plan.Where(x => x.TemplateName.Equals(oldName, StringComparison.OrdinalIgnoreCase))) hour.TemplateName = newName;
        foreach (var stationPlan in _periodPlansByStation.Values)
            foreach (var plan in stationPlan.Values)
                foreach (var hour in plan.Where(x => x.TemplateName.Equals(oldName, StringComparison.OrdinalIgnoreCase))) hour.TemplateName = newName;
        foreach (var profile in _tothProfiles.Where(x => x.ProgramOrTemplate.Equals(oldName, StringComparison.OrdinalIgnoreCase))) profile.ProgramOrTemplate = newName;
        foreach (var profile in _jingleProfiles.Where(x => x.ProgramOrTemplate.Equals(oldName, StringComparison.OrdinalIgnoreCase))) profile.ProgramOrTemplate = newName;
        foreach (var song in _songs) song.PlanningProgramsCsv = ReplaceCsvToken(song.PlanningProgramsCsv, oldName, newName);
        RenameRuleScopeReferences(oldName, newName, false);
        _assignmentScheduleDirty = true;
        RefreshAssignmentsViewSafe();
        RefreshPlanningAssignmentsForStation(CurrentStation);
    }

    void PropagateMusicBlockRename(string oldName, string newName)
    {
        if (string.IsNullOrWhiteSpace(oldName) || string.IsNullOrWhiteSpace(newName) || oldName.Equals(newName, StringComparison.OrdinalIgnoreCase)) return;
        foreach (var assignment in _assignments.Where(x => x.MusicTemplate.Equals(oldName, StringComparison.OrdinalIgnoreCase))) assignment.MusicTemplate = newName;
        foreach (var template in _hourTemplates)
            foreach (var element in template.Elements.Where(x => x.Type.Equals("Muziekblok", StringComparison.OrdinalIgnoreCase)))
            {
                if (element.MusicTemplateName.Equals(oldName, StringComparison.OrdinalIgnoreCase)) element.MusicTemplateName = newName;
                if (element.UseRosterMusicTemplate == false && element.Reference.Equals(oldName, StringComparison.OrdinalIgnoreCase)) element.Reference = newName;
            }
        foreach (var hour in _hours.Where(x => x.MusicTemplateName.Equals(oldName, StringComparison.OrdinalIgnoreCase))) hour.MusicTemplateName = newName;
        foreach (var plan in _periodPlans.Values)
            foreach (var hour in plan.Where(x => x.MusicTemplateName.Equals(oldName, StringComparison.OrdinalIgnoreCase))) hour.MusicTemplateName = newName;
        foreach (var stationPlan in _periodPlansByStation.Values)
            foreach (var plan in stationPlan.Values)
                foreach (var hour in plan.Where(x => x.MusicTemplateName.Equals(oldName, StringComparison.OrdinalIgnoreCase))) hour.MusicTemplateName = newName;
        foreach (var profile in _jingleProfiles.Where(x => x.ProgramOrTemplate.Equals(oldName, StringComparison.OrdinalIgnoreCase))) profile.ProgramOrTemplate = newName;
        foreach (var song in _songs) song.PlanningProgramsCsv = ReplaceCsvToken(song.PlanningProgramsCsv, oldName, newName);
        RenameRuleScopeReferences(oldName, newName, true);
        _assignmentScheduleDirty = true;
        RefreshAssignmentsViewSafe();
        RefreshPlanningAssignmentsForStation(CurrentStation);
    }

    bool SaveEditorChangesToProject(string dialogTitle)
    {
        FinishAllTemplateEditors();
        RefreshTemplateChoices();
        RefreshPlanningAssignmentsForStation(CurrentStation);
        try
        {
            if (string.IsNullOrWhiteSpace(_currentProjectPath))
            {
                var dlg = new WpfSaveFileDialog
                {
                    Filter = "Rotation One-project (*.vmp)|*.vmp",
                    FileName = "RotationOneProject.vmp",
                    Title = dialogTitle
                };
                if (dlg.ShowDialog() != true) return false;
                SaveProjectToPath(dlg.FileName, true);
            }
            else SaveProjectToPath(_currentProjectPath, false);
            return true;
        }
        catch (Exception ex)
        {
            WpfMessageBox.Show("De templatewijzigingen konden niet worden opgeslagen.\n\n" + ex.Message, dialogTitle, MessageBoxButton.OK, MessageBoxImage.Error);
            StatusText.Text = "Template opslaan mislukt: " + ex.Message;
            return false;
        }
    }

    void SaveHourTemplate_Click(object sender, RoutedEventArgs e)
    {
        if (HourTemplatesList.SelectedItem is not HourTemplateModel h) return;
        if (!SaveEditorChangesToProject("Uurtemplate opslaan")) return;
        _hourTemplatesDirty = false;
        HoursGrid.Items.Refresh();
        StatusText.Text = $"Uurtemplate '{h.Name}' opgeslagen en direct actief voor nieuwe/herplande playlists.";
    }

    void SaveMusicBlock_Click(object sender, RoutedEventArgs e)
    {
        if (MusicBlocksList.SelectedItem is not MusicBlockTemplate b) return;
        if (!SaveEditorChangesToProject("Muziekblok opslaan")) return;
        _musicBlocksDirty = false;
        HoursGrid.Items.Refresh();
        StatusText.Text = $"Muziekblok '{b.Name}' opgeslagen en direct actief voor nieuwe/herplande playlists.";
    }

    void HourElementsGrid_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
    {
        _hourTemplatesDirty = true;
        Dispatcher.BeginInvoke(new Action(() =>
        {
            CommitGridEditor(HourElementsGrid);
            if (HourTemplatesList.SelectedItem is HourTemplateModel h) RenumberHourElements(h);
            StatusText.Text = "Uurtemplate gewijzigd • de volgende playlistplanning gebruikt deze wijziging meteen • klik 'Uurtemplate opslaan' voor blijvende opslag.";
        }), DispatcherPriority.Background);
    }

    void MusicPositionsGrid_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
    {
        _musicBlocksDirty = true;
        Dispatcher.BeginInvoke(new Action(() =>
        {
            CommitGridEditor(MusicPositionsGrid);
            StatusText.Text = "Muziekblok gewijzigd • de volgende playlistplanning gebruikt deze wijziging meteen • klik 'Muziekblok opslaan' voor blijvende opslag.";
        }), DispatcherPriority.Background);
    }

    void FinishAssignmentsGridEdit()
    {
        // DataGrid/ICollectionView mag niet worden ververst terwijl een ComboBox- of
        // celbewerking nog actief is. Dit gebeurt vooral bij een rechtermuisklik direct
        // nadat een muziektemplate in de cel is gekozen.
        try
        {
            AssignmentsGrid?.CommitEdit(DataGridEditingUnit.Cell, true);
            AssignmentsGrid?.CommitEdit(DataGridEditingUnit.Row, true);

            if (_assignmentView is IEditableCollectionView editable)
            {
                if (editable.IsAddingNew) editable.CommitNew();
                if (editable.IsEditingItem) editable.CommitEdit();
            }
        }
        catch
        {
            // Als WPF de edit niet kan committen, beëindigen we hem gecontroleerd.
            // De weekkopie zelf mag hierdoor nooit Rotation One afsluiten.
            try { AssignmentsGrid?.CancelEdit(DataGridEditingUnit.Cell); } catch { }
            try { AssignmentsGrid?.CancelEdit(DataGridEditingUnit.Row); } catch { }
            if (_assignmentView is IEditableCollectionView editable)
            {
                try { if (editable.IsAddingNew) editable.CancelNew(); } catch { }
                try { if (editable.IsEditingItem) editable.CancelEdit(); } catch { }
            }
        }
    }

    void RefreshAssignmentsViewSafe()
    {
        FinishAssignmentsGridEdit();
        try
        {
            _assignmentView?.Refresh();
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("Refresh", StringComparison.OrdinalIgnoreCase))
        {
            // In uitzonderlijke WPF-racecondities één dispatcher-tick wachten.
            Dispatcher.BeginInvoke(new Action(() =>
            {
                FinishAssignmentsGridEdit();
                try { _assignmentView?.Refresh(); } catch { }
            }), DispatcherPriority.DataBind);
        }
    }

    bool AssignmentMatchesSelectedStation(object item)
    {
        if (item is not VisualTemplateAssignment assignment) return false;
        var station = AssignmentStationBox?.SelectedItem?.ToString() ?? CurrentStation;
        return assignment.StationName.Equals(station, StringComparison.OrdinalIgnoreCase);
    }

    IEnumerable<MusicBlockTemplate> ResolveMusicBlocksForStation(string? station)
    {
        var name = string.IsNullOrWhiteSpace(station) ? CurrentStation : station!;
        return _musicBlocks.Where(x => MusicBlockMatchesStation(x, name));
    }

    IEnumerable<HourTemplateModel> ResolveHourTemplatesForStation(string? station)
    {
        var name = string.IsNullOrWhiteSpace(station) ? CurrentStation : station!;
        return _hourTemplates.Where(x => HourTemplateMatchesStation(x, name));
    }

    VisualTemplateAssignment? FindAssignment(string station, DayOfWeek day, int hour)
        => _assignments.FirstOrDefault(x => x.StationName.Equals(station, StringComparison.OrdinalIgnoreCase) && x.Day == day && x.Hour == hour)
           ?? _assignments.FirstOrDefault(x => (x.StationName.Equals("Alle zenders", StringComparison.OrdinalIgnoreCase) || x.StationName.Equals("Alle", StringComparison.OrdinalIgnoreCase)) && x.Day == day && x.Hour == hour);

    void RefreshPlanningAssignmentsForStation(string station)
    {
        if (string.IsNullOrWhiteSpace(station)) station = CurrentStation;

        var fallbackHourTemplate = ResolveHourTemplatesForStation(station).FirstOrDefault()?.Name ?? "";
        var fallbackMusicTemplate = ResolveMusicBlocksForStation(station).FirstOrDefault()?.Name ?? "";

        void ApplyToHour(HourBlock hour)
        {
            if (!StationNamesEqual(hour.Station, station)) return;
            var assignment = FindAssignment(station, hour.HourStart.DayOfWeek, hour.HourStart.Hour);
            hour.TemplateName = !string.IsNullOrWhiteSpace(assignment?.PlaylistTemplate)
                ? assignment!.PlaylistTemplate
                : fallbackHourTemplate;
            hour.MusicTemplateName = !string.IsNullOrWhiteSpace(assignment?.MusicTemplate)
                ? assignment!.MusicTemplate
                : fallbackMusicTemplate;
            hour.TransitionTemplateName = assignment?.TransitionTemplate ?? "";
            hour.BoundaryMinute = assignment?.BoundaryMinute ?? 58;
            hour.ForceNextHour = assignment?.ForceNextHour ?? true;
        }

        foreach (var hour in _hours) ApplyToHour(hour);
        foreach (var plan in _periodPlans.Values)
            foreach (var hour in plan) ApplyToHour(hour);

        if (_periodPlansByStation.TryGetValue(station, out var stationPlans))
            foreach (var plan in stationPlans.Values)
                foreach (var hour in plan) ApplyToHour(hour);

        HoursGrid.Items.Refresh();
        if (HoursGrid.SelectedItem is HourBlock selected && StationNamesEqual(selected.Station, station))
        {
            SelectedHourTitle.Text = $"{PlanningDate:dddd dd MMMM} • {selected.HourText} • {station}";
            HourSummaryText.Text = $"{selected.Items.Count} items • uurtemplate {selected.TemplateName} • muziekblok {selected.MusicTemplateName}";
            PlaylistMusicBlockBox.ItemsSource = _musicBlocks
                .OrderByDescending(x => StationNamesEqual(x.StationName, selected.Station))
                .ThenBy(x => x.Name)
                .ToList();
            PlaylistMusicBlockBox.SelectedItem = _musicBlocks.FirstOrDefault(x =>
                x.Name.Equals(selected.MusicTemplateName, StringComparison.OrdinalIgnoreCase));
        }
    }

    void AssignmentsGrid_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
    {
        var station = AssignmentStationBox.SelectedItem?.ToString() ?? CurrentStation;
        _assignmentScheduleDirty = true;
        Dispatcher.BeginInvoke(new Action(() =>
        {
            // CellEditEnding wordt aangeroepen vóór WPF de editor volledig terug naar het
            // gebonden object heeft geschreven. Eén dispatcher-tick later is de waarde
            // definitief gecommit en kan de planner veilig met de nieuwe keuze werken.
            try
            {
                AssignmentsGrid?.CommitEdit(DataGridEditingUnit.Cell, true);
                AssignmentsGrid?.CommitEdit(DataGridEditingUnit.Row, true);
            }
            catch { }
            RefreshPlanningAssignmentsForStation(station);
            RefreshTemplateChoices();
            if (_assignmentScheduleDirty)
                StatusText.Text = $"Toewijzingsrooster van {station} gewijzigd • klik 'Rooster opslaan' om deze wijzigingen in het projectbestand te bewaren.";
        }), DispatcherPriority.Background);
    }

    void SaveAssignmentSchedule_Click(object sender, RoutedEventArgs e)
    {
        var station = AssignmentStationBox.SelectedItem?.ToString() ?? CurrentStation;
        FinishAssignmentsGridEdit();
        RefreshPlanningAssignmentsForStation(station);
        RefreshTemplateChoices();

        try
        {
            if (string.IsNullOrWhiteSpace(_currentProjectPath))
            {
                var dlg = new WpfSaveFileDialog
                {
                    Filter = "Rotation One-project (*.vmp)|*.vmp",
                    FileName = "RotationOneProject.vmp",
                    Title = "Toewijzingsrooster opslaan in Rotation One-project"
                };
                if (dlg.ShowDialog() != true)
                {
                    StatusText.Text = "Roosterwijzigingen zijn nog niet op schijf opgeslagen.";
                    return;
                }
                SaveProjectToPath(dlg.FileName, true);
            }
            else
            {
                SaveProjectToPath(_currentProjectPath, false);
            }

            _assignmentScheduleDirty = false;
            var rows = _assignments.Count(x => StationNamesEqual(x.StationName, station));
            StatusText.Text = $"Toewijzingsrooster opgeslagen • {station} • {rows} uren • {_currentProjectPath}";
            AssignmentImportStatusText.Text = $"Rooster opgeslagen voor {station}: {rows} uren. De wijzigingen blijven behouden na opnieuw openen en worden gebruikt bij de volgende dag-/periodeplanning.";
        }
        catch (Exception ex)
        {
            WpfMessageBox.Show("Het toewijzingsrooster kon niet worden opgeslagen.\n\n" + ex.Message, "Rooster opslaan", MessageBoxButton.OK, MessageBoxImage.Error);
            StatusText.Text = "Rooster opslaan mislukt: " + ex.Message;
        }
    }

    void AssignmentStationBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        RefreshAssignmentsViewSafe();
        RefreshTemplateChoices();
        var station = AssignmentStationBox.SelectedItem?.ToString() ?? CurrentStation;
        var pending = _assignmentScheduleDirty ? " • wijzigingen nog niet opgeslagen" : "";
        StatusText.Text = $"Toewijzingsrooster voor {station}: {_assignments.Count(x => x.StationName.Equals(station, StringComparison.OrdinalIgnoreCase))} uren{pending}";
    }

    void BuildAssignmentWeek_Click(object sender, RoutedEventArgs e)
    {
        var station = AssignmentStationBox.SelectedItem?.ToString() ?? CurrentStation;
        foreach (var oldRow in _assignments.Where(x => x.StationName.Equals(station, StringComparison.OrdinalIgnoreCase)).ToList()) _assignments.Remove(oldRow);
        var firstHourTemplate = ResolveHourTemplatesForStation(station).FirstOrDefault();
        var firstMusicTemplate = ResolveMusicBlocksForStation(station).FirstOrDefault() ?? _musicBlocks.FirstOrDefault();
        foreach (DayOfWeek d in Enum.GetValues(typeof(DayOfWeek)))
            for (int h = 0; h < 24; h++)
                _assignments.Add(new VisualTemplateAssignment { StationName = station, Day = d, Hour = h, PlaylistTemplate = firstHourTemplate?.Name ?? "", MusicTemplate = firstMusicTemplate?.Name ?? "", TransitionTemplate = _templates.FirstOrDefault(x => x.Kind == TemplateKind.Transition)?.Name ?? "", BoundaryMinute = 58, ForceNextHour = true });
        _assignmentScheduleDirty = true;
        RefreshAssignmentsViewSafe();
        RefreshPlanningAssignmentsForStation(station);
        StatusText.Text = $"Nieuw weekrooster voor {station} gemaakt • nog niet opgeslagen.";
    }

    void CopyMondayToWeekdays_Click(object sender, RoutedEventArgs e)
    {
        var station = AssignmentStationBox.SelectedItem?.ToString() ?? CurrentStation;
        var mon = _assignments.Where(x => x.StationName.Equals(station, StringComparison.OrdinalIgnoreCase) && x.Day == DayOfWeek.Monday).ToList();
        foreach (var d in new[] { DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday })
            foreach (var m in mon)
            {
                var t = _assignments.FirstOrDefault(x => x.StationName.Equals(station, StringComparison.OrdinalIgnoreCase) && x.Day == d && x.Hour == m.Hour);
                if (t != null) { t.PlaylistTemplate = m.PlaylistTemplate; t.MusicTemplate = m.MusicTemplate; t.TransitionTemplate = m.TransitionTemplate; t.BoundaryMinute = m.BoundaryMinute; t.ForceNextHour = m.ForceNextHour; }
            }
        _assignmentScheduleDirty = true;
        RefreshAssignmentsViewSafe();
        RefreshPlanningAssignmentsForStation(station);
        StatusText.Text = $"Maandag naar werkdagen gekopieerd voor {station} • nog niet opgeslagen.";
    }

    void AssignmentsGrid_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        FinishAssignmentsGridEdit();
        var row = FindVisualParent<DataGridRow>(e.OriginalSource as DependencyObject);
        if (row?.Item is not VisualTemplateAssignment assignment) return;

        // Een rechtermuisklik werkt steeds op de rij onder de muis. Zo wordt niet
        // per ongeluk het muziektemplate van een eerder geselecteerd uur gekopieerd.
        AssignmentsGrid.SelectedItem = assignment;
        row.IsSelected = true;
        AssignmentsGrid.ScrollIntoView(assignment);
    }

    void CopyHourTemplateToWeek_Click(object sender, RoutedEventArgs e)
    {
        FinishAssignmentsGridEdit();
        if (AssignmentsGrid.SelectedItem is not VisualTemplateAssignment source)
        {
            WpfMessageBox.Show("Selecteer eerst een uur in het toewijzingsrooster.", "Uurtemplate kopiëren", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (string.IsNullOrWhiteSpace(source.PlaylistTemplate))
        {
            WpfMessageBox.Show("Dit uur heeft nog geen uurtemplate. Kies eerst een uurtemplate en probeer daarna opnieuw.", "Uurtemplate kopiëren", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var station = !string.IsNullOrWhiteSpace(source.StationName)
            ? source.StationName
            : (AssignmentStationBox.SelectedItem?.ToString() ?? CurrentStation);

        var targets = ShowAssignmentWeekCopyDialog(source, station, source.PlaylistTemplate, "uurtemplate", "Uurtemplate kopiëren");
        if (targets is null) return;

        try
        {
            EnsureAssignmentWeekRows(station);
            var changed = 0;
            foreach (var target in targets)
            {
                if (target.Day == source.Day && target.Hour == source.Hour) continue;

                var row = _assignments.FirstOrDefault(x =>
                    x.StationName.Equals(station, StringComparison.OrdinalIgnoreCase)
                    && x.Day == target.Day
                    && x.Hour == target.Hour);
                if (row is null) continue;

                if (!string.Equals(row.PlaylistTemplate, source.PlaylistTemplate, StringComparison.OrdinalIgnoreCase))
                {
                    row.PlaylistTemplate = source.PlaylistTemplate;
                    changed++;
                }
            }

            _assignmentScheduleDirty = changed > 0 || _assignmentScheduleDirty;
            RefreshAssignmentsViewSafe();
            RefreshTemplateChoices();
            RefreshPlanningAssignmentsForStation(station);
            AssignmentImportStatusText.Text = $"Uurtemplate ‘{source.PlaylistTemplate}’ gekopieerd vanaf {source.DayText} {source.HourText} naar {changed} ander(e) uur/uren van station {station}. Alleen Uurtemplate is gewijzigd.";
            StatusText.Text = $"{changed} uurtemplate-toewijzingen bijgewerkt voor {station}.";
        }
        catch (Exception ex)
        {
            DiagnosticBox.AppendText($"Uurtemplate weekkopie fout: {ex}\n");
            WpfMessageBox.Show(
                "Het uurtemplate kon niet naar de gekozen uren worden gekopieerd. Rotation One blijft actief.\n\n" + ex.Message,
                "Uurtemplate kopiëren", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    void CopyMusicTemplateToWeek_Click(object sender, RoutedEventArgs e)
    {
        FinishAssignmentsGridEdit();
        if (AssignmentsGrid.SelectedItem is not VisualTemplateAssignment source)
        {
            WpfMessageBox.Show("Selecteer eerst een uur in het toewijzingsrooster.", "Muziektemplate kopiëren", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (string.IsNullOrWhiteSpace(source.MusicTemplate))
        {
            WpfMessageBox.Show("Dit uur heeft nog geen standaard muziektemplate. Kies eerst een muziektemplate en probeer daarna opnieuw.", "Muziektemplate kopiëren", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var station = !string.IsNullOrWhiteSpace(source.StationName)
            ? source.StationName
            : (AssignmentStationBox.SelectedItem?.ToString() ?? CurrentStation);

        var targets = ShowAssignmentWeekCopyDialog(source, station, source.MusicTemplate, "muziektemplate", "Muziektemplate kopiëren");
        if (targets is null) return;

        try
        {
            EnsureAssignmentWeekRows(station);
            var changed = 0;
            foreach (var target in targets)
            {
                // De broncel zelf hoeft niet opnieuw geschreven te worden.
                if (target.Day == source.Day && target.Hour == source.Hour) continue;

                var row = _assignments.FirstOrDefault(x =>
                    x.StationName.Equals(station, StringComparison.OrdinalIgnoreCase)
                    && x.Day == target.Day
                    && x.Hour == target.Hour);
                if (row is null) continue;

                if (!string.Equals(row.MusicTemplate, source.MusicTemplate, StringComparison.OrdinalIgnoreCase))
                {
                    row.MusicTemplate = source.MusicTemplate;
                    changed++;
                }
            }

            _assignmentScheduleDirty = changed > 0 || _assignmentScheduleDirty;
            RefreshAssignmentsViewSafe();
            RefreshTemplateChoices();
            RefreshPlanningAssignmentsForStation(station);
            AssignmentImportStatusText.Text = $"Muziektemplate ‘{source.MusicTemplate}’ gekopieerd vanaf {source.DayText} {source.HourText} naar {changed} ander(e) uur/uren van station {station}. Alleen Standaard muziekblok is gewijzigd.";
            StatusText.Text = $"{changed} muziektemplate-toewijzingen bijgewerkt voor {station}.";
        }
        catch (Exception ex)
        {
            DiagnosticBox.AppendText($"Muziektemplate weekkopie fout: {ex}\n");
            WpfMessageBox.Show(
                "Het muziektemplate kon niet naar de gekozen uren worden gekopieerd. Rotation One blijft actief.\n\n" + ex.Message,
                "Muziektemplate kopiëren", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    IReadOnlyList<(DayOfWeek Day, int Hour)>? ShowAssignmentWeekCopyDialog(VisualTemplateAssignment source, string station, string assignmentValue, string assignmentLabel, string dialogCaption)
    {
        var days = new[]
        {
            DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday,
            DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday
        };
        var dayNames = new Dictionary<DayOfWeek, string>
        {
            [DayOfWeek.Monday] = "Maandag", [DayOfWeek.Tuesday] = "Dinsdag",
            [DayOfWeek.Wednesday] = "Woensdag", [DayOfWeek.Thursday] = "Donderdag",
            [DayOfWeek.Friday] = "Vrijdag", [DayOfWeek.Saturday] = "Zaterdag",
            [DayOfWeek.Sunday] = "Zondag"
        };

        var bg = TryFindResource("Bg") as Brush ?? new SolidColorBrush(Color.FromRgb(9, 17, 32));
        var panelBrush = TryFindResource("Panel") as Brush ?? new SolidColorBrush(Color.FromRgb(16, 29, 49));
        var textBrush = TryFindResource("Text") as Brush ?? Brushes.White;
        var mutedBrush = TryFindResource("Muted") as Brush ?? new SolidColorBrush(Color.FromRgb(160, 178, 204));
        var borderBrush = TryFindResource("Border") as Brush ?? new SolidColorBrush(Color.FromRgb(45, 66, 94));

        var dialog = new Window
        {
            Title = $"{dialogCaption} naar andere uren",
            Owner = this,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Width = 1180,
            Height = 610,
            MinWidth = 900,
            MinHeight = 500,
            Background = bg,
            Foreground = textBrush,
            ShowInTaskbar = false
        };

        var shell = new Grid { Margin = new Thickness(18) };
        shell.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        shell.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        shell.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        shell.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var intro = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
        intro.Children.Add(new TextBlock
        {
            Text = assignmentValue,
            FontSize = 21,
            FontWeight = FontWeights.SemiBold,
            Foreground = textBrush
        });
        intro.Children.Add(new TextBlock
        {
            Text = $"Bron: {source.DayText} {source.HourText} • station {station} • vink hieronder exact de uren aan die hetzelfde {assignmentLabel} moeten krijgen.",
            Foreground = mutedBrush,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 3, 0, 0)
        });
        Grid.SetRow(intro, 0);
        shell.Children.Add(intro);

        var checkboxes = new Dictionary<(DayOfWeek Day, int Hour), CheckBox>();

        void SetCells(Func<DayOfWeek, int, bool> selector, bool value, bool clearFirst = false)
        {
            if (clearFirst)
                foreach (var cb in checkboxes.Values.Where(x => x.IsEnabled)) cb.IsChecked = false;
            foreach (var pair in checkboxes)
                if (pair.Value.IsEnabled && selector(pair.Key.Day, pair.Key.Hour)) pair.Value.IsChecked = value;
        }

        var presets = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
        WpfButton AddPreset(string caption, Action action)
        {
            var b = new WpfButton { Content = caption, Margin = new Thickness(3), Padding = new Thickness(10, 6, 10, 6) };
            b.Click += (_, _) => action();
            presets.Children.Add(b);
            return b;
        }
        AddPreset("Niets", () => SetCells((_, _) => true, false));
        AddPreset("Alles", () => SetCells((_, _) => true, true));
        AddPreset("Zelfde uur • hele week", () => SetCells((_, h) => h == source.Hour, true, true));
        AddPreset("Zelfde uur • werkdagen", () => SetCells((d, h) => h == source.Hour && (d == DayOfWeek.Monday || d == DayOfWeek.Tuesday || d == DayOfWeek.Wednesday || d == DayOfWeek.Thursday || d == DayOfWeek.Friday), true, true));
        AddPreset("Zelfde uur • weekend", () => SetCells((d, h) => h == source.Hour && (d == DayOfWeek.Saturday || d == DayOfWeek.Sunday), true, true));
        AddPreset("Hele brondag", () => SetCells((d, _) => d == source.Day, true, true));
        Grid.SetRow(presets, 1);
        shell.Children.Add(presets);

        var matrixBorder = new Border
        {
            Background = panelBrush,
            BorderBrush = borderBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(8)
        };
        var scroller = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        var matrix = new Grid { MinWidth = 1020 };
        matrix.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(112) });
        for (var h = 0; h < 24; h++) matrix.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(38) });
        matrix.RowDefinitions.Add(new RowDefinition { Height = new GridLength(38) });
        foreach (var _ in days) matrix.RowDefinitions.Add(new RowDefinition { Height = new GridLength(42) });

        var corner = new TextBlock
        {
            Text = "Dag / uur",
            VerticalAlignment = VerticalAlignment.Center,
            FontWeight = FontWeights.SemiBold,
            Foreground = mutedBrush,
            Margin = new Thickness(6, 0, 0, 0)
        };
        Grid.SetRow(corner, 0); Grid.SetColumn(corner, 0); matrix.Children.Add(corner);

        for (var hour = 0; hour < 24; hour++)
        {
            var h = hour;
            var hb = new WpfButton
            {
                Content = $"{hour:00}",
                Margin = new Thickness(1),
                Padding = new Thickness(2),
                ToolTip = $"Klik om {hour:00}:00 op alle dagen aan/uit te zetten"
            };
            hb.Click += (_, _) =>
            {
                var enabled = new List<CheckBox>();
                foreach (var day in days)
                    if (checkboxes.TryGetValue((day, h), out var cb) && cb.IsEnabled)
                        enabled.Add(cb);
                var newValue = enabled.Any(x => x.IsChecked != true);
                foreach (var cb in enabled) cb.IsChecked = newValue;
            };
            Grid.SetRow(hb, 0); Grid.SetColumn(hb, hour + 1); matrix.Children.Add(hb);
        }

        for (var r = 0; r < days.Length; r++)
        {
            var day = days[r];
            var rowIndex = r + 1;
            var db = new WpfButton
            {
                Content = dayNames[day],
                Margin = new Thickness(1),
                Padding = new Thickness(6, 3, 6, 3),
                HorizontalContentAlignment = HorizontalAlignment.Left,
                ToolTip = $"Klik om alle uren van {dayNames[day]} aan/uit te zetten"
            };
            db.Click += (_, _) =>
            {
                var enabled = new List<CheckBox>();
                for (var h = 0; h < 24; h++)
                    if (checkboxes.TryGetValue((day, h), out var cb) && cb.IsEnabled)
                        enabled.Add(cb);
                var newValue = enabled.Any(x => x.IsChecked != true);
                foreach (var cb in enabled) cb.IsChecked = newValue;
            };
            Grid.SetRow(db, rowIndex); Grid.SetColumn(db, 0); matrix.Children.Add(db);

            for (var hour = 0; hour < 24; hour++)
            {
                var isSource = day == source.Day && hour == source.Hour;
                var cb = new CheckBox
                {
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    IsChecked = isSource,
                    IsEnabled = !isSource,
                    ToolTip = isSource
                        ? $"Bronuur: {dayNames[day]} {hour:00}:00"
                        : $"{dayNames[day]} {hour:00}:00"
                };
                checkboxes[(day, hour)] = cb;

                var cell = new Border
                {
                    BorderBrush = borderBrush,
                    BorderThickness = new Thickness(0.5),
                    Child = cb,
                    Background = isSource
                        ? (TryFindResource("AccentSoft") as Brush ?? new SolidColorBrush(Color.FromRgb(70, 55, 135)))
                        : Brushes.Transparent
                };
                Grid.SetRow(cell, rowIndex); Grid.SetColumn(cell, hour + 1); matrix.Children.Add(cell);
            }
        }

        scroller.Content = matrix;
        matrixBorder.Child = scroller;
        Grid.SetRow(matrixBorder, 2);
        shell.Children.Add(matrixBorder);

        var footer = new Grid { Margin = new Thickness(0, 12, 0, 0) };
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var help = new TextBlock
        {
            Text = "Tip: klik op een dagnaam voor de hele dag of op een uur bovenaan voor dat uur op alle dagen. De broncel blijft gemarkeerd en wordt niet gewijzigd.",
            Foreground = mutedBrush,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 12, 0)
        };
        footer.Children.Add(help);
        var actions = new StackPanel { Orientation = Orientation.Horizontal };
        var cancel = new WpfButton { Content = "Annuleren", MinWidth = 110, Margin = new Thickness(4), IsCancel = true };
        var apply = new WpfButton { Content = "Kopiëren", MinWidth = 120, Margin = new Thickness(4), IsDefault = true };
        var accepted = false;
        // DialogResult sluit een modaal WPF-venster zelf. Een extra Close() kan
        // tijdens het sluiten een InvalidOperationException veroorzaken.
        apply.Click += (_, _) => { accepted = true; dialog.DialogResult = true; };
        actions.Children.Add(cancel);
        actions.Children.Add(apply);
        Grid.SetColumn(actions, 1);
        footer.Children.Add(actions);
        Grid.SetRow(footer, 3);
        shell.Children.Add(footer);

        dialog.Content = shell;
        try
        {
            var result = dialog.ShowDialog();
            if (result != true || !accepted) return null;

            return checkboxes
                .Where(x => x.Value.IsChecked == true)
                .Select(x => (x.Key.Day, x.Key.Hour))
                .ToList();
        }
        catch (Exception ex)
        {
            DiagnosticBox.AppendText($"Weekmatrix fout: {ex}\n");
            WpfMessageBox.Show(
                "De weekmatrix kon niet worden geopend of verwerkt. Rotation One blijft actief.\n\n" + ex.Message,
                dialogCaption, MessageBoxButton.OK, MessageBoxImage.Error);
            return null;
        }
    }

    void ImportAssignmentXml_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new WpfOpenFileDialog
        {
            Filter = "mAirList muziektemplate-toewijzingen XML (*.xml)|*.xml|Alle bestanden|*.*",
            Title = "Importeer mAirList muziektemplate-rooster"
        };
        if (dlg.ShowDialog() != true) return;

        var station = AssignmentStationBox.SelectedItem?.ToString() ?? CurrentStation;
        if (string.IsNullOrWhiteSpace(station))
        {
            WpfMessageBox.Show("Kies eerst het station waarvoor je dit XML-rooster wilt importeren.", "XML import", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        try
        {
            var raw = File.ReadAllText(dlg.FileName);
            var doc = ParseTemplateAssignmentsXml(raw);
            var entries = doc.Descendants("TemplateAssignment")
                .Select(x => new
                {
                    TemplateId = TryReadXmlInt(x, "Template"),
                    Hour = TryReadXmlInt(x, "Hour"),
                    Day = TryReadXmlInt(x, "Day")
                })
                .Where(x => x.TemplateId.HasValue && x.Hour.HasValue && x.Day.HasValue)
                .Select(x => (TemplateId: (long)x.TemplateId!.Value, Hour: x.Hour!.Value, Day: x.Day!.Value))
                .ToList();

            if (entries.Count == 0)
            {
                WpfMessageBox.Show("Geen geldige <TemplateAssignment Template='…' Hour='…' Day='…'/> regels gevonden.", "XML import", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var invalid = entries.Where(x => x.Hour is < 0 or > 23 || x.Day is < 1 or > 7).ToList();
            if (invalid.Count > 0)
            {
                WpfMessageBox.Show($"Het XML-bestand bevat {invalid.Count} ongeldige regels. Hour moet 0–23 zijn en Day 1–7 (1=maandag, 7=zondag).", "XML import", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            var answer = WpfMessageBox.Show(
                $"Importeer {entries.Count} toewijzingen voor station '{station}'?\n\n" +
                "Ja = vervang de muziektemplate-kolom van het volledige weekrooster.\n" +
                "Nee = voeg samen; alleen uren uit het XML-bestand worden aangepast.\n" +
                "Annuleren = niets wijzigen.\n\n" +
                "Dagnummering: 1=maandag … 7=zondag.",
                "mAirList muziektemplate-XML importeren", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
            if (answer == MessageBoxResult.Cancel) return;
            var replace = answer == MessageBoxResult.Yes;

            EnsureAssignmentWeekRows(station);
            if (replace)
            {
                foreach (var row in _assignments.Where(x => StationNamesEqual(x.StationName, station)))
                    row.MusicTemplate = "";
            }

            var missingIds = new SortedSet<long>();
            var mappedNames = new Dictionary<long, string>();
            var applied = 0;
            foreach (var entry in entries)
            {
                var templateName = ResolveMusicTemplateNameByMairListId(entry.TemplateId);
                if (string.IsNullOrWhiteSpace(templateName))
                {
                    missingIds.Add(entry.TemplateId);
                    continue;
                }

                mappedNames[entry.TemplateId] = templateName;
                var day = MairListDayNumberToDayOfWeek(entry.Day);
                var row = _assignments.FirstOrDefault(x => StationNamesEqual(x.StationName, station) && x.Day == day && x.Hour == entry.Hour);
                if (row is null)
                {
                    row = new VisualTemplateAssignment
                    {
                        StationName = station,
                        Day = day,
                        Hour = entry.Hour,
                        BoundaryMinute = 58,
                        ForceNextHour = true
                    };
                    _assignments.Add(row);
                }
                row.MusicTemplate = templateName;
                row.Notes = $"Muziektemplate XML-import • mAirList template-ID {entry.TemplateId}";
                applied++;
            }

            _assignmentScheduleDirty = applied > 0 || _assignmentScheduleDirty;
            RefreshAssignmentsViewSafe();
            RefreshTemplateChoices();
            RefreshPlanningAssignmentsForStation(station);

            var mappingText = string.Join("\n", mappedNames.OrderBy(x => x.Key).Select(x => $"  {x.Key} → {x.Value}"));
            var missingText = missingIds.Count == 0 ? "geen" : string.Join(", ", missingIds);
            AssignmentImportStatusText.Text = $"Muziektemplate XML: {applied}/{entries.Count} toegepast • station {station} • ontbrekende muziektemplate-ID's: {missingText}";
            StatusText.Text = $"Muziektemplate-rooster XML geïmporteerd voor {station}: {applied} uren toegepast.";

            WpfMessageBox.Show(
                $"Import voltooid voor station '{station}'.\n\n" +
                $"Toegepast: {applied} van {entries.Count} regels\n" +
                $"Niet gevonden muziektemplate-ID's: {missingText}\n\n" +
                (mappingText.Length > 0 ? "Gekoppelde mAirList-ID's:\n" + mappingText + "\n\n" : "") +
                "Alleen ‘Standaard muziekblok’ is aangepast; uurtemplate, overgang, eindminuut en Forceer zijn behouden.\n" +
                "Klik op Opslaan om dit blijvend in het Rotation One-project te bewaren.",
                "XML import klaar", MessageBoxButton.OK, missingIds.Count == 0 ? MessageBoxImage.Information : MessageBoxImage.Warning);
        }
        catch (Exception ex)
        {
            WpfMessageBox.Show("Het XML-bestand kon niet worden geïmporteerd.\n\n" + ex.Message, "XML importfout", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    void ExportAssignmentXml_Click(object sender, RoutedEventArgs e)
    {
        var station = AssignmentStationBox.SelectedItem?.ToString() ?? CurrentStation;
        var rows = _assignments.Where(x => StationNamesEqual(x.StationName, station)).OrderBy(x => MairListDayOfWeekToNumber(x.Day)).ThenBy(x => x.Hour).ToList();
        if (rows.Count == 0)
        {
            WpfMessageBox.Show("Er staat nog geen weekrooster voor dit station.", "XML export", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var unresolved = new List<string>();
        var root = new XElement("TemplateAssignments");
        foreach (var row in rows)
        {
            if (string.IsNullOrWhiteSpace(row.MusicTemplate)) continue;
            var id = ResolveMusicTemplateMairListIdByName(row.MusicTemplate);
            if (!id.HasValue || id.Value <= 0)
            {
                unresolved.Add($"{row.DayText} {row.HourText}: {row.MusicTemplate}");
                continue;
            }
            root.Add(new XElement("TemplateAssignment",
                new XAttribute("Template", id.Value),
                new XAttribute("Hour", row.Hour),
                new XAttribute("Day", MairListDayOfWeekToNumber(row.Day))));
        }

        var dlg = new WpfSaveFileDialog
        {
            Filter = "XML (*.xml)|*.xml",
            FileName = $"MusicTemplateAssignments_{SanitizeAssignmentFileName(station)}.xml"
        };
        if (dlg.ShowDialog() != true) return;
        var doc = new XDocument(new XDeclaration("1.0", "UTF-8", null), root);
        doc.Save(dlg.FileName);
        AssignmentImportStatusText.Text = $"Muziektemplate XML geëxporteerd: {root.Elements().Count()} regels • niet exporteerbaar: {unresolved.Count}";
        if (unresolved.Count > 0)
            WpfMessageBox.Show("XML opgeslagen, maar lokale muziektemplates zonder originele mAirList-ID zijn overgeslagen:\n\n" + string.Join("\n", unresolved.Take(20)), "XML export", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    static XDocument ParseTemplateAssignmentsXml(string raw)
    {
        try { return XDocument.Parse(raw, LoadOptions.PreserveWhitespace); }
        catch
        {
            // Sommige browser/XML-viewers tonen een uitklapstreepje als '-<TemplateAssignments>'.
            // Accepteer ook tekst die zo gekopieerd is zonder de inhoud verder te veranderen.
            var cleaned = Regex.Replace(raw, @"(?m)^(\s*)-\s*(<\/?TemplateAssignments\b)", "$1$2");
            cleaned = Regex.Replace(cleaned, @"(?m)^(\s*)-\s*(<TemplateAssignment\b)", "$1$2");
            return XDocument.Parse(cleaned, LoadOptions.PreserveWhitespace);
        }
    }

    static int? TryReadXmlInt(XElement element, string attributeName)
        => int.TryParse(element.Attribute(attributeName)?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : null;

    void EnsureAssignmentWeekRows(string station)
    {
        foreach (DayOfWeek day in Enum.GetValues(typeof(DayOfWeek)))
            for (var hour = 0; hour < 24; hour++)
                if (!_assignments.Any(x => StationNamesEqual(x.StationName, station) && x.Day == day && x.Hour == hour))
                    _assignments.Add(new VisualTemplateAssignment { StationName = station, Day = day, Hour = hour, BoundaryMinute = 58, ForceNextHour = true });
    }

    string? ResolveMusicTemplateNameByMairListId(long id)
    {
        var local = _musicBlocks.FirstOrDefault(x => x.Id == id);
        if (local is not null) return local.Name;
        var imported = _templates.FirstOrDefault(x => x.Kind == TemplateKind.Music && x.Id == id);
        if (imported is null) return null;
        return _musicBlocks.FirstOrDefault(x => x.Name.Equals(imported.Name, StringComparison.OrdinalIgnoreCase))?.Name ?? imported.Name;
    }

    long? ResolveMusicTemplateMairListIdByName(string name)
    {
        var music = _musicBlocks.FirstOrDefault(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && x.Id > 0);
        if (music is not null) return music.Id;
        return _templates.FirstOrDefault(x => x.Kind == TemplateKind.Music && x.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && x.Id > 0)?.Id;
    }

    string? ResolvePlaylistTemplateNameByMairListId(long id)
    {
        var local = _hourTemplates.FirstOrDefault(x => x.Id == id);
        if (local is not null) return local.Name;
        var imported = _templates.FirstOrDefault(x => x.Kind == TemplateKind.Playlist && x.Id == id);
        if (imported is null) return null;
        return _hourTemplates.FirstOrDefault(x => x.Name.Equals(imported.Name, StringComparison.OrdinalIgnoreCase))?.Name ?? imported.Name;
    }

    long? ResolvePlaylistTemplateMairListIdByName(string name)
    {
        var hour = _hourTemplates.FirstOrDefault(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && x.Id > 0);
        if (hour is not null) return hour.Id;
        return _templates.FirstOrDefault(x => x.Kind == TemplateKind.Playlist && x.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && x.Id > 0)?.Id;
    }

    static DayOfWeek MairListDayNumberToDayOfWeek(int day) => day switch
    {
        1 => DayOfWeek.Monday,
        2 => DayOfWeek.Tuesday,
        3 => DayOfWeek.Wednesday,
        4 => DayOfWeek.Thursday,
        5 => DayOfWeek.Friday,
        6 => DayOfWeek.Saturday,
        7 => DayOfWeek.Sunday,
        _ => throw new ArgumentOutOfRangeException(nameof(day))
    };

    static int MairListDayOfWeekToNumber(DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => 1,
        DayOfWeek.Tuesday => 2,
        DayOfWeek.Wednesday => 3,
        DayOfWeek.Thursday => 4,
        DayOfWeek.Friday => 5,
        DayOfWeek.Saturday => 6,
        _ => 7
    };

    static string SanitizeAssignmentFileName(string value)
    {
        var invalid = IOPath.GetInvalidFileNameChars();
        var chars = value.Select(ch => invalid.Contains(ch) ? '_' : ch).ToArray();
        var cleaned = new string(chars).Trim();
        return string.IsNullOrWhiteSpace(cleaned) ? "station" : cleaned;
    }

    void ResetDefaultRuleTree()
    {
        _ruleGroups.Clear();
        var general = CreateRuleGroup170("Algemene regels", null);
        general.Rules.Add(new SchedulerRule { Name = "Zelfde titel minimaal 8 uur", Kind = RuleKind.MinimumTitleSeparation, Value = 480, HardRule = true, Penalty = 1000, StartHour = 0, EndHour = 24, DaysCsv = AllRuleDays170 });
        general.Rules.Add(new SchedulerRule { Name = "Zelfde artiest minimaal 2 uur", Kind = RuleKind.MinimumArtistSeparation, Value = 120, HardRule = true, Penalty = 500, StartHour = 0, EndHour = 24, DaysCsv = AllRuleDays170 });
        general.Rules.Add(new SchedulerRule { Name = "Maximaal 3 dezelfde categorie", Kind = RuleKind.MaximumSameCategoryInRow, Value = 3, HardRule = false, Penalty = 80, StartHour = 0, EndHour = 24, DaysCsv = AllRuleDays170 });
        var morning = CreateRuleGroup170("Werkdagen 06–10", null, 6, 10, "Ma,Di,Wo,Do,Vr");
        morning.Rules.Add(new SchedulerRule { Name = "Energie minimaal 3", Kind = RuleKind.EnergyTarget, Value = 3, HardRule = false, Penalty = 35, StartHour = 6, EndHour = 10, DaysCsv = "Ma,Di,Wo,Do,Vr" });
        _ruleGroups.Add(general);
        _ruleGroups.Add(morning);
        foreach (var station in _stations) EnsureStationRuleRoot170(station);
        RefreshRulesTree();
    }

    void RefreshRulesTree()
    {
        if (RulesTree is null) return;
        MigrateRuleStationLinks170();
        var selectedId = ((RulesTree.SelectedItem as TreeViewItem)?.Tag as RuleTreeItem)?.Id;
        RulesTree.Items.Clear();

        var filter = RulesStationFilterBox?.SelectedItem as RuleStationChoice170;
        var showAll = filter is null || filter.All;
        var showGlobal = showAll || filter?.GlobalOnly == true || filter?.StationId.HasValue == true;

        TreeViewItem BuildNode(RuleTreeItem group)
        {
            var stationText = group.StationId.HasValue ? StationLabel170(group.StationId) : "Globaal";
            var window = group.StartHour == 0 && group.EndHour == 24 && (group.DaysCsv ?? AllRuleDays170).Equals(AllRuleDays170, StringComparison.OrdinalIgnoreCase)
                ? "altijd"
                : $"{group.DaysCsv} {group.StartHour:00}:00–{group.EndHour:00}:00";
            var node = new TreeViewItem { Header = $"{group.Name} ({group.Rules.Count})  •  {window}", Tag = group, IsExpanded = true, ToolTip = $"{stationText} • {window}" };
            foreach (var child in group.Children) node.Items.Add(BuildNode(child));
            return node;
        }

        if (showGlobal)
        {
            var globalRoot = new TreeViewItem { Header = "🌐 Globaal / alle stations", IsExpanded = true, FontWeight = FontWeights.SemiBold, Tag = new RuleStationChoice170(null, "Globaal / alle stations", GlobalOnly: true) };
            foreach (var group in _ruleGroups.Where(x => !x.StationId.HasValue)) globalRoot.Items.Add(BuildNode(group));
            RulesTree.Items.Add(globalRoot);
        }

        IEnumerable<Station> stations = _stations.OrderBy(x => x.Name);
        if (!showAll && filter?.StationId.HasValue == true) stations = stations.Where(x => x.Id == filter.StationId.Value);
        else if (filter?.GlobalOnly == true) stations = Enumerable.Empty<Station>();

        foreach (var station in stations)
        {
            var stationRoot = new TreeViewItem { Header = $"📻 {station.Name}", IsExpanded = true, FontWeight = FontWeights.SemiBold, ToolTip = $"Station ID {station.Id}", Tag = new RuleStationChoice170(station.Id, station.Name) };
            foreach (var group in _ruleGroups.Where(x => x.StationId == station.Id)) stationRoot.Items.Add(BuildNode(group));
            RulesTree.Items.Add(stationRoot);
        }

        if (selectedId.HasValue) SelectRuleGroupNode170(selectedId.Value);
        else
        {
            TreeViewItem? FirstGroup(ItemCollection items)
            {
                foreach (var obj in items)
                {
                    if (obj is not TreeViewItem node) continue;
                    if (node.Tag is RuleTreeItem) return node;
                    var nested = FirstGroup(node.Items);
                    if (nested is not null) return nested;
                }
                return null;
            }
            var first = FirstGroup(RulesTree.Items);
            if (first is not null) first.IsSelected = true;
        }
        RefreshRuleCatalog();
    }

    void AddRuleGroup_Click(object sender, RoutedEventArgs e) => AddRuleGroup170(false);
    void ResetRules_Click(object sender, RoutedEventArgs e) => ResetDefaultRuleTree();
    void RulesTree_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if ((RulesTree.SelectedItem as TreeViewItem)?.Tag is RuleTreeItem g) RulesTree_SelectedGroup170(g);
    }
    void RulesGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (RulesGrid.SelectedItem is not SchedulerRule rule) { RuleHelpText.Text = "Selecteer een regel voor uitleg."; return; }
        var choice = _ruleChoices.FirstOrDefault(x => x.Value == rule.Kind);
        var station = rule.StationId.HasValue ? StationLabel170(rule.StationId) : "Globaal / alle stations";
        var validation185 = ValidateRule185(rule);
        var warning185 = validation185.Count == 0 ? "" : "\n\n⚠ " + string.Join("\n⚠ ", validation185);
        RuleHelpText.Text = choice is null ? rule.Kind.ToString() : $"{choice.Label}\n\n{choice.Explanation}\n\nInstelling: {rule.SettingDisplay}\nStation: {station}\nScope: {rule.Scope} • {rule.ScopeValue}\nActief: {rule.DaysCsv} • {rule.TimeWindowDisplay}\n\nDubbelklik de regel om hem duidelijk te bewerken. De interne Value/2e waarde-kolommen zijn niet meer nodig.{warning185}";
    }
    void AddRule_Click(object sender, RoutedEventArgs e)
    {
        if ((RulesTree.SelectedItem as TreeViewItem)?.Tag is not RuleTreeItem g) return;
        var rule = new SchedulerRule
        {
            StationId = g.StationId,
            StationName = g.StationId.HasValue ? StationLabel170(g.StationId) : "",
            StartHour = g.StartHour,
            EndHour = g.EndHour,
            DaysCsv = string.IsNullOrWhiteSpace(g.DaysCsv) ? AllRuleDays170 : g.DaysCsv
        };
        g.Rules.Add(rule);
        RulesGrid.SelectedItem = rule;
        OpenRuleEditor185(rule);
    }
    void DeleteRule_Click(object sender, RoutedEventArgs e) { if ((RulesTree.SelectedItem as TreeViewItem)?.Tag is RuleTreeItem g && RulesGrid.SelectedItem is SchedulerRule r) g.Rules.Remove(r); }

    void RefreshReports_Click(object sender, RoutedEventArgs e) => RefreshReports();
    void RefreshReports()
    {
        _reportRows.Clear(); var planned = _hours.SelectMany(x => x.Items).Where(x => x.SongId.HasValue).ToList();
        foreach (var g in _songs.Where(x => x.Active).GroupBy(x => x.Category).OrderBy(x => x.Key)) { var plays = planned.Count(x => x.Category == g.Key); var avg = plays == 0 ? 0 : 24.0 / plays; _reportRows.Add(new ReportMetric { Category = g.Key, Songs = g.Count(), PlannedPlays = plays, AverageRotationHours = avg, Status = g.Count() < 5 ? "Categorie klein" : plays == 0 ? "Niet gepland" : "OK" }); }
        ReportActiveSongs.Text = _songs.Count(x => x.Active).ToString(); ReportPlannedPlays.Text = planned.Count.ToString(); ReportRotation.Text = planned.Count == 0 ? "—" : $"{24.0 / planned.Count:0.0} u"; ReportWarnings.Text = _reportRows.Count(x => x.Status != "OK").ToString();
    }

    static string NormalizeWindowsPath(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var result = value.Trim().Trim('"').Replace('/', '\\');
        if (result.StartsWith(@"\\?\", StringComparison.OrdinalIgnoreCase)) result = result[4..];
        if (result.StartsWith("file:///", StringComparison.OrdinalIgnoreCase)) result = Uri.UnescapeDataString(result[8..]);
        else if (result.StartsWith("file://", StringComparison.OrdinalIgnoreCase)) result = Uri.UnescapeDataString(result[7..]);
        return result.Trim();
    }

    bool TryMapExact(string original, PathMapping mapping, out string translated)
    {
        translated = "";
        var cleanOriginal = NormalizeWindowsPath(original);
        var source = NormalizeWindowsPath(mapping.SourceRoot).TrimEnd('\\');
        var local = NormalizeWindowsPath(mapping.LocalRoot).TrimEnd('\\');
        if (string.IsNullOrWhiteSpace(cleanOriginal) || string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(local)) return false;

        // Normale absolute mAirList-padkoppeling.
        var exact = cleanOriginal.Equals(source, StringComparison.OrdinalIgnoreCase);
        var child = cleanOriginal.StartsWith(source + "\\", StringComparison.OrdinalIgnoreCase);
        string remainder;
        if (exact || child)
            remainder = cleanOriginal.Length == source.Length ? "" : cleanOriginal[(source.Length + 1)..];
        else if (!IOPath.IsPathRooted(cleanOriginal))
            // Sommige mAirListDB-versies bewaren alleen het pad relatief aan de storage.
            remainder = cleanOriginal.TrimStart('\\');
        else return false;

        translated = string.IsNullOrWhiteSpace(remainder) ? local : IOPath.Combine(local, remainder);
        return true;
    }

    string ResolveLocalPath(string original)
    {
        if (string.IsNullOrWhiteSpace(original)) return "";
        foreach (var mapping in _pathMappings.Where(x => x.Enabled).OrderByDescending(x => x.SourceRoot?.Length ?? 0))
            if (TryMapExact(original, mapping, out var translated)) return translated;
        return NormalizeWindowsPath(original);
    }

    // 1.4.34: één centrale resolver voor audio. Een handmatig gelokaliseerd bestand
    // heeft voorrang, daarna de lokale cache/padvertaling en pas daarna het originele
    // mAirList-pad. Hierdoor werken afspelen, waveform, AutoCue en export met dezelfde bron.
    string ResolveSongAudioPath(Song? song)
    {
        if (song is null) return "";
        var manual = NormalizeWindowsPath(song.ManualLocalFileName);
        var local = NormalizeWindowsPath(song.LocalFileName);
        var mapped = ResolveLocalPath(song.FileName);

        if (!string.IsNullOrWhiteSpace(manual) && File.Exists(manual)) return manual;
        if (!string.IsNullOrWhiteSpace(local) && File.Exists(local)) return local;
        if (!string.IsNullOrWhiteSpace(mapped) && File.Exists(mapped)) return mapped;

        // Geef bij een ontbrekend bestand het meest betekenisvolle verwachte pad terug
        // zodat de foutmelding bruikbaar blijft.
        if (!string.IsNullOrWhiteSpace(manual)) return manual;
        if (!string.IsNullOrWhiteSpace(local)) return local;
        return mapped;
    }

    static IEnumerable<string> SafeEnumerateFiles(string root)
    {
        var pending = new Stack<string>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            var folder = pending.Pop();
            string[] files;
            try { files = Directory.GetFiles(folder); } catch { files = Array.Empty<string>(); }
            foreach (var file in files) yield return file;
            string[] dirs;
            try { dirs = Directory.GetDirectories(folder); } catch { dirs = Array.Empty<string>(); }
            foreach (var dir in dirs) pending.Push(dir);
        }
    }

    static int EndingPathScore(string original, string candidate)
    {
        var a = NormalizeWindowsPath(original).Split('\\', StringSplitOptions.RemoveEmptyEntries);
        var b = NormalizeWindowsPath(candidate).Split('\\', StringSplitOptions.RemoveEmptyEntries);
        var score = 0;
        for (var i = 1; i <= Math.Min(a.Length, b.Length); i++)
        {
            if (!a[^i].Equals(b[^i], StringComparison.OrdinalIgnoreCase)) break;
            score++;
        }
        return score;
    }

    void ApplyPathMappingsToAllSongs(bool showStatus = true, bool buildFallbackIndex = true, bool verifyFileExists = true)
    {
        var enabled = _pathMappings.Where(x => x.Enabled && !string.IsNullOrWhiteSpace(x.SourceRoot) && !string.IsNullOrWhiteSpace(x.LocalRoot)).ToList();
        var mappingIndexes = new Dictionary<PathMapping, Dictionary<string, List<string>>>();
        var reachableRoots = 0;
        foreach (var mapping in enabled)
        {
            var root = NormalizeWindowsPath(mapping.LocalRoot).TrimEnd('\\');
            if (!Directory.Exists(root)) continue;
            reachableRoots++;
            if (!buildFallbackIndex) continue;
            var index = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var file in SafeEnumerateFiles(root))
            {
                var name = IOPath.GetFileName(file);
                if (!index.TryGetValue(name, out var list)) index[name] = list = new List<string>();
                list.Add(file);
            }
            mappingIndexes[mapping] = index;
        }

        var prefixMatched = 0;
        var exactFound = 0;
        var fallbackFound = 0;
        var ambiguous = 0;
        foreach (var song in _songs)
        {
            var manualPath = NormalizeWindowsPath(song.ManualLocalFileName);
            if (!string.IsNullOrWhiteSpace(manualPath) && !verifyFileExists)
            {
                song.LocalFileName = manualPath;
                song.PathResolutionInfo = "Handmatig lokaal pad (snelle start; niet gecontroleerd)";
                continue;
            }
            if (!string.IsNullOrWhiteSpace(manualPath) && File.Exists(manualPath))
            {
                song.LocalFileName = manualPath;
                song.PathResolutionInfo = "Handmatig gelokaliseerd";
                exactFound++;
                continue;
            }

            song.PathResolutionInfo = !string.IsNullOrWhiteSpace(manualPath) ? "Handmatig pad ontbreekt" : "Niet vertaald";
            song.LocalFileName = NormalizeWindowsPath(song.FileName);
            PathMapping? matchedMapping = null;
            foreach (var mapping in enabled.OrderByDescending(x => x.SourceRoot.Length))
            {
                if (!TryMapExact(song.FileName, mapping, out var translated)) continue;
                prefixMatched++;
                matchedMapping = mapping;
                song.LocalFileName = translated;
                song.PathResolutionInfo = "Niet gevonden";
                break;
            }
            if (matchedMapping is null) continue;
            if (!verifyFileExists)
            {
                song.PathResolutionInfo = "Lokaal pad vertaald (snelle start; niet gecontroleerd)";
                continue;
            }
            if (File.Exists(song.LocalFileName))
            {
                exactFound++;
                song.PathResolutionInfo = "Gevonden exact";
                continue;
            }
            if (!mappingIndexes.TryGetValue(matchedMapping, out var index))
            {
                song.PathResolutionInfo = "Lokale map niet bereikbaar";
                continue;
            }
            var fileName = IOPath.GetFileName(NormalizeWindowsPath(song.FileName));
            if (string.IsNullOrWhiteSpace(fileName) || !index.TryGetValue(fileName, out var candidates) || candidates.Count == 0) continue;
            var ranked = candidates.Select(x => new { Path = x, Score = EndingPathScore(song.FileName, x) }).OrderByDescending(x => x.Score).ToList();
            if (ranked.Count > 1 && ranked[0].Score == ranked[1].Score)
            {
                ambiguous++;
                song.PathResolutionInfo = "Meerdere bestanden";
                continue;
            }
            song.LocalFileName = ranked[0].Path;
            song.PathResolutionInfo = "Gevonden via index";
            fallbackFound++;
        }
        if (showStatus && DatabaseSongsGrid.ItemsSource is not null) DatabaseSongsGrid.Items.Refresh();
        if (showStatus)
            PathMappingStatus.Text = $"Bronregel matcht {prefixMatched} songs • lokale hoofdmappen bereikbaar {reachableRoots}/{enabled.Count} • exact gevonden {exactFound} • via lokale index {fallbackFound} • dubbelzinnig {ambiguous}." +
                (prefixMatched == 0 && _songs.Count > 0 ? $" Voorbeeld databasepad: {_songs[0].FileName}" : "");
    }

    void AddPathMapping_Click(object sender, RoutedEventArgs e)
    {
        _pathMappings.Add(new PathMapping { SourceRoot = @"G:\Muziek", LocalRoot = @"D:\Audio", Description = "Uitzendpad naar lokale testmap" });
        SaveLocalMachineProfile1515();
    }
    void DeletePathMapping_Click(object sender, RoutedEventArgs e)
    {
        if (PathMappingsGrid.SelectedItem is PathMapping m)
        {
            _pathMappings.Remove(m); ApplyPathMappingsToAllSongs(); SaveLocalMachineProfile1515();
        }
    }
    void ApplyPathMappings_Click(object sender, RoutedEventArgs e)
    {
        ApplyPathMappingsToAllSongs(); SaveLocalMachineProfile1515();
    }
    void PathMappingsGrid_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
    {
        Dispatcher.BeginInvoke(new Action(() => { ApplyPathMappingsToAllSongs(); SaveLocalMachineProfile1515(); }));
    }

    async void ReadSuspiciousDurations_Click(object sender, RoutedEventArgs e)
    {
        ApplyPathMappingsToAllSongs(false);
        var candidates = _songs.Where(x => (x.Duration <= TimeSpan.Zero || x.Duration > TimeSpan.FromMinutes(15)) && File.Exists(x.LocalFileName)).ToList();
        var updated = 0;
        foreach (var song in candidates)
        {
            PathMappingStatus.Text = $"Duur controleren {updated + 1}/{candidates.Count}: {song.Display}";
            var duration = await ReadMediaDurationAsync(song.LocalFileName);
            if (duration.HasValue && duration.Value > TimeSpan.Zero)
            {
                song.Duration = duration.Value;
                song.DurationSource = "Lokaal audiobestand";
                updated++;
            }
        }
        DatabaseSongsGrid.Items.Refresh();
        PathMappingStatus.Text = $"Duurcontrole klaar • {updated} van {candidates.Count} verdachte items bijgewerkt.";
    }

    void TestPathMapping_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedSong is null) { PathMappingStatus.Text = "Selecteer eerst een song in Database."; return; }
        _selectedSong.LocalFileName = ResolveLocalPath(_selectedSong.FileName);
        DatabaseSongsGrid.Items.Refresh();
        PathMappingStatus.Text = _selectedSong.LocalFileName + (File.Exists(_selectedSong.LocalFileName) ? "  ✓ gevonden" : "  ✗ niet gevonden");
    }

    async void ReadSelectedDuration_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedSong is null) { PathMappingStatus.Text = "Selecteer eerst een song."; return; }
        var path = ResolveSongAudioPath(_selectedSong);
        if (!File.Exists(path)) { PathMappingStatus.Text = "Audiobestand niet gevonden: " + path; return; }
        var duration = await ReadMediaDurationAsync(path);
        if (!duration.HasValue) { PathMappingStatus.Text = "Duur kon niet uit het bestand worden gelezen."; return; }
        _selectedSong.Duration = duration.Value;
        _selectedSong.DurationSource = "Lokaal audiobestand";
        DatabaseSongsGrid.Items.Refresh();
        PathMappingStatus.Text = $"Duur bijgewerkt: {_selectedSong.DurationText} • {path}";
    }

    static Task<TimeSpan?> ReadMediaDurationAsync(string path)
    {
        var tcs = new TaskCompletionSource<TimeSpan?>();
        var player = new MediaPlayer();
        EventHandler? opened = null;
        EventHandler<ExceptionEventArgs>? failed = null;
        opened = (_, _) => { var d = player.NaturalDuration.HasTimeSpan ? player.NaturalDuration.TimeSpan : (TimeSpan?)null; player.Close(); tcs.TrySetResult(d); };
        failed = (_, _) => { player.Close(); tcs.TrySetResult(null); };
        player.MediaOpened += opened; player.MediaFailed += failed; player.Open(new Uri(path));
        _ = Task.Delay(5000).ContinueWith(_ => { player.Dispatcher.Invoke(() => player.Close()); tcs.TrySetResult(null); });
        return tcs.Task;
    }

    string AdvertFolderForStation(string stationName)
    {
        var station = _stations.FirstOrDefault(x => StationNamesEqual(x.Name, stationName));
        if (station is not null && !string.IsNullOrWhiteSpace(station.AdvertTpiFolder)) return station.AdvertTpiFolder;
        return _settings.AdvertTpiFolder; // migratie/fallback voor projecten van <= 1.4.23
    }

    void SaveAdvertFolderForCurrentStation()
    {
        var folder = AdvertFolderEdit.Text.Trim();
        var station = _stations.FirstOrDefault(x => StationNamesEqual(x.Name, CurrentStation));
        if (station is not null) station.AdvertTpiFolder = folder;
        else _settings.AdvertTpiFolder = folder;
    }

    void RefreshAdvertisingStationUi()
    {
        if (AdvertFolderEdit is null) return;
        AdvertFolderEdit.Text = AdvertFolderForStation(CurrentStation);
        var station = _stations.FirstOrDefault(x => StationNamesEqual(x.Name, CurrentStation));
        if (AdvertPubInSearchBox is not null) AdvertPubInSearchBox.Text = station?.AdvertisingPubInReference ?? "";
        if (AdvertPubOutSearchBox is not null) AdvertPubOutSearchBox.Text = station?.AdvertisingPubOutReference ?? "";
        if (AdvertStationText is not null)
            AdvertStationText.Text = IsGlobalStationName(CurrentStation)
                ? "Advertentiebron: kies eerst een concreet station"
                : $"Advertentiebron voor station: {CurrentStation}";
    }

    void AdvertPubInSearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (AdvertPubInResults is not null) AdvertPubInResults.ItemsSource = GetTothJingleChoices(AdvertPubInSearchBox.Text);
    }

    void AdvertPubOutSearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (AdvertPubOutResults is not null) AdvertPubOutResults.ItemsSource = GetTothJingleChoices(AdvertPubOutSearchBox.Text);
    }

    void ApplyAdvertPubIn_Click(object sender, RoutedEventArgs e)
    {
        if (IsGlobalStationName(CurrentStation)) { WpfMessageBox.Show("Kies eerst één concreet station."); return; }
        if (AdvertPubInResults.SelectedItem is not TemplateReferenceChoice choice) { WpfMessageBox.Show("Selecteer eerst een Pub In uit de database."); return; }
        var station = _stations.FirstOrDefault(x => StationNamesEqual(x.Name, CurrentStation));
        if (station is null) return;
        station.AdvertisingPubInReference = choice.Value;
        AdvertPubInSearchBox.Text = choice.Value;
        if (!string.IsNullOrWhiteSpace(_currentProjectPath)) { try { SaveProjectToPath(_currentProjectPath, false); } catch { } }
        StatusText.Text = $"Pub In voor {CurrentStation}: {choice.Display}";
    }

    void ApplyAdvertPubOut_Click(object sender, RoutedEventArgs e)
    {
        if (IsGlobalStationName(CurrentStation)) { WpfMessageBox.Show("Kies eerst één concreet station."); return; }
        if (AdvertPubOutResults.SelectedItem is not TemplateReferenceChoice choice) { WpfMessageBox.Show("Selecteer eerst een Pub Out uit de database."); return; }
        var station = _stations.FirstOrDefault(x => StationNamesEqual(x.Name, CurrentStation));
        if (station is null) return;
        station.AdvertisingPubOutReference = choice.Value;
        AdvertPubOutSearchBox.Text = choice.Value;
        if (!string.IsNullOrWhiteSpace(_currentProjectPath)) { try { SaveProjectToPath(_currentProjectPath, false); } catch { } }
        StatusText.Text = $"Pub Out voor {CurrentStation}: {choice.Display}";
    }

    void ClearAdvertPubImaging_Click(object sender, RoutedEventArgs e)
    {
        if (IsGlobalStationName(CurrentStation)) return;
        var station = _stations.FirstOrDefault(x => StationNamesEqual(x.Name, CurrentStation));
        if (station is null) return;
        station.AdvertisingPubInReference = "";
        station.AdvertisingPubOutReference = "";
        AdvertPubInSearchBox.Text = "";
        AdvertPubOutSearchBox.Text = "";
        if (!string.IsNullOrWhiteSpace(_currentProjectPath)) { try { SaveProjectToPath(_currentProjectPath, false); } catch { } }
        StatusText.Text = $"Pub In / Pub Out voor {CurrentStation} gewist.";
    }

    void RefreshTrafficGridForStation()
    {
        if (TrafficGrid is null) return;
        var station = CurrentStation;
        TrafficGrid.ItemsSource = _traffic
            .Where(x => IsGlobalStationName(station) || string.IsNullOrWhiteSpace(x.Station) || StationNamesEqual(x.Station, station))
            .OrderBy(x => x.Start)
            .ToList();
    }

    void ChooseAdvertFolder_Click(object sender, RoutedEventArgs e)
    {
        AdvertFolderEdit.Text = ChooseFolder(AdvertFolderEdit.Text);
        SaveAdvertFolderForCurrentStation();
    }
    void ChooseRegionalFolder_Click(object sender, RoutedEventArgs e) => RegionalFolderEdit.Text = ChooseFolder(RegionalFolderEdit.Text);
    void ChooseExportFolder_Click(object sender, RoutedEventArgs e) => ExportFolderEdit.Text = ChooseFolder(ExportFolderEdit.Text);
    static string ChooseFolder(string current) { using var d = new WinForms.FolderBrowserDialog { InitialDirectory = Directory.Exists(current) ? current : "" }; return d.ShowDialog() == WinForms.DialogResult.OK ? d.SelectedPath : current; }
    async void SyncTraffic_Click(object sender, RoutedEventArgs e)
    {
        await SyncTrafficRange(PlanningDate.Date, PlanningDate.Date);
    }

    async void SyncTrafficPeriod_Click(object sender, RoutedEventArgs e)
    {
        var start = TrafficStartPicker.SelectedDate ?? PlanningDate.Date;
        var end = TrafficEndPicker.SelectedDate ?? start;
        await SyncTrafficRange(start.Date, end.Date);
    }

    async Task SyncTrafficRange(DateTime start, DateTime end)
    {
        if (end < start) (start, end) = (end, start);
        if (IsGlobalStationName(CurrentStation))
        {
            WpfMessageBox.Show("Kies eerst één concreet station. Elke zender heeft vanaf 1.4.24 zijn eigen advertentie-TPI-map.", "Advertising synchroniseren", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        SaveActiveStationPlanningContext();
        string advertFolder;
        string regionalFolder;
        if (RemoteClientService1505.IsRemoteSession)
        {
            try
            {
                StatusText.Text = "Advertising/TPI wordt vanaf Rotation One Server geladen…";
                advertFolder = await RemoteClientService1505.DownloadTrafficFolderAsync(CurrentStation, "Advert");
                regionalFolder = await RemoteClientService1505.DownloadTrafficFolderAsync(CurrentStation, "Regional");
                AdvertFolderEdit.Text = $"SERVER: {RemoteClientService1505.ServerTrafficRoot}\\Advert\\{CurrentStation}";
                RegionalFolderEdit.Text = $"SERVER: {RemoteClientService1505.ServerTrafficRoot}\\Regional\\{CurrentStation}";
            }
            catch (Exception ex)
            {
                WpfMessageBox.Show("Serverreclame kon niet worden geladen:\n\n" + ex.Message, "Advertising", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }
        }
        else
        {
            SaveAdvertFolderForCurrentStation();
            _settings.RegionalPlayoutFolder = RegionalFolderEdit.Text.Trim();
            _settings.ExportFolder = ExportFolderEdit.Text.Trim();
            advertFolder = AdvertFolderForStation(CurrentStation);
            regionalFolder = _settings.RegionalPlayoutFolder;
        }

        Func<string, string> trafficAudioResolver = RemoteClientService1505.IsRemoteSession
            ? path => RemoteClientService1505.GetAuditionAudioPath(path)
            : ResolveLocalPath;
        var adResult = TrafficSyncService.SyncAdvertisingPeriod(start, end, advertFolder, CurrentStation, trafficAudioResolver);
        var regionalResult = TrafficSyncService.SyncRegionalPeriod(start, end, regionalFolder, CurrentStation, trafficAudioResolver);

        // Alleen de verkeersdata van het actieve station en de gekozen periode vervangen.
        // Andere stations en andere datums blijven volledig bewaard.
        for (var i = _traffic.Count - 1; i >= 0; i--)
        {
            var x = _traffic[i];
            if (x.Start.Date < start.Date || x.Start.Date > end.Date) continue;
            if (!string.IsNullOrWhiteSpace(x.Station) && !StationNamesEqual(x.Station, CurrentStation)) continue;
            if (x.Source.Contains("Advert", StringComparison.OrdinalIgnoreCase)
                || x.Source.Contains("Regional", StringComparison.OrdinalIgnoreCase))
                _traffic.RemoveAt(i);
        }

        foreach (var x in adResult.Items.Concat(regionalResult.Items).OrderBy(x => x.Start))
        {
            x.Locked = true;
            x.Station = CurrentStation;
            if (RemoteClientService1505.IsRemoteSession && !string.IsNullOrWhiteSpace(x.TrafficSourceFile))
                x.TrafficSourceFile = $"SERVER:{IOPath.GetFileName(x.TrafficSourceFile)}";
            _traffic.Add(x);
        }

        var refresh = RefreshAdvertisingInPlannedRange(CurrentStation, start, end);
        RefreshTrafficGridForStation();
        if (StationNamesEqual(CurrentStation, _activeStationContext))
        {
            RestoreStationPlanningContext(CurrentStation);
            BuildDay();
        }

        var files = adResult.Files.Concat(regionalResult.Files).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        var warnings = adResult.Warnings.Concat(regionalResult.Warnings).ToList();

        // Traffic-import is programmadata, geen tijdelijke cache. Zodra een project bestaat,
        // schrijven we de nieuwe TPI-inhoud en de bijgewerkte playlists meteen terug naar .vmp.
        // Zo gaat een advertentiewijziging niet verloren wanneer Rotation One later wordt gesloten.
        if (!string.IsNullOrWhiteSpace(_currentProjectPath))
        {
            try { SaveProjectToPath(_currentProjectPath, false); }
            catch (Exception ex) { warnings.Add("Project kon na advertentie-import niet automatisch worden opgeslagen: " + ex.Message); }
        }

        var days = Math.Max(1, (end.Date - start.Date).Days + 1);
        TrafficSummaryText.Text = $"{_traffic.Count(x => string.IsNullOrWhiteSpace(x.Station) || StationNamesEqual(x.Station, CurrentStation))} items • {files} bestanden • {days} dagen";
        if (refresh.MissingBlocks > 0)
            warnings.Add($"{refresh.MissingBlocks} Advertising-blok(ken) niet vervangen: exact gelijk B-nummer ontbrak in de advertentie-TPI. B1→blok 1, B2→blok 2, enz.");

        StatusText.Text = warnings.Count == 0
            ? $"Advertising voor {CurrentStation} ingelezen • {refresh.BlocksReplaced} blokken / {refresh.SpotsInserted} spots exact op bloknummer vervangen"
            : $"Advertising voor {CurrentStation} ingelezen met {warnings.Count} waarschuwingen • {refresh.BlocksReplaced} blokken bijgewerkt";
        TrafficWarningsText.Text = string.Join(Environment.NewLine, warnings.Take(12));
    }

    static int AdvertisingBlockNumberOf(PlaylistItem item)
    {
        if (item.TemplateAdvertisingBlockNumber > 0) return item.TemplateAdvertisingBlockNumber;
        var match = Regex.Match($"{item.Notes} {item.Title}", @"(?:AdvertisingBlock=|Advertising\s*blok\s*)(\d+)", RegexOptions.IgnoreCase);
        if (match.Success && int.TryParse(match.Groups[1].Value, out var parsed)) return parsed;
        return item.TrafficBlockNumber > 0 ? item.TrafficBlockNumber : 0;
    }

    static bool IsAdvertisingGroupItem(PlaylistItem item, int blockNumber)
    {
        if (AdvertisingBlockNumberOf(item) != blockNumber) return false;
        return item.Type.Equals("Advertising", StringComparison.OrdinalIgnoreCase)
            || item.Source.StartsWith("Advertising Pub In", StringComparison.OrdinalIgnoreCase)
            || item.Source.StartsWith("Advertising Pub Out", StringComparison.OrdinalIgnoreCase);
    }

    void RemoveTrafficPeriod_Click(object sender, RoutedEventArgs e)
    {
        var start = TrafficStartPicker.SelectedDate ?? PlanningDate.Date;
        var end = TrafficEndPicker.SelectedDate ?? start;
        if (end < start) (start, end) = (end, start);
        RemoveAdvertisingFromPlannedRange(CurrentStation, start.Date, end.Date);
    }

    void RemoveTrafficDay_Click(object sender, RoutedEventArgs e) => RemoveAdvertisingFromPlannedRange(CurrentStation, PlanningDate.Date, PlanningDate.Date);

    void RemoveAdvertisingFromPlannedRange(string station, DateTime start, DateTime end)
    {
        if (IsGlobalStationName(station)) { WpfMessageBox.Show("Kies eerst één concreet station."); return; }
        SaveActiveStationPlanningContext();
        if (!_periodPlansByStation.TryGetValue(station, out var days))
        {
            StatusText.Text = "Geen opgeslagen playlists gevonden om Advertising uit te verwijderen.";
            return;
        }

        var removedBlocks = 0;
        var removedItems = 0;
        foreach (var pair in days.Where(x => x.Key.Date >= start.Date && x.Key.Date <= end.Date).ToList())
        {
            foreach (var hour in pair.Value)
            {
                var template = _hourTemplates.FirstOrDefault(t => t.Name.Equals(hour.TemplateName, StringComparison.OrdinalIgnoreCase));
                var templateBlocks = template?.Elements.Where(e => e.Type.Equals("Advertising", StringComparison.OrdinalIgnoreCase)).Select(ResolveAdvertisingBlockNumber)
                    ?? Enumerable.Empty<int>();
                var playlistBlocks = hour.Items.Where(x => x.Type.Equals("Advertising", StringComparison.OrdinalIgnoreCase)
                                                          || x.Source.StartsWith("Advertising Pub", StringComparison.OrdinalIgnoreCase))
                    .Select(AdvertisingBlockNumberOf);
                foreach (var block in templateBlocks.Concat(playlistBlocks).Where(x => x > 0).Distinct().OrderBy(x => x))
                {
                    var existing = hour.Items.Where(x => IsAdvertisingGroupItem(x, block)).OrderBy(x => x.Start).ToList();
                    if (existing.Count == 0) continue;

                    // Een bestaande lege placeholder hoeft niet opnieuw te worden vervangen.
                    if (existing.Count == 1 && existing[0].Duration <= TimeSpan.Zero
                        && existing[0].Source.Contains("placeholder", StringComparison.OrdinalIgnoreCase)) continue;

                    var insertAt = existing.Min(x => x.Start);
                    var oldEnd = existing.Max(x => x.Start + x.Duration);
                    var oldDuration = oldEnd - insertAt;
                    foreach (var item in existing) hour.Items.Remove(item);

                    hour.Items.Add(new PlaylistItem
                    {
                        Start = insertAt, Type = "Advertising", Title = $"Advertising blok {block}", Category = "Advertising",
                        Duration = TimeSpan.Zero, Locked = true, Station = station, Source = "Advertising placeholder – verwijderd/wacht op TPI-import",
                        TrafficBlockNumber = block, TemplateAdvertisingBlockNumber = block, TrafficBlockStart = hour.HourStart, Notes = $"AdvertisingBlock={block}"
                    });

                    if (oldDuration > TimeSpan.Zero)
                    {
                        foreach (var later in hour.Items.Where(x => x.Start >= oldEnd).ToList())
                            later.Start = later.Start.Subtract(oldDuration);
                    }
                    removedBlocks++;
                    removedItems += existing.Count;
                }
                SortHour(hour);
            }
        }

        if (StationNamesEqual(station, _activeStationContext))
        {
            RestoreStationPlanningContext(station);
            BuildDay();
        }
        if (!string.IsNullOrWhiteSpace(_currentProjectPath))
        {
            try { SaveProjectToPath(_currentProjectPath, false); } catch { }
        }
        StatusText.Text = $"Advertising verwijderd uit playlists: {removedBlocks} blok(ken), {removedItems} item(s). TPI-cache behouden; opnieuw inlezen kan later zonder muziek opnieuw te plannen.";
    }

    sealed record AdvertisingRefreshResult(int BlocksReplaced, int SpotsInserted, int MissingBlocks);

    AdvertisingRefreshResult RefreshAdvertisingInPlannedRange(string station, DateTime start, DateTime end)
    {
        var blocksReplaced = 0;
        var spotsInserted = 0;
        var missing = 0;
        if (!_periodPlansByStation.TryGetValue(station, out var days))
            return new AdvertisingRefreshResult(0, 0, 0);

        foreach (var pair in days.Where(x => x.Key.Date >= start.Date && x.Key.Date <= end.Date).ToList())
        {
            foreach (var hour in pair.Value.OrderBy(x => x.HourStart))
            {
                var template = _hourTemplates.FirstOrDefault(t => t.Name.Equals(hour.TemplateName, StringComparison.OrdinalIgnoreCase));
                if (template is null) continue;
                var adElements = template.Elements.Where(e => e.Type.Equals("Advertising", StringComparison.OrdinalIgnoreCase)).OrderBy(e => e.Order).ToList();
                if (adElements.Count == 0) continue;

                var sourceGroups = _traffic
                    .Where(x => x.Start.Date == hour.HourStart.Date
                                && (x.TrafficBlockStart ?? x.Start).Hour == hour.HourStart.Hour
                                && (x.Source.Contains("Advert", StringComparison.OrdinalIgnoreCase) || x.Type.Contains("Advert", StringComparison.OrdinalIgnoreCase))
                                && (string.IsNullOrWhiteSpace(x.Station) || StationNamesEqual(x.Station, station)))
                    .GroupBy(x => $"{x.TrafficSourceFile}|{(x.TrafficBlockStart ?? x.Start):yyyyMMddHHmmss}|{Math.Max(1, x.TrafficBlockNumber)}")
                    .OrderBy(g => g.Min(x => x.TrafficBlockStart ?? x.Start))
                    .ToList();

                var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (var adIndex = 0; adIndex < adElements.Count; adIndex++)
                {
                    var element = adElements[adIndex];
                    var templateBlock = ResolveAdvertisingBlockNumber(element);
                    // Strikte koppeling: het B-nummer uit de advertentie-TPI MOET gelijk zijn
                    // aan het Advertising-bloknummer in het Rotation One uurtemplate.
                    var source = sourceGroups.FirstOrDefault(g => !used.Contains(g.Key)
                        && g.Any(x => x.TrafficBlockNumber == templateBlock));

                    var existing = hour.Items
                        .Where(x => IsAdvertisingGroupItem(x, templateBlock))
                        .OrderBy(x => x.Start)
                        .ToList();

                    if (source is null)
                    {
                        missing++;
                        continue; // oude spots blijven staan als de nieuwe TPI dit blok niet bevat
                    }
                    used.Add(source.Key);

                    DateTime insertAt;
                    TimeSpan oldDuration;
                    if (existing.Count > 0)
                    {
                        insertAt = existing.Min(x => x.Start);
                        var oldEnd = existing.Max(x => x.Start + x.Duration);
                        oldDuration = oldEnd - insertAt;
                    }
                    else
                    {
                        // Geen bestaand blok: gebruik de actuele cursorpositie op basis van de
                        // externe TPI-slot. Dit gebeurt alleen bij oudere playlists zonder placeholder.
                        insertAt = hour.Items.Where(x => x.Start <= (source.First().TrafficBlockStart ?? source.First().Start))
                            .OrderByDescending(x => x.Start).Select(x => x.Start + x.Duration).FirstOrDefault();
                        if (insertAt == default) insertAt = hour.HourStart;
                        oldDuration = TimeSpan.Zero;
                    }

                    foreach (var old in existing) hour.Items.Remove(old);
                    var cursor = insertAt;
                    var inserted = new List<PlaylistItem>();
                    var stationConfig = _stations.FirstOrDefault(x => StationNamesEqual(x.Name, station));
                    var pubIn = ResolveSongReference(stationConfig?.AdvertisingPubInReference ?? "", preferJingle: true);
                    var pubOut = ResolveSongReference(stationConfig?.AdvertisingPubOutReference ?? "", preferJingle: true);

                    void AddPubImaging(Song? imaging, string kind)
                    {
                        if (imaging is null || imaging.Duration <= TimeSpan.Zero) return;
                        var item = new PlaylistItem
                        {
                            SongId = imaging.Id, Start = cursor, Type = "Jingle", Artist = imaging.Artist, Title = imaging.Title,
                            Category = "Advertising imaging", Duration = imaging.Duration, Station = station, Locked = true,
                            Source = $"Advertising {kind}", TemplateAdvertisingBlockNumber = templateBlock, TrafficBlockNumber = templateBlock,
                            TrafficBlockStart = source.First().TrafficBlockStart ?? source.First().Start,
                            Notes = $"AdvertisingBlock={templateBlock} • {kind}"
                        };
                        hour.Items.Add(item); inserted.Add(item); cursor += item.Duration;
                    }

                    AddPubImaging(pubIn, "Pub In");
                    foreach (var traffic in source.OrderBy(x => x.Start))
                    {
                        var spot = Clone(traffic);
                        spot.Start = cursor;
                        spot.Type = "Advertising";
                        spot.Category = "Advertising";
                        spot.Station = station;
                        spot.Locked = true;
                        spot.TemplateAdvertisingBlockNumber = templateBlock;
                        spot.Notes = string.IsNullOrWhiteSpace(spot.Notes)
                            ? $"AdvertisingBlock={templateBlock} • SourceTpiBlock={spot.TrafficBlockNumber}"
                            : spot.Notes + $" • AdvertisingBlock={templateBlock} • SourceTpiBlock={spot.TrafficBlockNumber}";
                        hour.Items.Add(spot);
                        inserted.Add(spot);
                        cursor += spot.Duration;
                    }
                    AddPubImaging(pubOut, "Pub Out");

                    var newDuration = cursor - insertAt;
                    var delta = newDuration - oldDuration;
                    if (Math.Abs(delta.TotalMilliseconds) > 1)
                    {
                        foreach (var later in hour.Items.Where(x => !inserted.Contains(x) && x.Start >= insertAt + oldDuration).ToList())
                            later.Start = later.Start.Add(delta);
                    }

                    blocksReplaced++;
                    spotsInserted += source.Count();
                }

                // Advertising kan een lege placeholder uitbreiden en daardoor bestaande items verschuiven.
                // Herstel daarna altijd de beschermde Tune of the Week-keten.
                EnsureTuneOfWeekPair(hour);
                RepairListNumberJingleTimingAfterImaging(hour);
                ProtectTuneOfWeekPair186(hour);
                SortHour(hour);
            }
        }

        return new AdvertisingRefreshResult(blocksReplaced, spotsInserted, missing);
    }

    Station? SelectedStation => StationsList.SelectedItem as Station;

    void RefreshStationSelectors(string? selectName = null)
    {
        foreach (var knownStation in _stations) EnsureStationRuleRoot170(knownStation);
        var selected = selectName ?? CurrentStation;
        StationBox.Items.Clear();
        StationBox.Items.Add("Alle zenders");
        foreach (var station in _stations.OrderBy(x => x.Name)) StationBox.Items.Add(station.Name);
        StationBox.SelectedItem = StationBox.Items.Cast<object>().FirstOrDefault(x => string.Equals(x?.ToString(), selected, StringComparison.OrdinalIgnoreCase)) ?? "Alle zenders";
        var stationNames = new[] { "Alle zenders" }.Concat(_stations.OrderBy(x => x.Name).Select(x => x.Name)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var assignmentSelected = AssignmentStationBox.SelectedItem?.ToString() ?? selected;
        AssignmentStationBox.ItemsSource = stationNames;
        AssignmentStationBox.SelectedItem = stationNames.FirstOrDefault(x => x.Equals(assignmentSelected, StringComparison.OrdinalIgnoreCase)) ?? stationNames.First();
        TuneStationBox.ItemsSource = _stations.Select(x => x.Name).Prepend("Alle").ToList();
        JingleStationBox.ItemsSource = _stations.Select(x => x.Name).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList();
        TothStationBox.ItemsSource = _stations.Select(x => x.Name).Prepend("Alle").ToList();
        RefreshRuleStationSelectors170(selected);
        RefreshSeasonStationChoices182();
        RefreshRulesTree();
    }

    void AddStation_Click(object sender, RoutedEventArgs e)
    {
        var ruleSource = SelectedStation;
        var nextId = _stations.Count == 0 ? -1 : Math.Min(-1, _stations.Min(x => x.Id) - 1);
        var baseName = "Nieuw station";
        var newName = baseName;
        var suffix = 2;
        while (_stations.Any(x => x.Name.Equals(newName, StringComparison.OrdinalIgnoreCase))) newName = $"{baseName} {suffix++}";
        var station = new Station
        {
            Id = nextId,
            Name = newName,
            Code = "NEW",
            Description = "Lokaal aangemaakt in Rotation One",
            IsLocal = true
        };
        _stations.Add(station);
        EnsureStationRuleRoot170(station);
        if (ruleSource is not null && ruleSource.Id != station.Id && CountRulesForStation170(ruleSource.Id) > 0)
        {
            var copy = WpfMessageBox.Show($"Wil je de stationregels van '{ruleSource.Name}' meteen kopiëren naar het nieuwe station?\n\nJe kunt ze daarna onafhankelijk aanpassen.", "Nieuw station – regelsetup", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (copy == MessageBoxResult.Yes)
            {
                // Verwijder het lege standaardgroepje voordat de echte stationgroepen worden gekopieerd.
                foreach (var empty in _ruleGroups.Where(x => x.StationId == station.Id && x.Rules.Count == 0 && x.Children.Count == 0).ToList()) _ruleGroups.Remove(empty);
                CopyRulesForStation170(ruleSource.Id, station.Id);
            }
        }
        StationsList.SelectedItem = station;
        RefreshStationSelectors(station.Name);
        SelectRulesStationFilter170(station.Name);
        StatusText.Text = "Nieuw station aangemaakt en aan een echte station-ID gekoppeld. Pas de naam/rotatie aan; de regelboom heeft meteen een eigen stationcontext.";
        RefreshPlaylistCoverage196();
    }

    void DuplicateStation_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedStation is not Station source) return;
        var nextId = _stations.Count == 0 ? -1 : Math.Min(-1, _stations.Min(x => x.Id) - 1);
        var copy = new Station
        {
            Id = nextId, Name = source.Name + " kopie", Code = source.Code, Description = source.Description, IsLocal = true,
            DefaultTargetRotationMinutes = source.DefaultTargetRotationMinutes, DefaultMinimumRotationMinutes = source.DefaultMinimumRotationMinutes,
            DefaultMaximumRotationMinutes = source.DefaultMaximumRotationMinutes, SameHourProtectionDays = source.SameHourProtectionDays,
            SameHourToleranceMinutes = source.SameHourToleranceMinutes, RotationRandomnessPercent = source.RotationRandomnessPercent,
            BalancedRotationEnabled = source.BalancedRotationEnabled, AdvertTpiFolder = source.AdvertTpiFolder,
            AdvertisingPubInReference = source.AdvertisingPubInReference, AdvertisingPubOutReference = source.AdvertisingPubOutReference
        };
        _stations.Add(copy);
        CopyRulesForStation170(source.Id, copy.Id);
        StationsList.SelectedItem = copy;
        RefreshStationSelectors(copy.Name);
        SelectRulesStationFilter170(copy.Name);
        StatusText.Text = $"Station '{source.Name}' gedupliceerd inclusief eigen regelgroepen en uurblokken. De nieuwe regels zijn onafhankelijk.";
        RefreshPlaylistCoverage196();
    }

    void DeleteStation_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedStation is not Station station) return;
        if (!station.IsLocal && station.Id >= 0)
        {
            WpfMessageBox.Show("Een station dat rechtstreeks uit mAirList komt wordt niet uit de bron-database verwijderd. Dupliceer het station of verwijder alleen een lokaal station.");
            return;
        }
        if (WpfMessageBox.Show($"Station '{station.Name}' verwijderen uit dit plannerproject?", "Station verwijderen", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        if (!HandleStationRuleDeletion170(station)) return;
        _stations.Remove(station);
        foreach (var song in _songs)
            for (var i = song.StationProfiles.Count - 1; i >= 0; i--)
                if (song.StationProfiles[i].StationName.Equals(station.Name, StringComparison.OrdinalIgnoreCase)) song.StationProfiles.RemoveAt(i);
        RefreshStationSelectors();
        RefreshStationProfiles();
        RefreshPlaylistCoverage196();
    }

    void StationsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (SelectedStation is not Station station) return;
        StationNameEdit.Text = station.Name;
        StationCodeEdit.Text = station.Code;
        StationDescriptionEdit.Text = station.Description;
        StationTargetRotationEdit.Text = station.DefaultTargetRotationMinutes.ToString();
        StationMinRotationEdit.Text = station.DefaultMinimumRotationMinutes.ToString();
        StationMaxRotationEdit.Text = station.DefaultMaximumRotationMinutes.ToString();
        StationSameHourDaysEdit.Text = station.SameHourProtectionDays.ToString();
        StationSameHourToleranceEdit.Text = station.SameHourToleranceMinutes.ToString();
        StationRandomnessEdit.Text = station.RotationRandomnessPercent.ToString();
        StationBalancedRotationCheck.IsChecked = station.BalancedRotationEnabled;
        if (StationNamesEqual(station.Name, CurrentStation)) RefreshAdvertisingStationUi();
        var current = StationBox.Items.Cast<object>().FirstOrDefault(x => string.Equals(x?.ToString(), station.Name, StringComparison.OrdinalIgnoreCase));
        if (current is not null) StationBox.SelectedItem = current;
        RefreshStationProfiles();
    }

    void SaveStation_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedStation is not Station station) return;
        var oldName = station.Name;
        var newName = StationNameEdit.Text.Trim();
        if (string.IsNullOrWhiteSpace(newName)) { WpfMessageBox.Show("Vul een stationsnaam in."); return; }
        if (_stations.Any(x => !ReferenceEquals(x, station) && x.Name.Equals(newName, StringComparison.OrdinalIgnoreCase)))
        {
            WpfMessageBox.Show("Er bestaat al een station met die naam."); return;
        }
        station.Name = newName;
        station.Code = StationCodeEdit.Text.Trim();
        station.Description = StationDescriptionEdit.Text.Trim();
        station.DefaultTargetRotationMinutes = ParseStationInt(StationTargetRotationEdit.Text, 240, 15, 10080);
        station.DefaultMinimumRotationMinutes = ParseStationInt(StationMinRotationEdit.Text, 120, 0, 10080);
        station.DefaultMaximumRotationMinutes = ParseStationInt(StationMaxRotationEdit.Text, 720, station.DefaultMinimumRotationMinutes, 20160);
        station.SameHourProtectionDays = ParseStationInt(StationSameHourDaysEdit.Text, 7, 0, 60);
        station.SameHourToleranceMinutes = ParseStationInt(StationSameHourToleranceEdit.Text, 45, 0, 180);
        station.RotationRandomnessPercent = ParseStationInt(StationRandomnessEdit.Text, 20, 0, 100);
        station.BalancedRotationEnabled = StationBalancedRotationCheck.IsChecked == true;
        if (StationNamesEqual(oldName, CurrentStation) || StationNamesEqual(newName, CurrentStation))
            station.AdvertTpiFolder = AdvertFolderEdit.Text.Trim();

        if (!oldName.Equals(newName, StringComparison.OrdinalIgnoreCase))
        {
            foreach (var song in _songs) foreach (var profile in song.StationProfiles.Where(x => x.StationName.Equals(oldName, StringComparison.OrdinalIgnoreCase))) profile.StationName = newName;
            foreach (var a in _assignments.Where(x => x.StationName.Equals(oldName, StringComparison.OrdinalIgnoreCase))) a.StationName = newName;
            foreach (var h in _hourTemplates.Where(x => x.StationName.Equals(oldName, StringComparison.OrdinalIgnoreCase))) h.StationName = newName;
            foreach (var b in _musicBlocks.Where(x => x.StationName.Equals(oldName, StringComparison.OrdinalIgnoreCase))) b.StationName = newName;
            foreach (var t in _tothProfiles.Where(x => x.Station.Equals(oldName, StringComparison.OrdinalIgnoreCase))) t.Station = newName;
            foreach (var t in _tuneProfiles.Where(x => x.Station.Equals(oldName, StringComparison.OrdinalIgnoreCase))) t.Station = newName;
            foreach (var j in _jingleProfiles.Where(x => x.Station.Equals(oldName, StringComparison.OrdinalIgnoreCase))) j.Station = newName;
            foreach (var traffic in _traffic.Where(x => x.Station.Equals(oldName, StringComparison.OrdinalIgnoreCase))) traffic.Station = newName;
        }
        SyncRuleStationNames170(station);
        string? exportFolderStatus = null;
        try
        {
            var exportRoot = GetMairListExportRoot();
            var oldFolder = IOPath.Combine(exportRoot, SafeFilePart(oldName));
            var newFolder = IOPath.Combine(exportRoot, SafeFilePart(newName));
            if (!oldName.Equals(newName, StringComparison.OrdinalIgnoreCase) && Directory.Exists(oldFolder) && !Directory.Exists(newFolder))
                Directory.Move(oldFolder, newFolder);
            Directory.CreateDirectory(newFolder);
            GetSharedExportSongsFolder();
            exportFolderStatus = newFolder;
        }
        catch (Exception ex)
        {
            exportFolderStatus = "exportmap kon niet worden aangemaakt: " + ex.Message;
        }

        StationsList.Items.Refresh();
        RefreshStationSelectors(newName);
        RefreshStationProfiles();
        StatusText.Text = $"Station '{newName}' opgeslagen • export: {exportFolderStatus}.";
        RefreshPlaylistCoverage196();
    }

    static int ParseStationInt(string? text, int fallback, int min, int max)
        => int.TryParse(text, out var value) ? Math.Clamp(value, min, max) : fallback;

    Station StationSettings(string stationName)
        => _stations.FirstOrDefault(x => x.Name.Equals(stationName, StringComparison.OrdinalIgnoreCase))
           ?? new Station { Name = stationName };

    void RefreshStationProfiles()
    {
        var stationName = SelectedStation?.Name ?? CurrentStation;
        if (stationName == "Alle zenders" || string.IsNullOrWhiteSpace(stationName)) { StationProfilesGrid.ItemsSource = null; return; }
        var station = StationSettings(stationName);
        var rows = new List<StationProfileRow>();
        foreach (var song in _songs)
        {
            var existed = song.StationProfiles.FirstOrDefault(x => x.StationName.Equals(stationName, StringComparison.OrdinalIgnoreCase));
            var profile = existed ?? song.GetProfile(stationName);
            if (existed is null)
            {
                profile.TargetRotationMinutes = station.DefaultTargetRotationMinutes;
                profile.MinimumRotationMinutes = station.DefaultMinimumRotationMinutes;
                profile.MaximumRotationMinutes = station.DefaultMaximumRotationMinutes;
            }
            rows.Add(new StationProfileRow { Song = song, Profile = profile });
        }
        StationProfilesGrid.ItemsSource = rows;
    }

    void ApplyPlaylistVersionsQuick_Click(object sender, RoutedEventArgs e)
    {
        _settings.PlanningVariants = int.TryParse(PlaylistVersionsQuickEdit.Text, out var value) ? Math.Clamp(value, 1, 50) : 15;
        PlanningVariantsEdit.Text = _settings.PlanningVariants.ToString();
        if (PlaylistVersionsQuickEdit is not null) PlaylistVersionsQuickEdit.Text = _settings.PlanningVariants.ToString();
        StatusText.Text = $"De planner maakt {_settings.PlanningVariants} volledige playlistversies en kiest de beste.";
    }

    void InitializePerformanceControls()
    {
        PerformanceModeBox.SelectedIndex = _settings.PerformanceMode switch { "Licht" => 0, "Gebalanceerd" => 1, "Maximum" => 3, _ => 2 };
        CpuCoresEdit.Text = _settings.MaxCpuCores.ToString();
        CandidatePoolEdit.Text = _settings.CandidatePoolSize.ToString();
        PlanningVariantsEdit.Text = _settings.PlanningVariants.ToString();
        MaxMemoryEdit.Text = _settings.MaxMemoryMb.ToString();
        ParallelSchedulingCheck.IsChecked = _settings.ParallelScheduling;
        if (TurboPlanningCheck is not null) TurboPlanningCheck.IsChecked = _settings.TurboPlanning;
        PreGenerateWaveformsCheck.IsChecked = _settings.PreGenerateWaveforms;
        FullAudioAnalysisCheck.IsChecked = _settings.FullAudioAnalysis;
        CrossStationAnalysisCheck.IsChecked = _settings.CrossStationAnalysis;
        KeepCandidateAuditCheck.IsChecked = _settings.KeepCandidateAudit;
        PersistWaveformCacheCheck.IsChecked = _settings.PersistWaveformCache;
        WaveformCacheBinsEdit.Text = _settings.WaveformCacheBins.ToString();
        AutoCueOnImportCheck.IsChecked = _settings.AutoCueOnImport;
        AutoLoudnessOnImportCheck.IsChecked = _settings.AutoLoudnessOnImport;
        if (LoudnessTargetEdit is not null) LoudnessTargetEdit.Text = _settings.LoudnessTargetLufs.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
        if (LoudnessPeakCeilingEdit is not null) LoudnessPeakCeilingEdit.Text = _settings.LoudnessPeakCeilingDbfs.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
        if (LoudnessMaxBoostEdit is not null) LoudnessMaxBoostEdit.Text = _settings.LoudnessMaximumBoostDb.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
        AutoCueOverwriteCheck.IsChecked = _settings.AutoCueOverwriteExisting;
        AutoCueThresholdEdit.Text = _settings.AutoCueThresholdDb.ToString(System.Globalization.CultureInfo.InvariantCulture);
        AutoCueStartPaddingEdit.Text = _settings.AutoCueStartPaddingMs.ToString();
        AutoCueEndPaddingEdit.Text = _settings.AutoCueEndPaddingMs.ToString();
        AutoCueFadeOutEdit.Text = _settings.AutoCueFadeOutSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
        AutoCueStartNextEdit.Text = _settings.AutoCueStartNextBeforeCueOutSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
        AutoCueOutroAnalysisEdit.Text = _settings.AutoCueOutroAnalysisSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
        AutoCueMinimumDropEdit.Text = _settings.AutoCueMinimumDropDb.ToString(System.Globalization.CultureInfo.InvariantCulture);
        AutoCueDropPersistEdit.Text = _settings.AutoCueDropMustPersistSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
        AutoCueMaximumBeforeEdit.Text = _settings.AutoCueMaximumStartNextBeforeCueOutSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
        AutoCueHardEndDetectionCheck.IsChecked = _settings.AutoCueHardEndDetection;
        AutoCueHardEndOverlapEdit.Text = _settings.AutoCueHardEndMaximumOverlapMs.ToString();
        AutoCueProtectFinalImpactCheck.IsChecked = _settings.AutoCueProtectFinalImpact;
        AutoCueAllowReverbTailCheck.IsChecked = _settings.AutoCueAllowReverbTailOverlap;
        LoadGlobalHookSettings174();
        LoadMetadataSyncSettings175();
        LoadWorkspaceSettings175();
        InitializeItemTypePlanningControls();
        UpdatePerformanceSummary();
    }

    void PerformanceModeBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsInitialized || PerformanceModeBox.SelectedItem is not ComboBoxItem item) return;
        var mode = item.Content?.ToString() ?? "Maximum";
        var cores = Math.Max(1, Environment.ProcessorCount);
        switch (mode)
        {
            case "Licht": CpuCoresEdit.Text = "1"; CandidatePoolEdit.Text = "100"; PlanningVariantsEdit.Text = "1"; MaxMemoryEdit.Text = "2048"; ParallelSchedulingCheck.IsChecked = false; if (TurboPlanningCheck is not null) TurboPlanningCheck.IsChecked = false; FullAudioAnalysisCheck.IsChecked = false; CrossStationAnalysisCheck.IsChecked = false; break;
            case "Gebalanceerd": CpuCoresEdit.Text = Math.Max(1, cores / 2).ToString(); CandidatePoolEdit.Text = "250"; PlanningVariantsEdit.Text = "3"; MaxMemoryEdit.Text = "4096"; ParallelSchedulingCheck.IsChecked = true; if (TurboPlanningCheck is not null) TurboPlanningCheck.IsChecked = false; FullAudioAnalysisCheck.IsChecked = true; CrossStationAnalysisCheck.IsChecked = false; break;
            case "Maximum": CpuCoresEdit.Text = cores.ToString(); CandidatePoolEdit.Text = "2500"; PlanningVariantsEdit.Text = "15"; MaxMemoryEdit.Text = "16384"; ParallelSchedulingCheck.IsChecked = true; if (TurboPlanningCheck is not null) TurboPlanningCheck.IsChecked = true; FullAudioAnalysisCheck.IsChecked = true; CrossStationAnalysisCheck.IsChecked = true; KeepCandidateAuditCheck.IsChecked = true; break;
            default: CpuCoresEdit.Text = Math.Max(1, cores - 1).ToString(); CandidatePoolEdit.Text = "500"; PlanningVariantsEdit.Text = "5"; MaxMemoryEdit.Text = "8192"; ParallelSchedulingCheck.IsChecked = true; if (TurboPlanningCheck is not null) TurboPlanningCheck.IsChecked = true; FullAudioAnalysisCheck.IsChecked = true; CrossStationAnalysisCheck.IsChecked = true; break;
        }
        UpdatePerformanceSummary();
    }

    void ApplyPerformanceSettings_Click(object sender, RoutedEventArgs e)
    {
        var oldTarget = _settings.LoudnessTargetLufs;
        var oldPeak = _settings.LoudnessPeakCeilingDbfs;
        var oldBoost = _settings.LoudnessMaximumBoostDb;
        SavePerformanceSettingsFromUi();
        if (Math.Abs(oldTarget - _settings.LoudnessTargetLufs) > 0.0001
            || Math.Abs(oldPeak - _settings.LoudnessPeakCeilingDbfs) > 0.0001
            || Math.Abs(oldBoost - _settings.LoudnessMaximumBoostDb) > 0.0001)
            RecalculateAllLoudnessNormalization(true);
        StatusText.Text = $"Performance-engine toegepast: {_settings.PerformanceMode}, {_settings.CandidatePoolSize} kandidaten, {_settings.PlanningVariants} varianten";
    }

    void SavePerformanceSettingsFromUi()
    {
        _settings.PerformanceMode = (PerformanceModeBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Maximum";
        _settings.MaxCpuCores = int.TryParse(CpuCoresEdit.Text, out var cores) ? Math.Clamp(cores, 1, Math.Max(1, Environment.ProcessorCount)) : Math.Max(1, Environment.ProcessorCount - 1);
        _settings.CandidatePoolSize = int.TryParse(CandidatePoolEdit.Text, out var pool) ? Math.Clamp(pool, 25, 10000) : 2500;
        _settings.PlanningVariants = int.TryParse(PlanningVariantsEdit.Text, out var variants) ? Math.Clamp(variants, 1, 50) : 15;
        _settings.MaxMemoryMb = int.TryParse(MaxMemoryEdit.Text, out var memory) ? Math.Clamp(memory, 512, 65536) : 16384;
        _settings.ParallelScheduling = ParallelSchedulingCheck.IsChecked == true;
        _settings.TurboPlanning = TurboPlanningCheck?.IsChecked == true;
        _settings.PreGenerateWaveforms = PreGenerateWaveformsCheck.IsChecked == true;
        _settings.FullAudioAnalysis = FullAudioAnalysisCheck.IsChecked == true;
        _settings.CrossStationAnalysis = CrossStationAnalysisCheck.IsChecked == true;
        _settings.KeepCandidateAudit = KeepCandidateAuditCheck.IsChecked == true;
        _settings.PersistWaveformCache = PersistWaveformCacheCheck.IsChecked == true;
        _settings.WaveformCacheBins = int.TryParse(WaveformCacheBinsEdit.Text, out var cacheBins) ? Math.Clamp(cacheBins, 2000, 100000) : 12000;
        _settings.AutoCueOnImport = AutoCueOnImportCheck.IsChecked == true;
        _settings.AutoLoudnessOnImport = AutoLoudnessOnImportCheck.IsChecked == true;
        if (LoudnessTargetEdit is not null)
            _settings.LoudnessTargetLufs = double.TryParse(LoudnessTargetEdit.Text.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var targetLufs) ? Math.Clamp(targetLufs, -30.0, -5.0) : -16.0;
        if (LoudnessPeakCeilingEdit is not null)
            _settings.LoudnessPeakCeilingDbfs = double.TryParse(LoudnessPeakCeilingEdit.Text.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var peakCeiling) ? Math.Clamp(peakCeiling, -12.0, 0.0) : -1.0;
        if (LoudnessMaxBoostEdit is not null)
            _settings.LoudnessMaximumBoostDb = double.TryParse(LoudnessMaxBoostEdit.Text.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var maxBoost) ? Math.Clamp(maxBoost, 0.0, 24.0) : 12.0;
        _settings.AutoCueOverwriteExisting = AutoCueOverwriteCheck.IsChecked == true;
        _settings.AutoCueThresholdDb = double.TryParse(AutoCueThresholdEdit.Text.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var thresholdDb) ? Math.Clamp(thresholdDb, -90, -3) : -42;
        _settings.AutoCueStartPaddingMs = int.TryParse(AutoCueStartPaddingEdit.Text, out var startPad) ? Math.Clamp(startPad, 0, 5000) : 20;
        _settings.AutoCueEndPaddingMs = int.TryParse(AutoCueEndPaddingEdit.Text, out var endPad) ? Math.Clamp(endPad, 0, 5000) : 100;
        _settings.AutoCueFadeOutSeconds = double.TryParse(AutoCueFadeOutEdit.Text.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var fadeSeconds) ? Math.Clamp(fadeSeconds, 0, 60) : 15;
        _settings.AutoCueStartNextBeforeCueOutSeconds = double.TryParse(AutoCueStartNextEdit.Text.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var nextSeconds) ? Math.Clamp(nextSeconds, 0, 15) : 2;
        _settings.AutoCueOutroAnalysisSeconds = double.TryParse(AutoCueOutroAnalysisEdit.Text.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var analysisSeconds) ? Math.Clamp(analysisSeconds, 5, 120) : 45;
        _settings.AutoCueMinimumDropDb = double.TryParse(AutoCueMinimumDropEdit.Text.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var minimumDrop) ? Math.Clamp(minimumDrop, 1, 30) : 6;
        _settings.AutoCueDropMustPersistSeconds = double.TryParse(AutoCueDropPersistEdit.Text.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var persistSeconds) ? Math.Clamp(persistSeconds, 0.5, 10) : 1.5;
        _settings.AutoCueMaximumStartNextBeforeCueOutSeconds = double.TryParse(AutoCueMaximumBeforeEdit.Text.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var maximumBefore) ? Math.Clamp(maximumBefore, 1, 120) : 20;
        _settings.AutoCueHardEndDetection = AutoCueHardEndDetectionCheck.IsChecked == true;
        _settings.AutoCueHardEndMaximumOverlapMs = int.TryParse(AutoCueHardEndOverlapEdit.Text, out var hardOverlap) ? Math.Clamp(hardOverlap, 0, 2000) : 250;
        _settings.AutoCueProtectFinalImpact = AutoCueProtectFinalImpactCheck.IsChecked == true;
        _settings.AutoCueAllowReverbTailOverlap = AutoCueAllowReverbTailCheck.IsChecked == true;
        SaveGlobalHookSettings174(false);
        SaveMetadataSyncSettings175();
        SaveWorkspaceSettings175();
        UpdatePerformanceSummary();
    }

    void UpdatePerformanceSummary()
    {
        if (PerformanceSummaryText is null) return;
        var mode = (PerformanceModeBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? _settings.PerformanceMode;
        PerformanceSummaryText.Text = $"{mode}: tot {CandidatePoolEdit?.Text ?? _settings.CandidatePoolSize.ToString()} kandidaten per positie, {PlanningVariantsEdit?.Text ?? _settings.PlanningVariants.ToString()} planningsvarianten en parallelle analyse over {CpuCoresEdit?.Text ?? _settings.MaxCpuCores.ToString()} CPU-kernen. Turbo bulkplanning: {(TurboPlanningCheck?.IsChecked == true ? "AAN – caches + deferred hooks + high throughput" : "uit")}.";
    }

    void InitializeItemTypePlanningControls()
    {
        if (MusicArtistRulesCheck is null) return;
        MusicArtistRulesCheck.IsChecked = _settings.MusicApplyArtistRules;
        MusicTrackRulesCheck.IsChecked = _settings.MusicApplyTrackRules;
        MusicMetadataFlowRulesCheck.IsChecked = _settings.MusicApplyMetadataFlowRules;
        MusicRotationRulesCheck.IsChecked = _settings.MusicApplyRotationExposureRules;
        ImagingArtistRulesCheck.IsChecked = _settings.ImagingApplyArtistRules;
        ImagingTrackRulesCheck.IsChecked = _settings.ImagingApplyTrackRules;
        ImagingMetadataFlowRulesCheck.IsChecked = _settings.ImagingApplyMetadataFlowRules;
        ImagingRotationRulesCheck.IsChecked = _settings.ImagingApplyRotationExposureRules;
        ImagingAvailabilityCheck.IsChecked = _settings.ImagingRespectItemAvailability;
        ImagingItemRestCheck.IsChecked = _settings.ImagingRespectItemMinimumRest;
        ImagingItemMaxHourCheck.IsChecked = _settings.ImagingRespectItemMaxPerHour;
        UpdateItemTypePlanningSummary();
    }

    void SaveItemTypePlanningDefaults_Click(object sender, RoutedEventArgs e)
    {
        SaveItemTypePlanningDefaultsFromUi();
        if (!string.IsNullOrWhiteSpace(_currentProjectPath))
        {
            try { SaveProjectToPath(_currentProjectPath, false); } catch { }
        }
        StatusText.Text = "Planningsstandaarden voor muziek en imaging opgeslagen.";
    }

    void ResetImagingPlanningDefaults_Click(object sender, RoutedEventArgs e)
    {
        ImagingArtistRulesCheck.IsChecked = false;
        ImagingTrackRulesCheck.IsChecked = false;
        ImagingMetadataFlowRulesCheck.IsChecked = false;
        ImagingRotationRulesCheck.IsChecked = false;
        ImagingAvailabilityCheck.IsChecked = true;
        ImagingItemRestCheck.IsChecked = true;
        ImagingItemMaxHourCheck.IsChecked = true;
        SaveItemTypePlanningDefaultsFromUi();
        StatusText.Text = "Veilige imaging-standaard actief: geen muziekseparation, wel eigen itemplanning.";
    }

    void SaveItemTypePlanningDefaultsFromUi()
    {
        _settings.MusicApplyArtistRules = MusicArtistRulesCheck.IsChecked == true;
        _settings.MusicApplyTrackRules = MusicTrackRulesCheck.IsChecked == true;
        _settings.MusicApplyMetadataFlowRules = MusicMetadataFlowRulesCheck.IsChecked == true;
        _settings.MusicApplyRotationExposureRules = MusicRotationRulesCheck.IsChecked == true;
        _settings.ImagingApplyArtistRules = ImagingArtistRulesCheck.IsChecked == true;
        _settings.ImagingApplyTrackRules = ImagingTrackRulesCheck.IsChecked == true;
        _settings.ImagingApplyMetadataFlowRules = ImagingMetadataFlowRulesCheck.IsChecked == true;
        _settings.ImagingApplyRotationExposureRules = ImagingRotationRulesCheck.IsChecked == true;
        _settings.ImagingRespectItemAvailability = ImagingAvailabilityCheck.IsChecked == true;
        _settings.ImagingRespectItemMinimumRest = ImagingItemRestCheck.IsChecked == true;
        _settings.ImagingRespectItemMaxPerHour = ImagingItemMaxHourCheck.IsChecked == true;
        UpdateItemTypePlanningSummary();
    }

    void UpdateItemTypePlanningSummary()
    {
        if (ItemTypePlanningSummaryText is null) return;
        var imagingMusicRules = new List<string>();
        if (_settings.ImagingApplyArtistRules) imagingMusicRules.Add("artiest");
        if (_settings.ImagingApplyTrackRules) imagingMusicRules.Add("titel/track");
        if (_settings.ImagingApplyMetadataFlowRules) imagingMusicRules.Add("metadata/flow");
        if (_settings.ImagingApplyRotationExposureRules) imagingMusicRules.Add("rotatie/exposure");
        var ruleText = imagingMusicRules.Count == 0 ? "geen muziekregels" : string.Join(", ", imagingMusicRules);
        ItemTypePlanningSummaryText.Text = $"Imaging: {ruleText} • itembeschikbaarheid {(_settings.ImagingRespectItemAvailability ? "aan" : "uit")} • eigen rust {(_settings.ImagingRespectItemMinimumRest ? "aan" : "uit")} • eigen max/uur {(_settings.ImagingRespectItemMaxPerHour ? "aan" : "uit")}.";
    }

    static bool IsMusicItemType(string? itemType)
    {
        var value = (itemType ?? "").Trim();
        return string.IsNullOrWhiteSpace(value)
            || value.Equals("Muziek", StringComparison.OrdinalIgnoreCase)
            || value.Equals("Music", StringComparison.OrdinalIgnoreCase)
            || value.Equals("Song", StringComparison.OrdinalIgnoreCase);
    }

    static bool IsArtistFamilyRule(RuleKind kind) => kind is
        RuleKind.MinimumArtistSeparation or RuleKind.MinimumArtistGroupSeparation or
        RuleKind.MaximumArtistPlaysPerHour or RuleKind.ArtistKeywordSeparation;

    static bool IsTrackFamilyRule(RuleKind kind) => kind is
        RuleKind.MinimumTitleSeparation or RuleKind.MinimumTrackSeparationInFolder or
        RuleKind.MinimumTitleGroupSeparation or RuleKind.MinimumSongRest or RuleKind.MaximumSongRest or
        RuleKind.MaximumPlaysPerDay or RuleKind.TitleKeywordSeparation or RuleKind.AlbumSeparation or
        RuleKind.PreventAdjacentVersions or RuleKind.PreventDuplicateAudio or RuleKind.CrossStationSeparation;

    static bool IsRotationExposureFamilyRule(RuleKind kind) => kind is
        RuleKind.CategoryRotationTarget or RuleKind.CategoryExposureTarget or RuleKind.SongRotationTarget or
        RuleKind.HourRotationBalance or RuleKind.DayRotationBalance or RuleKind.WeekdayRotationBalance or
        RuleKind.PreferLeastRested or RuleKind.PreferTargetTurnover or RuleKind.DayOffsetWindow or
        RuleKind.SlidingDayOffsetWindow or RuleKind.PlayOffsetWindow or RuleKind.ShiftRotation or
        RuleKind.HourPositionKick or RuleKind.QuarterHourExposure or RuleKind.ShiftExposure or RuleKind.RadialSpread or
        RuleKind.OptimumSongRest or RuleKind.OptimumHourExposure or RuleKind.OptimumShiftExposure or
        RuleKind.OptimumQuarterHourExposure or RuleKind.OptimumSpinConsistency or RuleKind.OptimumRadialSpread or
        RuleKind.OptimumRulePerformance or RuleKind.SameHourOfDayProtection or RuleKind.SongJourney;

    static bool IsMetadataFlowFamilyRule(RuleKind kind)
    {
        if (IsArtistFamilyRule(kind) || IsTrackFamilyRule(kind) || IsRotationExposureFamilyRule(kind)) return false;
        return kind is
            RuleKind.MaximumSongDuration or RuleKind.MinimumSongDuration or
            RuleKind.MinimumCategorySeparation or RuleKind.MinimumSoundCodeSeparation or RuleKind.MinimumMoodSeparation or
            RuleKind.MinimumGenreSeparation or RuleKind.MinimumEraSeparation or RuleKind.MaximumSameCategoryInRow or
            RuleKind.MaximumSameGenderInRow or RuleKind.AvoidSameGenderInRow or RuleKind.MaximumSameTempoInRow or
            RuleKind.MaximumSameEnergyInRow or RuleKind.MaximumSameEraInRow or RuleKind.MaximumSameGenreInRow or
            RuleKind.MaximumCategoryPlaysPerHour or RuleKind.MaximumSlowSongsPerHour or RuleKind.MaximumNewSongsPerHour or
            RuleKind.EnergyTarget or RuleKind.EnergyFlow or RuleKind.TempoFlow or RuleKind.MoodFlow or RuleKind.GenderBalance or
            RuleKind.EraBalance or RuleKind.GenreBalance or RuleKind.BpmSegueProtection or RuleKind.SoundCodeSegueProtection or
            RuleKind.MaximumSameLanguageInRow or RuleKind.MaximumLanguagePlaysPerHour or RuleKind.MinimumLanguageSeparation or
            RuleKind.MaximumGenrePlaysPerHour or RuleKind.MaximumMoodPlaysPerHour or RuleKind.MaximumEraPlaysPerHour or
            RuleKind.MaximumGenderPlaysPerHour or RuleKind.MaximumEnergyPlaysPerHour or RuleKind.MaximumSoundCodePlaysPerHour or
            RuleKind.MaximumSameMoodInRow or RuleKind.MaximumSameSoundCodeInRow or RuleKind.MinimumBpm or RuleKind.MaximumBpm or
            RuleKind.MinimumEnergy or RuleKind.MaximumEnergy or RuleKind.MinimumYear or RuleKind.MaximumYear or
            RuleKind.MinimumPopularity or RuleKind.MaximumPopularity or RuleKind.MinimumLastFmListeners or RuleKind.MaximumLastFmListeners or
            RuleKind.MinimumLastFmPlayCount or RuleKind.MaximumLastFmPlayCount or RuleKind.MaximumPopularSongsPerHour or
            RuleKind.RequireMetadataValue or RuleKind.ExcludeMetadataValue or RuleKind.MetadataNumericMinimum or RuleKind.MetadataNumericMaximum or
            RuleKind.MaximumMetadataValueInRow or RuleKind.MaximumMetadataValuePerHour or RuleKind.MinimumMetadataValueSeparation or
            RuleKind.PopularityTarget or RuleKind.BpmTarget or RuleKind.MaximumDiscogsCountryPlaysPerHour or
            RuleKind.MaximumDiscogsLabelPlaysPerHour or RuleKind.MaximumLastFmTagPlaysPerHour or RuleKind.MaximumDiscogsStylePlaysPerHour;
    }

    bool ItemTypeProfileAllowsRule(SchedulerRule rule, Song? song)
    {
        if (song is null) return true;
        var isMusic = IsMusicItemType(song.ItemType);
        if (IsArtistFamilyRule(rule.Kind)) return isMusic ? _settings.MusicApplyArtistRules : _settings.ImagingApplyArtistRules;
        if (IsTrackFamilyRule(rule.Kind)) return isMusic ? _settings.MusicApplyTrackRules : _settings.ImagingApplyTrackRules;
        if (IsMetadataFlowFamilyRule(rule.Kind)) return isMusic ? _settings.MusicApplyMetadataFlowRules : _settings.ImagingApplyMetadataFlowRules;
        if (IsRotationExposureFamilyRule(rule.Kind)) return isMusic ? _settings.MusicApplyRotationExposureRules : _settings.ImagingApplyRotationExposureRules;
        // Structurele beschikbaarheidsregels (dagdeel, map, attribuut, vaste tijd, ...) blijven
        // bewust actief voor alle itemtypes.
        return true;
    }

    sealed class RankingMatchCandidate
    {
        public Song Song { get; set; } = null!;
        public int Score { get; set; }
        public string Reason { get; set; } = "";
        public string CandidateDisplay => $"{Score}% • {Song.Artist} – {Song.Title} • {Song.AllFolders} • {(Song.Id < 0 ? "Rotation One" : "mAirList")}";
    }

    RankedListEntry? SelectedRankingEntry => RankingEntriesGrid?.SelectedItem as RankedListEntry;

    async void ImportRankingExcel_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new WpfOpenFileDialog { Filter = "Excel-lijsten (*.xlsx;*.xlsm)|*.xlsx;*.xlsm|Alle bestanden|*.*" };
        if (dlg.ShowDialog() != true) return;
        _rankingImportCts?.Cancel();
        _rankingImportCts = new CancellationTokenSource();
        var token = _rankingImportCts.Token;
        try
        {
            RankingImportPanel.Visibility = Visibility.Visible;
            RankingImportProgress.IsIndeterminate = true;
            RankingImportStatus.Text = "Excel lezen op achtergrond… Je kunt ondertussen andere tabbladen gebruiken.";
            var songSnapshot = _songs.ToList();
            var list = await Task.Run(() => RankingExcelImporter.Import(dlg.FileName), token);
            var rankingSearchSnapshot = await Task.Run(() => BuildRankingSearchSnapshotV1433(songSnapshot), token);
            RankingImportProgress.IsIndeterminate = false;
            RankingImportProgress.Minimum = 0;
            RankingImportProgress.Maximum = Math.Max(1, list.Entries.Count);
            RankingImportStatus.Text = $"{list.Entries.Count} regels gelezen. Databasekoppelingen zoeken…";
            var processed = 0;
            await Task.Run(() =>
            {
                foreach (var entry in list.Entries)
                {
                    token.ThrowIfCancellationRequested();
                    MatchRankingEntrySnapshot(entry, rankingSearchSnapshot);
                    processed++;
                    if (processed % 5 == 0 || processed == list.Entries.Count)
                    {
                        var current = processed;
                        Dispatcher.BeginInvoke(() =>
                        {
                            RankingImportProgress.Value = current;
                            RankingImportStatus.Text = $"Koppelen: {current}/{list.Entries.Count} • {list.Entries.Count(x => x.HasStableSongLink)} gevonden";
                        });
                    }
                }
            }, token);
            _rankedLists.Add(list);
            RankingListsList.SelectedItem = list;
            RefreshTemplateReferenceChoices();
            RefreshFolderTree();
            RankingStatusText.Text = $"Geïmporteerd uit {list.SheetName}: {list.Entries.Count} regels, {list.Entries.Count(x => x.HasStableSongLink)} gekoppeld aan de Rotation One-bibliotheek.";
            RankingImportStatus.Text = "Import klaar. Niet-gevonden regels kun je handmatig koppelen.";
        }
        catch (OperationCanceledException) { RankingImportStatus.Text = "Excel-import geannuleerd."; }
        catch (Exception ex) { WpfMessageBox.Show(ex.Message, "Excel-import", MessageBoxButton.OK, MessageBoxImage.Error); RankingImportStatus.Text = "Import mislukt."; }
        finally { RankingImportProgress.IsIndeterminate = false; }
    }

    void CancelRankingImport_Click(object sender, RoutedEventArgs e) => _rankingImportCts?.Cancel();

    void MatchRankingEntrySnapshot(RankedListEntry entry, RankingSearchSnapshotV1433 searchIndex)
    {
        if (entry.HasStableSongLink && entry.MatchMethod.StartsWith("Handmatig", StringComparison.OrdinalIgnoreCase)) return;
        var artist = NormalizeRankingText(entry.Artist);
        var title = NormalizeRankingText(entry.Title);
        var artistTokens = TokenSet(artist);
        var titleTokens = TokenSet(title);
        var candidates = searchIndex.GetPool(entry).Select(song =>
        {
            var sa = NormalizeRankingText(song.Artist);
            var st = NormalizeRankingText(song.Title);
            var titleScore = Similarity(title, st);
            var artistScore = Similarity(artist, sa);
            var tokenTitle = TokenSimilarity(titleTokens, TokenSet(st));
            var tokenArtist = TokenSimilarity(artistTokens, TokenSet(sa));
            var score = (int)Math.Round(100 * (titleScore * .62 + artistScore * .28 + tokenTitle * .07 + tokenArtist * .03));
            if (!string.IsNullOrWhiteSpace(title) && title == st) score = Math.Max(score, artist == sa ? 100 : 94);
            if (!string.IsNullOrWhiteSpace(entry.Category) && song.AllFolders.Contains(entry.Category, StringComparison.OrdinalIgnoreCase)) score += 2;
            return new { Song = song, Score = Math.Clamp(score, 0, 100) };
        }).Where(x => x.Score >= 35).OrderByDescending(x => x.Score).Take(3).ToList();
        var best = candidates.FirstOrDefault();
        var uniqueEnough = best is not null && best.Score >= 88 && (candidates.Count < 2 || best.Score - candidates[1].Score >= 5);
        if (uniqueEnough)
        {
            CaptureRankingSongLinkSnapshot(entry, best!.Song); entry.MatchConfidence = best.Score;
            entry.MatchMethod = best.Score >= 98 ? "Exact" : "Automatisch"; entry.MatchStatus = "Gekoppeld";
        }
        else
        {
            entry.SongId = null; entry.MatchedDisplay = ""; entry.MatchConfidence = best?.Score ?? 0;
            entry.MatchMethod = best is null ? "" : "Controle nodig"; entry.MatchStatus = candidates.Count > 1 ? "Meerdere matches" : "Niet gevonden";
        }
    }

    void DeleteRankingList_Click(object sender, RoutedEventArgs e)
    {
        if (RankingListsList.SelectedItem is not RankedList list) return;
        _rankedLists.Remove(list);
        _rankingView.Clear();
        _activeRankedList = null;
        RefreshTemplateReferenceChoices();
        RefreshFolderTree();
        RankingTitleText.Text = "Selecteer of importeer een lijst";
        RankingSummaryText.Text = "";
    }

    void RankingListsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _activeRankedList = RankingListsList.SelectedItem as RankedList;
        RefreshRankingView();
        LoadWeeklyChartSettings();
    }

    void RankingSortBox_SelectionChanged(object sender, SelectionChangedEventArgs e) => RefreshRankingView();
    void RankingSearchBox_TextChanged(object sender, TextChangedEventArgs e) => RefreshRankingView();

    void RefreshRankingView()
    {
        if (RankingEntriesGrid is null) return;
        _rankingView.Clear();
        if (_activeRankedList is null) return;
        if (_activeRankedList.IsWeeklyChart) RecalculateWeeklyChartHistory(_activeRankedList, false);
        IEnumerable<RankedListEntry> rows = _activeRankedList.Entries;
        var q = RankingSearchBox?.Text?.Trim() ?? "";
        if (!string.IsNullOrWhiteSpace(q)) rows = rows.Where(x => x.Artist.Contains(q, StringComparison.OrdinalIgnoreCase) || x.Title.Contains(q, StringComparison.OrdinalIgnoreCase) || x.Category.Contains(q, StringComparison.OrdinalIgnoreCase) || x.Key.ToString().Contains(q));
        var mode = (RankingSortBox?.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Uitzendvolgorde";
        rows = mode switch
        {
            "Lijstnummer oplopend" => rows.OrderBy(x => x.Key).ThenBy(x => x.Order),
            "Countdown hoog naar laag" => rows.OrderByDescending(x => x.Key).ThenBy(x => x.Order),
            "Artiest" => rows.OrderBy(x => x.Artist).ThenBy(x => x.Title),
            "Alleen niet gekoppeld" => rows.Where(x => !IsRankingEntryLinked(x)).OrderBy(x => x.Order),
            _ => rows.OrderBy(x => x.Order)
        };
        foreach (var row in rows) _rankingView.Add(row);
        RankingTitleText.Text = _activeRankedList.EditionLabel;
        RankingSummaryText.Text = $"Werkblad {_activeRankedList.SheetName} • {_activeRankedList.Entries.Count} items • {ResolvedRankingCount(_activeRankedList)} gekoppeld";
    }

    void RematchRanking_Click(object sender, RoutedEventArgs e)
    {
        if (_activeRankedList is null) return;
        MatchRankingList(_activeRankedList);
        RefreshRankingView();
        RankingStatusText.Text = $"Opnieuw gekoppeld: {ResolvedRankingCount(_activeRankedList)}/{_activeRankedList.Entries.Count}.";
    }

    void MatchRankingList(RankedList list)
    {
        foreach (var entry in list.Entries)
        {
            if (entry.HasStableSongLink && entry.MatchMethod.StartsWith("Handmatig", StringComparison.OrdinalIgnoreCase)) continue;
            var candidates = FindRankingCandidates(entry, 8);
            var best = candidates.FirstOrDefault();
            var uniqueEnough = best is not null && best.Score >= 88 && (candidates.Count < 2 || best.Score - candidates[1].Score >= 5);
            if (uniqueEnough)
            {
                CaptureRankingSongLink(entry, best!.Song);
                entry.MatchConfidence = best.Score;
                entry.MatchMethod = best.Score >= 98 ? "Exact" : "Automatisch";
                entry.MatchStatus = "Gekoppeld";
            }
            else
            {
                ClearRankingSongLink(entry);
                entry.MatchConfidence = best?.Score ?? 0;
                entry.MatchMethod = best is null ? "" : "Controle nodig";
                entry.MatchStatus = candidates.Count > 1 ? "Meerdere matches" : "Niet gevonden";
            }
        }
    }

    List<RankingMatchCandidate> FindRankingCandidates(RankedListEntry entry, int take = 50, string? overrideQuery = null)
    {
        var rawQuery = (overrideQuery ?? "").Trim();

        // Een handmatige zoekopdracht zoekt onafhankelijk van de oorspronkelijke
        // Excel-regel door de volledige database. Zo kan ook een compleet andere
        // titel, versie, map of bestandsnaam worden gekozen.
        if (!string.IsNullOrWhiteSpace(rawQuery))
        {
            var query = NormalizeRankingText(rawQuery);
            var queryTokens = TokenSet(query);
            var rows = new List<RankingMatchCandidate>();
            foreach (var song in GetIndexedRankingSearchPool(rawQuery))
            {
                var artist = NormalizeRankingText(song.Artist);
                var title = NormalizeRankingText(song.Title);
                var file = NormalizeRankingText(song.FileName);
                var folders = NormalizeRankingText(song.AllFolders);
                var combined = NormalizeRankingText($"{song.Artist} {song.Title} {song.FileName} {song.AllFolders} {song.SpotifyId} {song.SpotifyIsrc}");

                var exactTitle = title == query;
                var exactArtistTitle = NormalizeRankingText($"{song.Artist} {song.Title}") == query;
                var direct = combined.Contains(query, StringComparison.Ordinal);
                var tokenHits = queryTokens.Count == 0 ? 0 : queryTokens.Count(t => combined.Contains(t, StringComparison.Ordinal));
                var allTokens = queryTokens.Count > 0 && tokenHits == queryTokens.Count;
                var similarity = Similarity(query, NormalizeRankingText($"{song.Artist} {song.Title}"));

                if (!exactTitle && !exactArtistTitle && !direct && !allTokens && similarity < .35) continue;

                var score = exactArtistTitle ? 100 : exactTitle ? 98 :
                    direct ? 92 : allTokens ? 86 : (int)Math.Round(similarity * 80);
                if (artist.StartsWith(query, StringComparison.Ordinal) || title.StartsWith(query, StringComparison.Ordinal)) score = Math.Max(score, 95);
                else if (artist.Contains(query, StringComparison.Ordinal) || title.Contains(query, StringComparison.Ordinal)) score = Math.Max(score, 90);
                if (file.Contains(query, StringComparison.Ordinal) || folders.Contains(query, StringComparison.Ordinal)) score = Math.Max(score, 82);

                rows.Add(new RankingMatchCandidate
                {
                    Song = song,
                    Score = Math.Clamp(score, 0, 100),
                    Reason = exactTitle || exactArtistTitle ? "exact" : direct ? "tekstmatch" : allTokens ? "alle zoekwoorden" : "vergelijkbaar"
                });
            }
            return rows.OrderByDescending(x => x.Score)
                .ThenBy(x => x.Song.Artist)
                .ThenBy(x => x.Song.Title)
                .Take(Math.Clamp(take, 1, 500))
                .ToList();
        }

        // Zonder handmatige zoektekst blijft de automatische fuzzy koppeling op de
        // artiest en titel uit de geïmporteerde lijst actief.
        var artistEntry = NormalizeRankingText(entry.Artist);
        var titleEntry = NormalizeRankingText(entry.Title);
        var artistTokens = TokenSet(artistEntry);
        var titleTokens = TokenSet(titleEntry);
        var automaticRows = new List<RankingMatchCandidate>();
        foreach (var song in GetIndexedRankingAutomaticPool(entry))
        {
            var sa = NormalizeRankingText(song.Artist);
            var st = NormalizeRankingText(song.Title);
            var titleScore = Similarity(titleEntry, st);
            var artistScore = Similarity(artistEntry, sa);
            var tokenTitle = TokenSimilarity(titleTokens, TokenSet(st));
            var tokenArtist = TokenSimilarity(artistTokens, TokenSet(sa));
            var score = (int)Math.Round(100 * (titleScore * .62 + artistScore * .28 + tokenTitle * .07 + tokenArtist * .03));
            if (!string.IsNullOrWhiteSpace(titleEntry) && titleEntry == st) score = Math.Max(score, artistEntry == sa ? 100 : 94);
            if (!string.IsNullOrWhiteSpace(entry.Category) && song.AllFolders.Contains(entry.Category, StringComparison.OrdinalIgnoreCase)) score += 2;
            if (score < 35) continue;
            automaticRows.Add(new RankingMatchCandidate { Song = song, Score = Math.Clamp(score, 0, 100), Reason = titleEntry == st ? "titel exact" : "fuzzy" });
        }
        return automaticRows.OrderByDescending(x => x.Score).ThenBy(x => x.Song.Artist).Take(take).ToList();
    }

    static string NormalizeRankingText(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var text = value.ToLowerInvariant().Normalize(System.Text.NormalizationForm.FormD);
        text = new string(text.Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark).ToArray());
        text = System.Text.RegularExpressions.Regex.Replace(text, @"\b(feat|featuring|ft|pres|presents|vs)\.?\b", " ");
        text = System.Text.RegularExpressions.Regex.Replace(text, @"[\[\(].*?[\]\)]", " ");
        text = System.Text.RegularExpressions.Regex.Replace(text, @"\b(radio edit|extended mix|original mix|club mix|remaster(ed)?|edit|version|mix)\b", " ");
        text = System.Text.RegularExpressions.Regex.Replace(text, @"[^a-z0-9]+", " ");
        return System.Text.RegularExpressions.Regex.Replace(text, @"\s+", " ").Trim();
    }

    static HashSet<string> TokenSet(string value) => value.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal);
    static double TokenSimilarity(HashSet<string> a, HashSet<string> b)
    {
        if (a.Count == 0 || b.Count == 0) return 0;
        var intersection = a.Intersect(b).Count();
        return (2.0 * intersection) / (a.Count + b.Count);
    }
    static double Similarity(string a, string b)
    {
        if (a == b) return 1;
        if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return 0;
        var d = new int[b.Length + 1];
        for (var j = 0; j <= b.Length; j++) d[j] = j;
        for (var i = 1; i <= a.Length; i++)
        {
            var prev = d[0]; d[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var temp = d[j];
                d[j] = Math.Min(Math.Min(d[j] + 1, d[j - 1] + 1), prev + (a[i - 1] == b[j - 1] ? 0 : 1));
                prev = temp;
            }
        }
        return 1.0 - (double)d[b.Length] / Math.Max(a.Length, b.Length);
    }

    void RankingEntriesGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var entry = SelectedRankingEntry;
        _rankingCandidates.Clear(); _rankingSpotifyResults.Clear();
        if (entry is null) { RankingSelectedEntryText.Text = "Geen lijstregel geselecteerd"; return; }
        var linkedSong = ResolveRankingEntrySong(entry, true);
        RankingSelectedEntryText.Text = entry.Display + (linkedSong is null ? "" : $"\nNu gekoppeld aan: {linkedSong.Display}");
        _updatingRankingCandidateSearch = true;
        RankingCandidateSearchBox.Text = $"{entry.Artist} {entry.Title}";
        _updatingRankingCandidateSearch = false;
        foreach (var candidate in FindRankingCandidates(entry, 12, null)) _rankingCandidates.Add(candidate);
        RankingMatchHelpText.Text = linkedSong is not null
            ? $"{entry.MatchStatus} via {entry.MatchMethod}, score {entry.MatchConfidence}%. Kies rechtstreeks uit de bibliotheekmap of gebruik Zoek ruimer."
            : "Kies bij voorkeur rechtstreeks een song uit de bibliotheekmap. Zoek ruimer is alleen nodig als fallback.";
    }

    void RankingCandidateSearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_updatingRankingCandidateSearch) return;
        _rankingCandidateSearchTimer.Stop();
        _rankingCandidateSearchTimer.Start();
    }
    void SearchRankingCandidates_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedRankingEntry is RankedListEntry entry) PopulateRankingCandidates(entry, RankingCandidateSearchBox.Text);
    }
    void PopulateRankingCandidates(RankedListEntry entry, string? query)
    {
        _rankingCandidates.Clear();
        foreach (var candidate in FindRankingCandidates(entry, 250, query)) _rankingCandidates.Add(candidate);
        RankingMatchHelpText.Text = $"{_rankingCandidates.Count} databasekandidaten. Controleer versie, map en audiobestand vóór koppelen.";
    }
    void LinkRankingCandidate_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedRankingEntry is not RankedListEntry entry || RankingCandidatesList.SelectedItem is not RankingMatchCandidate candidate) return;
        LinkRankingEntry(entry, candidate.Song, candidate.Score, "Handmatig");
    }
    void RankingCandidatesList_MouseDoubleClick(object sender, MouseButtonEventArgs e) => LinkRankingCandidate_Click(sender, e);
    void LinkRankingEntry(RankedListEntry entry, Song song, int score, string method)
    {
        if (!CanLinkChartSong(entry, song, out var reason))
        {
            RankingStatusText.Text = reason;
            WpfMessageBox.Show(reason, "Dubbele hitlijsttrack", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        CaptureRankingSongLink(entry, song); entry.Artist = song.Artist; entry.Title = song.Title; entry.Category = song.Category;
        entry.MatchStatus = "Gekoppeld"; entry.MatchMethod = method; entry.MatchConfidence = score;
        if (entry.PeakPosition <= 0) entry.PeakPosition = entry.Key;
        RecalculateWeeklyChartHistory(_activeRankedList, false);
        RankingEntriesGrid.Items.Refresh(); RankingSelectedEntryText.Text = $"{entry.Display}\nGekoppeld aan: {song.Display}";
        RankingStatusText.Text = $"Gekoppeld via Rotation One-bibliotheek: {entry.Display} → {song.Display}.";
        ValidateActiveWeeklyChart(false);
    }
    void UnlinkRankingEntry_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedRankingEntry is not RankedListEntry entry) return;
        ClearRankingSongLink(entry); entry.MatchStatus = "Niet gekoppeld"; entry.MatchMethod = ""; entry.MatchConfidence = 0;
        RecalculateWeeklyChartHistory(_activeRankedList, false);
        RankingEntriesGrid.Items.Refresh(); RankingStatusText.Text = $"Koppeling verwijderd voor {entry.Display}.";
    }
    void AddAudioAndLinkRanking_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedRankingEntry is not RankedListEntry entry) return;
        var dlg = new WpfOpenFileDialog { Filter = "Audio (*.mp3;*.wav;*.flac;*.m4a)|*.mp3;*.wav;*.flac;*.m4a|Alle bestanden|*.*" };
        if (dlg.ShowDialog() != true) return;
        string sharedFile;
        try { sharedFile = CopyImportedAudioToSharedSongsFolder(dlg.FileName, GetSharedExportSongsFolder()); }
        catch (Exception ex) { WpfMessageBox.Show("Audio kon niet naar de gedeelde export\\songs-map worden gekopieerd.\n\n" + ex.Message, "Audio toevoegen", MessageBoxButton.OK, MessageBoxImage.Error); return; }
        var targetCategory = string.IsNullOrWhiteSpace(entry.Category) ? "Lijsten" : entry.Category;
        var song = new Song { Id = _songs.Where(x => x.Id < 0).Select(x => x.Id).DefaultIfEmpty(0).Min() - 1, Artist = entry.Artist, Title = entry.Title, Category = targetCategory, AllFolders = targetCategory, FileName = sharedFile, LocalFileName = sharedFile, DurationSource = "Lokaal toegevoegd", PathResolutionInfo = "Rotation One gedeelde export\\songs" };
        try { using var reader = new AudioFileReader(sharedFile); song.Duration = reader.TotalTime; } catch { }
        _songs.Add(song);
        QueueMmdSync(song);
        RebuildDatabaseIndexes(); RefreshFolderTree(); ApplyDatabaseFilter(); ApplyRankingFolderFilter(); RefreshJingleFolderTree(); ApplyJingleFolderFilter();
        LinkRankingEntry(entry, song, 100, "Handmatig lokaal");
    }
    async void SearchRankingSpotify_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedRankingEntry is not RankedListEntry entry) return;
        try
        {
            RankingMatchHelpText.Text = "Spotify wordt doorzocht…"; _rankingSpotifyResults.Clear();
            var rows = await _spotifyService.SearchAsync(_settings.SpotifyClientId, _settings.SpotifyClientSecret, entry.Artist, entry.Title);
            foreach (var row in rows) _rankingSpotifyResults.Add(row);
            if (rows.Count > 0) RankingSpotifyResultsList.SelectedIndex = 0;
            RankingMatchHelpText.Text = rows.Count == 0 ? "Geen Spotify-resultaten." : $"{rows.Count} Spotify-resultaten. Geen lokale BPM- of keyanalyse.";
        }
        catch (Exception ex) { RankingMatchHelpText.Text = ex.Message; }
    }
    void ApplyRankingSpotify_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedRankingEntry is not RankedListEntry entry || RankingSpotifyResultsList.SelectedItem is not SpotifyTrackInfo info) return;
        entry.SpotifyId = info.Id; entry.SpotifyDisplay = info.Display;
        var song = ResolveRankingEntrySong(entry, true);
        if (song is not null) ApplySpotifyInfo(song, info);
        RankingMatchHelpText.Text = song is null ? "Spotify-resultaat aan lijstregel bewaard. Koppel nog een database-song voor uitzending." : $"Spotify-metadata toegepast op {song.Display}.";
    }

    void LoadWeeklyChartSettings()
    {
        if (ChartNameEdit is null) return;
        if (_activeRankedList is null)
        {
            var today = DateTime.Today;
            var defaultEnd = today.AddDays(4);
            ChartNameEdit.Text = "Top 50";
            ChartYearEdit.Text = ISOWeek.GetYear(today).ToString();
            ChartWeekEdit.Text = ISOWeek.GetWeekOfYear(today).ToString();
            ChartSizeEdit.Text = "50";
            ChartJingleFolderEdit.Text = "";
            ChartBroadcastDatePicker.SelectedDate = today;
            ChartBroadcastEndDatePicker.SelectedDate = defaultEnd;
            RankingPeriodStartPicker.SelectedDate = today;
            RankingPeriodEndPicker.SelectedDate = defaultEnd;
            SelectChartPreset(50);
            UpdateChartWeekPeriodText(today, defaultEnd);
            ChartValidationText.Text = "";
            LoadHookOverviewSettingsToUi();
            return;
        }
        ChartNameEdit.Text = string.IsNullOrWhiteSpace(_activeRankedList.ChartName) ? _activeRankedList.Name : _activeRankedList.ChartName;
        ChartYearEdit.Text = _activeRankedList.ChartYear.ToString();
        ChartWeekEdit.Text = _activeRankedList.ChartWeek.ToString();
        ChartSizeEdit.Text = Math.Max(1, _activeRankedList.ChartSize).ToString();
        ChartJingleFolderEdit.Text = _activeRankedList.NumberJingleFolder;
        var safeYear = Math.Clamp(_activeRankedList.ChartYear, 2000, 2200);
        var safeWeek = Math.Clamp(_activeRankedList.ChartWeek, 1, ISOWeek.GetWeeksInYear(safeYear));
        var editionMonday = ISOWeek.ToDateTime(safeYear, safeWeek, DayOfWeek.Monday);
        var start = (_activeRankedList.BroadcastDate ?? editionMonday.AddDays(5)).Date;
        // Legacy weekeditie zonder einddatum: toon de oude volledige ISO-weekdekking.
        // Zodra de gebruiker opslaat, wordt dit een expliciete datumrange.
        var end = (_activeRankedList.BroadcastEndDate ?? editionMonday.AddDays(6)).Date;
        if (end < start) end = start;
        ChartBroadcastDatePicker.SelectedDate = start;
        ChartBroadcastEndDatePicker.SelectedDate = end;
        RankingPeriodStartPicker.SelectedDate = start;
        RankingPeriodEndPicker.SelectedDate = end;
        SelectChartPreset(_activeRankedList.ChartSize);
        UpdateChartWeekPeriodText(start, end);
        ChartVariantPolicyBox.SelectedIndex = _activeRankedList.VariantPolicy.Equals("Blokkeren", StringComparison.OrdinalIgnoreCase) ? 0 : _activeRankedList.VariantPolicy.Equals("Toestaan", StringComparison.OrdinalIgnoreCase) ? 2 : 1;
        ValidateActiveWeeklyChart(false);
        LoadHookOverviewSettingsToUi();
    }

    void ChartPresetBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        // SelectionChanged can fire while MainWindow.xaml is still constructing.
        // At that moment controls declared later in the XAML (ChartSizeEdit/ChartNameEdit)
        // are not available yet. Ignore that early initialization event.
        if (ChartPresetBox is null || ChartSizeEdit is null || ChartNameEdit is null) return;
        if (ChartPresetBox.SelectedItem is not ComboBoxItem item ||
            !int.TryParse(item.Tag?.ToString(), out var size) || size <= 0) return;

        ChartSizeEdit.Text = size.ToString();
        ChartNameEdit.Text = $"Top {size}";
    }

    void SelectChartPreset(int size)
    {
        if (ChartPresetBox is null) return;
        ChartPresetBox.SelectionChanged -= ChartPresetBox_SelectionChanged;
        ChartPresetBox.SelectedIndex = size == 30 ? 0 : size == 50 ? 1 : size == 100 ? 2 : 3;
        ChartPresetBox.SelectionChanged += ChartPresetBox_SelectionChanged;
    }

    void ChartBroadcastDatePicker_SelectedDateChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ChartBroadcastDatePicker?.SelectedDate is not DateTime date || ChartYearEdit is null) return;
        date = date.Date;
        ChartYearEdit.Text = ISOWeek.GetYear(date).ToString();
        ChartWeekEdit.Text = ISOWeek.GetWeekOfYear(date).ToString();

        var end = ChartBroadcastEndDatePicker?.SelectedDate?.Date;
        if (!end.HasValue || end.Value < date)
        {
            end = date.AddDays(4);
            if (ChartBroadcastEndDatePicker is not null)
                ChartBroadcastEndDatePicker.SelectedDate = end;
        }

        RankingPeriodStartPicker.SelectedDate = date;
        RankingPeriodEndPicker.SelectedDate = end;
        UpdateChartWeekPeriodText(date, end);
    }

    void ChartBroadcastEndDatePicker_SelectedDateChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ChartBroadcastDatePicker?.SelectedDate is not DateTime start || ChartBroadcastEndDatePicker?.SelectedDate is not DateTime end) return;
        start = start.Date;
        end = end.Date;
        if (end < start)
        {
            end = start;
            ChartBroadcastEndDatePicker.SelectedDate = end;
        }
        RankingPeriodStartPicker.SelectedDate = start;
        RankingPeriodEndPicker.SelectedDate = end;
        UpdateChartWeekPeriodText(start, end);
    }

    void BeginNewWeeklyChart_Click(object sender, RoutedEventArgs e)
    {
        var source = _activeRankedList;
        _activeRankedList = null;
        RankingListsList.SelectedItem = null;

        var sourceStart = source?.BroadcastDate
            ?? (source is not null
                ? ISOWeek.ToDateTime(source.ChartYear, Math.Clamp(source.ChartWeek, 1, ISOWeek.GetWeeksInYear(source.ChartYear)), DayOfWeek.Saturday)
                : DateTime.Today);
        var sourceEnd = source?.BroadcastEndDate ?? sourceStart.AddDays(4);
        var spanDays = Math.Max(0, (sourceEnd.Date - sourceStart.Date).Days);

        var targetDate = source is null ? sourceStart.Date : sourceStart.Date.AddDays(7);
        var targetEnd = targetDate.AddDays(spanDays);
        var targetYear = ISOWeek.GetYear(targetDate);
        var targetWeek = ISOWeek.GetWeekOfYear(targetDate);

        ChartNameEdit.Text = source?.ChartName ?? "Top 50";
        ChartSizeEdit.Text = Math.Max(1, source?.ChartSize ?? 50).ToString();
        ChartJingleFolderEdit.Text = source?.NumberJingleFolder ?? "";
        ChartVariantPolicyBox.SelectedIndex = source?.VariantPolicy.Equals("Blokkeren", StringComparison.OrdinalIgnoreCase) == true ? 0
            : source?.VariantPolicy.Equals("Toestaan", StringComparison.OrdinalIgnoreCase) == true ? 2 : 1;
        ChartYearEdit.Text = targetYear.ToString();
        ChartWeekEdit.Text = targetWeek.ToString();
        ChartBroadcastDatePicker.SelectedDate = targetDate;
        ChartBroadcastEndDatePicker.SelectedDate = targetEnd;
        RankingPeriodStartPicker.SelectedDate = targetDate;
        RankingPeriodEndPicker.SelectedDate = targetEnd;
        SelectChartPreset(Math.Max(1, source?.ChartSize ?? 50));
        UpdateChartWeekPeriodText(targetDate, targetEnd);
        ChartValidationText.Text = "";
        RankingStatusText.Text = $"Nieuwe hitlijst instellen voor week {targetWeek:00}/{targetYear}. Geldig {targetDate:dd/MM/yyyy} t.e.m. {targetEnd:dd/MM/yyyy}.";
    }

    void PreviousChartWeek_Click(object sender, RoutedEventArgs e) => ShiftChartWeek(-1);
    void NextChartWeek_Click(object sender, RoutedEventArgs e) => ShiftChartWeek(1);

    void ShiftChartWeek(int deltaWeeks)
    {
        var year = int.TryParse(ChartYearEdit.Text, out var y) ? Math.Clamp(y, 2000, 2200) : ISOWeek.GetYear(DateTime.Today);
        var maxWeek = ISOWeek.GetWeeksInYear(year);
        var week = int.TryParse(ChartWeekEdit.Text, out var w) ? Math.Clamp(w, 1, maxWeek) : ISOWeek.GetWeekOfYear(DateTime.Today);
        var current = ISOWeek.ToDateTime(year, week, DayOfWeek.Monday).AddDays(deltaWeeks * 7);
        var newYear = ISOWeek.GetYear(current);
        var newWeek = ISOWeek.GetWeekOfYear(current);
        ChartYearEdit.Text = newYear.ToString();
        ChartWeekEdit.Text = newWeek.ToString();

        var oldStart = ChartBroadcastDatePicker.SelectedDate?.Date;
        var oldEnd = ChartBroadcastEndDatePicker.SelectedDate?.Date;
        var spanDays = oldStart.HasValue && oldEnd.HasValue ? Math.Max(0, (oldEnd.Value - oldStart.Value).Days) : 4;
        var weekday = oldStart?.DayOfWeek ?? DayOfWeek.Saturday;
        var target = ISOWeek.ToDateTime(newYear, newWeek, weekday);
        var targetEnd = target.AddDays(spanDays);
        ChartBroadcastDatePicker.SelectedDate = target;
        ChartBroadcastEndDatePicker.SelectedDate = targetEnd;
        RankingPeriodStartPicker.SelectedDate = target;
        RankingPeriodEndPicker.SelectedDate = targetEnd;
        UpdateChartWeekPeriodText(target, targetEnd);
        RankingStatusText.Text = $"Week {newWeek:00}/{newYear} geselecteerd • geldig {target:dd/MM/yyyy} t.e.m. {targetEnd:dd/MM/yyyy}.";
    }

    (int Year, int Week, DateTime BroadcastDate, DateTime BroadcastEndDate) ReadChartWeekSelection()
    {
        var year = int.TryParse(ChartYearEdit.Text, out var y) ? Math.Clamp(y, 2000, 2200) : ISOWeek.GetYear(DateTime.Today);
        var maxWeek = ISOWeek.GetWeeksInYear(year);
        var week = int.TryParse(ChartWeekEdit.Text, out var w) ? Math.Clamp(w, 1, maxWeek) : ISOWeek.GetWeekOfYear(DateTime.Today);
        var selected = ChartBroadcastDatePicker.SelectedDate;
        var weekday = selected?.DayOfWeek ?? DayOfWeek.Saturday;
        var date = ISOWeek.ToDateTime(year, week, weekday).Date;

        ChartYearEdit.Text = year.ToString();
        ChartWeekEdit.Text = week.ToString();
        if (!selected.HasValue || ISOWeek.GetYear(selected.Value) != year || ISOWeek.GetWeekOfYear(selected.Value) != week)
            ChartBroadcastDatePicker.SelectedDate = date;
        else
            date = selected.Value.Date;

        var end = ChartBroadcastEndDatePicker.SelectedDate?.Date ?? date.AddDays(4);
        if (end < date)
        {
            end = date;
            ChartBroadcastEndDatePicker.SelectedDate = end;
        }
        return (year, week, date, end);
    }

    void ChartWeekFields_LostFocus(object sender, RoutedEventArgs e) => ApplyChartWeekToCalendar(false);
    void ApplyChartWeekToCalendar_Click(object sender, RoutedEventArgs e) => ApplyChartWeekToCalendar(true);

    void ApplyChartWeekToCalendar(bool showStatus)
    {
        var year = int.TryParse(ChartYearEdit.Text, out var y) ? Math.Clamp(y, 2000, 2200) : ISOWeek.GetYear(DateTime.Today);
        var maxWeek = ISOWeek.GetWeeksInYear(year);
        var week = int.TryParse(ChartWeekEdit.Text, out var w) ? Math.Clamp(w, 1, maxWeek) : ISOWeek.GetWeekOfYear(DateTime.Today);
        ChartYearEdit.Text = year.ToString();
        ChartWeekEdit.Text = week.ToString();
        var monday = ISOWeek.ToDateTime(year, week, DayOfWeek.Monday);
        var currentStart = ChartBroadcastDatePicker.SelectedDate?.Date;
        var currentEnd = ChartBroadcastEndDatePicker.SelectedDate?.Date;
        var spanDays = currentStart.HasValue && currentEnd.HasValue ? Math.Max(0, (currentEnd.Value - currentStart.Value).Days) : 4;
        var weekday = currentStart?.DayOfWeek ?? DayOfWeek.Saturday;

        DateTime start;
        if (!currentStart.HasValue || ISOWeek.GetYear(currentStart.Value) != year || ISOWeek.GetWeekOfYear(currentStart.Value) != week)
            start = ISOWeek.ToDateTime(year, week, weekday).Date;
        else
            start = currentStart.Value;

        var end = start.AddDays(spanDays);
        ChartBroadcastDatePicker.SelectedDate = start;
        ChartBroadcastEndDatePicker.SelectedDate = end;
        RankingPeriodStartPicker.SelectedDate = start;
        RankingPeriodEndPicker.SelectedDate = end;
        UpdateChartWeekPeriodText(start, end);
        if (showStatus) RankingStatusText.Text = $"Editieweek {week:00}/{year}. Geldigheidsperiode: {start:dd/MM/yyyy} t.e.m. {end:dd/MM/yyyy}.";
    }

    void UpdateChartWeekPeriodText(DateTime date, DateTime? endDate = null)
    {
        if (ChartWeekPeriodText is null) return;
        var start = date.Date;
        var end = (endDate ?? start).Date;
        if (end < start) end = start;
        var year = ISOWeek.GetYear(start);
        var week = ISOWeek.GetWeekOfYear(start);
        var monday = ISOWeek.ToDateTime(year, week, DayOfWeek.Monday);
        var sunday = monday.AddDays(6);
        var crossesWeek = ISOWeek.GetYear(end) != year || ISOWeek.GetWeekOfYear(end) != week;
        var crossText = crossesWeek ? " • loopt door in volgende ISO-week" : "";
        ChartWeekPeriodText.Text =
            $"Editie week {week:00}/{year}: {monday:dddd d MMMM yyyy} t/m {sunday:dddd d MMMM yyyy} • " +
            $"deze lijst actief van {start:dddd d MMMM yyyy} t/m {end:dddd d MMMM yyyy}{crossText}";
    }

    void SaveWeeklyChartSettings_Click(object sender, RoutedEventArgs e)
    {
        if (_activeRankedList is null) return;
        var selection = ReadChartWeekSelection();
        var broadcastDate = selection.BroadcastDate;
        var broadcastEndDate = selection.BroadcastEndDate;
        var chartYear = selection.Year;
        var chartWeek = selection.Week;
        _activeRankedList.IsWeeklyChart = true;
        _activeRankedList.ChartName = string.IsNullOrWhiteSpace(ChartNameEdit.Text) ? "Hitlijst" : ChartNameEdit.Text.Trim();
        _activeRankedList.ChartYear = chartYear;
        _activeRankedList.ChartWeek = chartWeek;
        _activeRankedList.BroadcastDate = broadcastDate.Date;
        _activeRankedList.BroadcastEndDate = broadcastEndDate.Date;
        _activeRankedList.ChartSize = int.TryParse(ChartSizeEdit.Text, out var size) ? Math.Clamp(size, 1, 500) : 50;
        _activeRankedList.NumberJingleFolder = ChartJingleFolderEdit.Text.Trim();
        _activeRankedList.VariantPolicy = ChartVariantPolicyBox.SelectedIndex == 0 ? "Blokkeren" : ChartVariantPolicyBox.SelectedIndex == 2 ? "Toestaan" : "Waarschuwen";
        SaveHookOverviewSettingsFromUi();
        _activeRankedList.Name = $"{_activeRankedList.ChartName} – week {_activeRankedList.ChartWeek:00}/{_activeRankedList.ChartYear}";
        ChartYearEdit.Text = chartYear.ToString();
        ChartWeekEdit.Text = chartWeek.ToString();
        ResizeChartEntries(_activeRankedList, _activeRankedList.ChartSize);
        RankingListsList.Items.Refresh();
        RefreshRankingView();
        RefreshTemplateReferenceChoices();
        RankingPeriodStartPicker.SelectedDate = broadcastDate.Date;
        RankingPeriodEndPicker.SelectedDate = broadcastEndDate.Date;
        UpdateChartWeekPeriodText(broadcastDate, broadcastEndDate);
        ValidateActiveWeeklyChart(true);
    }

    void ResizeChartEntries(RankedList list, int size)
    {
        foreach (var row in list.Entries.Where(x => x.Key > size).ToList()) list.Entries.Remove(row);
        for (var position = 1; position <= size; position++)
            if (!list.Entries.Any(x => x.Key == position))
                list.Entries.Add(new RankedListEntry { Order = size + 1 - position, Key = position, PeakPosition = position, Selected = true });
        foreach (var row in list.Entries) row.Order = Math.Max(1, size + 1 - row.Key);
    }

    void CreateWeeklyChart_Click(object sender, RoutedEventArgs e)
    {
        var selection = ReadChartWeekSelection();
        var date = selection.BroadcastDate;
        var endDate = selection.BroadcastEndDate;
        var year = selection.Year;
        var week = selection.Week;
        var size = int.TryParse(ChartSizeEdit.Text, out var parsedSize) ? Math.Clamp(parsedSize, 1, 500) : 50;
        var chartName = string.IsNullOrWhiteSpace(ChartNameEdit.Text) ? $"Top {size}" : ChartNameEdit.Text.Trim();
        if (_rankedLists.Any(x => x.IsWeeklyChart && x.ChartYear == year && x.ChartWeek == week && x.ChartName.Equals(chartName, StringComparison.OrdinalIgnoreCase)))
        {
            RankingStatusText.Text = $"{chartName} week {week:00}/{year} bestaat al. Selecteer die editie in de lijst links.";
            return;
        }
        var list = new RankedList
        {
            IsWeeklyChart = true, ChartName = chartName, ChartYear = year, ChartWeek = week,
            BroadcastDate = date.Date, BroadcastEndDate = endDate.Date,
            ChartSize = size, Name = $"{chartName} – week {week:00}/{year}", SheetName = "Wekelijkse hitlijst",
            NumberJingleFolder = ChartJingleFolderEdit.Text.Trim(),
            VariantPolicy = ChartVariantPolicyBox.SelectedIndex == 0 ? "Blokkeren" : ChartVariantPolicyBox.SelectedIndex == 2 ? "Toestaan" : "Waarschuwen"
        };
        if (HookOverviewEnabledCheck is not null)
        {
            list.HookOverviewEnabled = HookOverviewEnabledCheck.IsChecked == true;
            list.HookOverviewTriggerPositionsCsv = string.IsNullOrWhiteSpace(HookOverviewTriggersEdit.Text) ? "10" : HookOverviewTriggersEdit.Text.Trim();
            list.HookOverviewCount = int.TryParse(HookOverviewCountEdit.Text, out var hc) ? Math.Clamp(hc, 1, 30) : 10;
            list.HookOverviewDirection = (HookOverviewDirectionBox.SelectedItem as ComboBoxItem)?.Content?.ToString()?.StartsWith("Komende", StringComparison.OrdinalIgnoreCase) == true ? "Komende" : "Afgelopen";
            list.HookMaxSeconds = double.TryParse(HookMaxSecondsEdit.Text.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var hs) ? Math.Clamp(hs, 1, 10) : 10;
            list.HookNumberJingleBeforeEach = HookNumberJingleCheck.IsChecked != false;
        }
        ResizeChartEntries(list, size);
        _rankedLists.Add(list);
        RankingListsList.SelectedItem = list;
        RefreshTemplateReferenceChoices();
        RefreshFolderTree();
        RankingStatusText.Text = $"Lege {chartName} voor week {week:00}/{year} aangemaakt met {size} posities. Actief van {date:dddd d MMMM yyyy} t.e.m. {endDate:dddd d MMMM yyyy}.";
    }

    void CloneWeeklyChart_Click(object sender, RoutedEventArgs e)
    {
        if (_activeRankedList is null) { RankingStatusText.Text = "Selecteer eerst de vorige hitlijstweek."; return; }
        SaveWeeklyChartSettings_Click(sender, e);
        var nextDate = ISOWeek.ToDateTime(_activeRankedList.ChartYear, _activeRankedList.ChartWeek, DayOfWeek.Monday).AddDays(7);
        var nextYear = ISOWeek.GetYear(nextDate);
        var nextWeek = ISOWeek.GetWeekOfYear(nextDate);
        if (_rankedLists.Any(x => x.IsWeeklyChart && x.ChartYear == nextYear && x.ChartWeek == nextWeek && x.ChartName.Equals(_activeRankedList.ChartName, StringComparison.OrdinalIgnoreCase)))
        { RankingStatusText.Text = $"{_activeRankedList.ChartName} week {nextWeek:00}/{nextYear} bestaat al."; return; }
        var copy = new RankedList
        {
            IsWeeklyChart = true, ChartName = _activeRankedList.ChartName, ChartYear = nextYear, ChartWeek = nextWeek,
            BroadcastDate = (_activeRankedList.BroadcastDate ?? ISOWeek.ToDateTime(_activeRankedList.ChartYear, _activeRankedList.ChartWeek, DayOfWeek.Saturday)).AddDays(7),
            BroadcastEndDate = (_activeRankedList.BroadcastEndDate
                ?? (_activeRankedList.BroadcastDate ?? ISOWeek.ToDateTime(_activeRankedList.ChartYear, _activeRankedList.ChartWeek, DayOfWeek.Saturday)).AddDays(4)).AddDays(7),
            ChartSize = _activeRankedList.ChartSize, PreviousEditionId = _activeRankedList.Id,
            NumberJingleFolder = _activeRankedList.NumberJingleFolder, VariantPolicy = _activeRankedList.VariantPolicy,
            HookOverviewEnabled = _activeRankedList.HookOverviewEnabled, HookOverviewTriggerPositionsCsv = _activeRankedList.HookOverviewTriggerPositionsCsv,
            HookOverviewCount = _activeRankedList.HookOverviewCount, HookOverviewDirection = _activeRankedList.HookOverviewDirection, HookMaxSeconds = _activeRankedList.HookMaxSeconds,
            HookNumberJingleBeforeEach = _activeRankedList.HookNumberJingleBeforeEach, HookEffectArtist = _activeRankedList.HookEffectArtist, HookEffectTitle = _activeRankedList.HookEffectTitle,
            HookEffectFileName = _activeRankedList.HookEffectFileName, HookEffectLocalFileName = _activeRankedList.HookEffectLocalFileName,
            Name = $"{_activeRankedList.ChartName} – week {nextWeek:00}/{nextYear}", SheetName = "Wekelijkse hitlijst"
        };
        foreach (var old in _activeRankedList.Entries.OrderBy(x => x.Key))
        {
            copy.Entries.Add(new RankedListEntry
            {
                Order = old.Order, Key = old.Key, PreviousPosition = old.Key, WeeksInChart = Math.Max(1, old.WeeksInChart) + 1,
                PeakPosition = old.PeakPosition > 0 ? Math.Min(old.PeakPosition, old.Key) : old.Key,
                Artist = old.Artist, Title = old.Title, Category = old.Category, Notes = old.Notes, SongId = old.SongId,
                LinkedArtist = old.LinkedArtist, LinkedTitle = old.LinkedTitle, LinkedFileName = old.LinkedFileName, LinkedLocalFileName = old.LinkedLocalFileName,
                LinkedIsrc = old.LinkedIsrc, LinkedSpotifyId = old.LinkedSpotifyId, LinkedFolderPath = old.LinkedFolderPath,
                MatchStatus = old.MatchStatus, MatchedDisplay = old.MatchedDisplay, MatchMethod = old.MatchMethod,
                MatchConfidence = old.MatchConfidence, SpotifyId = old.SpotifyId, SpotifyDisplay = old.SpotifyDisplay, Selected = old.Selected
            });
        }
        _rankedLists.Add(copy);
        RankingListsList.SelectedItem = copy;
        RefreshTemplateReferenceChoices();
        RefreshFolderTree();
        RankingStatusText.Text = $"Nieuwe editie week {nextWeek:00}/{nextYear} gemaakt. Versleep posities met Omhoog/Omlaag en vervang uitvallers rechtstreeks via de bibliotheekmap.";
    }

    void MoveChartEntryUp_Click(object sender, RoutedEventArgs e) => MoveChartEntry(-1);
    void MoveChartEntryDown_Click(object sender, RoutedEventArgs e) => MoveChartEntry(1);
    void MoveChartEntry(int direction)
    {
        if (_activeRankedList is null || SelectedRankingEntry is not RankedListEntry selected) return;
        var targetPosition = selected.Key + direction;
        var other = _activeRankedList.Entries.FirstOrDefault(x => x.Key == targetPosition);
        if (other is null) return;
        (selected.Key, other.Key) = (other.Key, selected.Key);
        selected.Order = Math.Max(1, _activeRankedList.ChartSize + 1 - selected.Key);
        other.Order = Math.Max(1, _activeRankedList.ChartSize + 1 - other.Key);
        RefreshRankingView();
        RankingEntriesGrid.SelectedItem = selected;
        ValidateActiveWeeklyChart(false);
    }

    void ValidateWeeklyChart_Click(object sender, RoutedEventArgs e) => ValidateActiveWeeklyChart(true);

    bool ValidateActiveWeeklyChart(bool showDialog)
    {
        if (_activeRankedList is null) return false;
        var problems = new List<string>();

        var resolvedRows = _activeRankedList.Entries
            .Select(entry => new { Entry = entry, Song = ResolveRankingEntrySong(entry, true) })
            .Where(x => x.Song is not null)
            .ToList();
        var duplicateSongs = resolvedRows
            .GroupBy(x => RankingStableSongIdentity(x.Song!))
            .Where(g => !string.IsNullOrWhiteSpace(g.Key) && g.Count() > 1)
            .ToList();
        foreach (var duplicate in duplicateSongs)
            problems.Add($"Dezelfde bibliotheeksong staat op posities {string.Join(", ", duplicate.Select(x => x.Entry.Key).OrderBy(x => x))}.");

        var duplicateTitles = _activeRankedList.Entries.Where(x => x.HasStableSongLink || x.SongId.HasValue || !string.IsNullOrWhiteSpace(x.Title))
            .GroupBy(x => NormalizeChartIdentity(x.Artist, x.Title)).Where(g => !string.IsNullOrWhiteSpace(g.Key) && g.Count() > 1).ToList();
        if (!_activeRankedList.VariantPolicy.Equals("Toestaan", StringComparison.OrdinalIgnoreCase))
            foreach (var duplicate in duplicateTitles)
                problems.Add($"Mogelijke titelvariant dubbel op posities {string.Join(", ", duplicate.Select(x => x.Key).OrderBy(x => x))}: {duplicate.First().Artist} – {duplicate.First().Title}.");
        var duplicatePositions = _activeRankedList.Entries.GroupBy(x => x.Key).Where(g => g.Count() > 1).ToList();
        foreach (var duplicate in duplicatePositions) problems.Add($"Positie {duplicate.Key} komt {duplicate.Count()} keer voor.");
        var missing = _activeRankedList.Entries.Count(x => x.Key >= 1 && x.Key <= _activeRankedList.ChartSize && ResolveRankingEntrySong(x, true) is null);
        if (missing > 0) problems.Add($"{missing} posities zijn nog niet aan een bibliotheeksong gekoppeld.");
        ChartValidationText.Text = problems.Count == 0 ? "Controle geslaagd: geen dubbele songs of posities." : string.Join("\n", problems.Take(8));
        if (showDialog) WpfMessageBox.Show(ChartValidationText.Text, "Hitlijstcontrole", MessageBoxButton.OK, problems.Count == 0 ? MessageBoxImage.Information : MessageBoxImage.Warning);
        return problems.All(x => !x.StartsWith("Dezelfde bibliotheeksong")
            && !x.StartsWith("Positie ")
            && !x.Contains("posities zijn nog niet aan een bibliotheeksong gekoppeld", StringComparison.OrdinalIgnoreCase)
            && !(_activeRankedList.VariantPolicy.Equals("Blokkeren", StringComparison.OrdinalIgnoreCase) && x.StartsWith("Mogelijke titelvariant")));
    }

    bool CanLinkChartSong(RankedListEntry target, Song song, out string reason)
    {
        reason = "";
        if (_activeRankedList is null || !_activeRankedList.IsWeeklyChart) return true;
        var identity = RankingStableSongIdentity(song);
        var duplicate = _activeRankedList.Entries
            .Where(x => !ReferenceEquals(x, target))
            .Select(x => new { Entry = x, Song = ResolveRankingEntrySong(x, true) })
            .FirstOrDefault(x => x.Song is not null && RankingStableSongIdentity(x.Song) == identity);
        if (duplicate is not null)
        { reason = $"Deze song staat al op positie {duplicate.Entry.Key} in deze lijst. Een bibliotheeksong kan maar één keer per weekeditie voorkomen."; return false; }
        var sameTitle = _activeRankedList.Entries.FirstOrDefault(x => !ReferenceEquals(x, target) && NormalizeChartIdentity(x.Artist, x.Title) == NormalizeChartIdentity(song.Artist, song.Title));
        if (sameTitle is not null && _activeRankedList.VariantPolicy.Equals("Blokkeren", StringComparison.OrdinalIgnoreCase))
        { reason = $"Een andere versie van deze titel staat al op positie {sameTitle.Key}. Varianten zijn voor deze lijst geblokkeerd."; return false; }
        if (sameTitle is not null && _activeRankedList.VariantPolicy.Equals("Waarschuwen", StringComparison.OrdinalIgnoreCase))
            RankingStatusText.Text = $"Waarschuwing: een mogelijke andere versie staat al op positie {sameTitle.Key}.";
        return true;
    }

    static string NormalizeChartIdentity(string artist, string title)
    {
        var value = $"{artist}|{title}".ToLowerInvariant();
        value = Regex.Replace(value, @"\b(radio edit|radio version|extended mix|extended|remix|edit|clean|explicit|version)\b", "");
        return Regex.Replace(value, @"[^a-z0-9]+", "").Trim();
    }

    async void PlanWeeklyChart_Click(object sender, RoutedEventArgs e)
    {
        if (_activeRankedList is null || !_activeRankedList.IsWeeklyChart) { RankingStatusText.Text = "Selecteer eerst een wekelijkse hitlijst."; return; }
        SaveWeeklyChartSettings_Click(sender, e);
        if (!ValidateActiveWeeklyChart(false)) { RankingStatusText.Text = "Planning gestopt: los eerst ontbrekende koppelingen, dubbele songs of dubbele posities op."; return; }
        var fallbackMonday = ISOWeek.ToDateTime(
            _activeRankedList.ChartYear,
            Math.Clamp(_activeRankedList.ChartWeek, 1, ISOWeek.GetWeeksInYear(_activeRankedList.ChartYear)),
            DayOfWeek.Monday).Date;
        var hasExplicitRange = _activeRankedList.BroadcastDate.HasValue && _activeRankedList.BroadcastEndDate.HasValue;
        var rangeStart = (hasExplicitRange ? _activeRankedList.BroadcastDate!.Value : fallbackMonday).Date;
        var rangeEnd = (hasExplicitRange ? _activeRankedList.BroadcastEndDate!.Value : fallbackMonday.AddDays(6)).Date;
        if (rangeEnd < rangeStart) (rangeStart, rangeEnd) = (rangeEnd, rangeStart);

        // 1.4.94: als de WERKDATUM bovenaan binnen de geldigheidsperiode valt,
        // plan exact die dag. Zo kan dezelfde editie zaterdag én de woensdag erna worden uitgezonden.
        var workDate = (PlanningDatePicker.SelectedDate ?? PlanningDate.Date).Date;
        var date = workDate >= rangeStart && workDate <= rangeEnd ? workDate : rangeStart;

        if (!hasExplicitRange)
        {
            var dateYear = ISOWeek.GetYear(date);
            var dateWeek = ISOWeek.GetWeekOfYear(date);
            if (dateYear != _activeRankedList.ChartYear || dateWeek != _activeRankedList.ChartWeek)
            {
                RankingStatusText.Text = $"Planning gestopt: {date:dd-MM-yyyy} ligt in week {dateWeek:00}/{dateYear}, maar de geselecteerde legacy-editie is week {_activeRankedList.ChartWeek:00}/{_activeRankedList.ChartYear}.";
                return;
            }
        }
        var startHour = int.TryParse(RankingStartHourEdit.Text, out var sh) ? Math.Clamp(sh, 0, 23) : 14;
        var endHour = int.TryParse(RankingEndHourEdit.Text, out var eh) ? Math.Clamp(eh, startHour + 1, 24) : Math.Min(24, startHour + 5);
        var rows = _activeRankedList.Entries.Where(x => ResolveRankingEntrySong(x, true) is not null && x.Key >= 1 && x.Key <= _activeRankedList.ChartSize).OrderByDescending(x => x.Key).ToList();
        if (rows.Count == 0) { RankingStatusText.Text = "Geen gekoppelde hitlijsttracks om te plannen."; return; }
        await PrepareHookCacheForListAsync(_activeRankedList, CancellationToken.None, $"{_activeRankedList.EditionLabel}");
        var hours = BuildHoursForDate(date);
        await PrepareHookCacheForHoursAsync(hours, CancellationToken.None, $"Dagtemplates {date:dd/MM/yyyy}");
        foreach (var hour in hours) PlanHour(hour, false);
        var targetHours = hours.Where(x => x.HourStart.Hour >= startHour && x.HourStart.Hour < endHour).ToList();
        if (targetHours.Count == 0) return;
        var chunks = rows.Select((row, index) => new { row, index }).GroupBy(x => x.index * targetHours.Count / Math.Max(1, rows.Count)).ToList();
        for (var i = 0; i < targetHours.Count; i++)
        {
            var hour = targetHours[i];
            // Een lijsttrack, zijn nummerjingle en een eventueel hookoverzicht zijn één logische groep.
            // Verwijder oude lijstgroepen eerst, zodat opnieuw plannen nooit losse/achterlopende nummerjingles laat staan.
            foreach (var item in hour.Items.Where(x => x.Type.Equals("Muziek", StringComparison.OrdinalIgnoreCase)
                                                       || x.IsListItem
                                                       || x.PlanningContext.Equals("ListNumberJingle", StringComparison.OrdinalIgnoreCase)
                                                       || IsHookOverviewItem(x)).ToList())
                hour.Items.Remove(item);
            var assigned = chunks.FirstOrDefault(x => x.Key == i)?.Select(x => x.row).ToList() ?? new List<RankedListEntry>();
            foreach (var row in assigned)
                AppendRankedListPairToHour(hour, _activeRankedList, row);
            EnsureNumberJinglesImmediatelyBeforeListSongs(hour);
            SortHour(hour);
            await PrepareComingUpHooksForPlannedHoursAsync(new[] { hour }, CancellationToken.None, $"{_activeRankedList.EditionLabel} • {hour.HourText} • coming up");
            FinalizeComingUpHooksInHour171(hour);
        }
        // Ook uren buiten het eigenlijke hitlijstvenster kunnen een Coming up hook in hun
        // normale uurtemplate hebben. Werk na de lijstvervanging daarom alle resterende
        // placeholders van deze dag af. Reeds afgewerkte ComingUpHookClip-items worden genegeerd.
        await PrepareComingUpHooksForPlannedHoursAsync(hours, CancellationToken.None, $"Dag {date:dd/MM/yyyy} • coming up");
        foreach (var plannedHour in hours) FinalizeComingUpHooksInHour171(plannedHour);

        _periodPlans[date.Date] = hours.Select(CloneHour).ToList();
        PlanningDatePicker.SelectedDate = date.Date;
        BuildDay();
        RankingStatusText.Text = $"{rows.Count} posities van {_activeRankedList.Name} gepland op {date:dddd dd/MM/yyyy} van {startHour:00}:00 tot {endHour:00}:00, inclusief gevonden nummerjingles. Editie geldig {rangeStart:dd/MM/yyyy} t.e.m. {rangeEnd:dd/MM/yyyy}.";
    }

    void InsertNumberJingleForChart(HourBlock hour, int position)
    {
        if (_activeRankedList is null || string.IsNullOrWhiteSpace(_activeRankedList.NumberJingleFolder)) return;
        var start = hour.Items.OrderBy(x => x.Start).LastOrDefault(x => !IsHardClockAnchorItem(x)) is PlaylistItem last
            ? last.Start.AddSeconds(Math.Max(0, last.Duration.TotalSeconds - last.OverlapSeconds))
            : hour.HourStart;
        var item = BuildNumberJingleItem(_activeRankedList, position, start, hour.Station, out var message);
        if (item is null)
        {
            if (!string.IsNullOrWhiteSpace(message)) AppendPlanningLog($"Nummerjingle: {message}\n");
            return;
        }
        var ordered = hour.Items.OrderBy(x => x.Start).ToList();
        var boundaryIndex = ordered.FindIndex(x => x.Locked && x.Start >= hour.HourStart.AddMinutes(hour.BoundaryMinute));
        ordered.Insert(boundaryIndex >= 0 ? boundaryIndex : ordered.Count, item);
        ReflowManualHour(hour, ordered);
        AppendPlanningLog($"Nummerjingle: {message}\n");
    }

    async void AddRankingSelectionToHour_Click(object sender, RoutedEventArgs e)
    {
        var rows = RankingEntriesGrid.SelectedItems.Cast<RankedListEntry>().ToList();
        if (rows.Count == 0) { RankingStatusText.Text = "Selecteer één of meerdere regels in de lijst."; return; }
        if (_activeRankedList is not null)
            await PrepareHookCacheForListAsync(_activeRankedList, CancellationToken.None, _activeRankedList.EditionLabel);
        AddRankingRowsToSelectedHour(rows);
    }

    async void AddRankingAllToHour_Click(object sender, RoutedEventArgs e)
    {
        if (_activeRankedList is not null)
            await PrepareHookCacheForListAsync(_activeRankedList, CancellationToken.None, _activeRankedList.EditionLabel);
        AddRankingRowsToSelectedHour(_rankingView.ToList());
    }

    void AddRankingRowsToSelectedHour(IEnumerable<RankedListEntry> rows)
    {
        if (HoursGrid.SelectedItem is not HourBlock hour) { RankingStatusText.Text = "Selecteer eerst een uur in Playlists."; return; }
        if (_activeRankedList is null) { RankingStatusText.Text = "Selecteer eerst een lijst."; return; }
        SaveHookOverviewSettingsFromUi();
        var added = 0;
        foreach (var row in rows.OrderBy(x => x.Order))
        {
            if (ResolveRankingEntrySong(row, true) is null) continue;
            AppendRankedListPairToHour(hour, _activeRankedList, row);
            added++;
        }
        EnsureNumberJinglesImmediatelyBeforeListSongs(hour);
        PlaylistGrid.ItemsSource = hour.Items;
        DjPlaylistGrid.ItemsSource = hour.Items;
        RankingStatusText.Text = $"{added} songs toegevoegd aan {hour.HourText}; nummerjingles staan direct vóór hun song.";
    }

    async void PlanRankingPeriod_Click(object sender, RoutedEventArgs e)
    {
        if (_activeRankedList is null) { RankingStatusText.Text = "Importeer of selecteer eerst een lijst."; return; }
        var list = _activeRankedList;
        var start = RankingPeriodStartPicker.SelectedDate ?? PlanningDate.Date;
        var end = RankingPeriodEndPicker.SelectedDate ?? start;
        if (end < start) (start, end) = (end, start);
        var startHour = int.TryParse(RankingStartHourEdit.Text, out var sh) ? Math.Clamp(sh, 0, 23) : 10;
        var endHour = int.TryParse(RankingEndHourEdit.Text, out var eh) ? Math.Clamp(eh, 1, 24) : 18;
        if (endHour <= startHour) endHour = Math.Min(24, startHour + 1);
        var perHour = int.TryParse(RankingItemsPerHourEdit.Text, out var ph) ? Math.Clamp(ph, 1, 40) : 13;
        var orderMode = (RankingPeriodOrderBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Huidige sortering";
        var planUnlinked = RankingPlanUnlinkedCheck?.IsChecked == true;
        var exclusiveListHours = RankingExclusiveHoursCheck?.IsChecked != false;
        var keepTothInExclusiveHours = exclusiveListHours && RankingKeepTothCheck?.IsChecked == true;
        var useAutoAdvertising = RankingAutoAdvertisingCheck?.IsChecked == true;
        var advertisingMinutes = useAutoAdvertising ? ParseRankingAdvertisingMinutes(RankingAdvertisingMinutesEdit?.Text) : new List<int>();
        if (useAutoAdvertising && advertisingMinutes.Count == 0)
        {
            RankingStatusText.Text = "Automatische reclame staat aan, maar er zijn geen geldige minuten ingevuld. Gebruik bijvoorbeeld 20,30,40.";
            return;
        }

        IEnumerable<RankedListEntry> source = orderMode switch
        {
            "Countdown (hoog→laag)" => list.Entries.OrderByDescending(x => x.Key),
            "Lijstnummer oplopend" => list.Entries.OrderBy(x => x.Key),
            _ => _rankingView.Count > 0 ? _rankingView.AsEnumerable() : list.Entries.OrderBy(x => x.Order)
        };

        var queueRows = source
            .Where(x => x.Key > 0)
            .Where(x => planUnlinked || ResolveRankingEntrySong(x, true) is not null)
            .ToList();
        var queue = new Queue<RankedListEntry>(queueRows);
        if (queue.Count == 0)
        {
            RankingStatusText.Text = planUnlinked
                ? "De geselecteerde lijst bevat geen planbare posities."
                : "Er zijn nog geen gekoppelde songs om te plannen. Zet 'ook niet gekoppelde posities plannen' aan om alvast placeholders te maken.";
            return;
        }

        await PrepareHookCacheForListAsync(list, CancellationToken.None, $"{list.EditionLabel}");

        if (exclusiveListHours)
        {
            var existingSelectedHours = _periodPlans
                .Where(day => day.Key.Date >= start.Date && day.Key.Date <= end.Date)
                .SelectMany(day => day.Value)
                .Where(hour => StationNamesEqual(hour.Station, CurrentStation)
                               && hour.HourStart.Hour >= startHour && hour.HourStart.Hour < endHour)
                .Count(hour => hour.Items.Any(item => !IsDirectListSongItem(item)
                                                      && !IsDirectListNumberJingleItem(item)
                                                      && !IsDirectListAutoAdvertisingItem(item)
                                                      && !IsHookOverviewItem(item)));
            if (existingSelectedHours > 0)
            {
                var answer = MessageBox.Show(
                    $"{existingSelectedHours} geselecteerde lijsturen bevatten al normale planning.\n\n" +
                    "Exclusieve lijstmodus verwijdert in ALLEEN deze uren de normale muziek, Tune of the Week, gewone jingleplanning en uurtemplate-items. " +
                    (keepTothInExclusiveHours ? "Geldige TOTH/uur-ID-profielen worden opnieuw toegevoegd. " : "Ook TOTH wordt niet toegevoegd. ") +
                    "Uren buiten de gekozen lijsturen blijven onaangeraakt.\n\nDoorgaan?",
                    "Exclusieve lijsturen vervangen",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);
                if (answer != MessageBoxResult.Yes) return;
            }
        }

        var planned = 0;
        var placeholders = 0;
        for (var date = start.Date; date <= end.Date && queue.Count > 0; date = date.AddDays(1))
        {
            // De directe lijstplanner heeft geen vooraf gemaakte dagplaylist nodig. We bouwen alleen
            // de 24 uurcontainers en nemen bestaande items over zodat uren BUITEN het lijstvenster
            // exact blijven zoals ze waren. De gekozen lijsturen worden hieronder afzonderlijk behandeld.
            var hours = BuildHoursForDate(date);
            if (!exclusiveListHours)
                await PrepareHookCacheForHoursAsync(hours, CancellationToken.None, $"Dagtemplates {date:dd/MM/yyyy}");
            if (_periodPlans.TryGetValue(date.Date, out var cachedHours))
            {
                foreach (var fresh in hours)
                {
                    var cached = cachedHours.FirstOrDefault(old => StationNamesEqual(old.Station, fresh.Station)
                                                                  && old.HourStart.Hour == fresh.HourStart.Hour);
                    if (cached is null) continue;
                    foreach (var item in cached.Items) fresh.Items.Add(Clone(item));
                }
            }

            foreach (var hour in hours.Where(x => x.HourStart.Hour >= startHour && x.HourStart.Hour < endHour))
            {
                var assigned = new List<RankedListEntry>();
                while (queue.Count > 0 && assigned.Count < perHour)
                    assigned.Add(queue.Dequeue());

                if (exclusiveListHours)
                {
                    // Top 500/1000 e.d. worden rechtstreeks opgebouwd: geen PlanHour(), dus ook
                    // geen normale uurtemplate, muziekblokken, Tune of the Week of gewone jingleplanning.
                    hour.Items.Clear();
                    if (keepTothInExclusiveHours)
                    {
                        var tothCursor = hour.HourStart;
                        ExecuteTothProfiles(hour, ref tothCursor);
                    }
                }
                else if (hour.Items.Count == 0)
                {
                    // Compatibiliteitsmodus: wie exclusieve lijsturen uitschakelt krijgt het oude
                    // gedrag waarbij een lege uurplaylist eerst normaal wordt opgebouwd.
                    PlanHour(hour, false);
                }

                RebuildDirectRankingHour(hour, assigned, list, advertisingMinutes, exclusiveListHours, keepTothInExclusiveHours);
                await PrepareComingUpHooksForPlannedHoursAsync(new[] { hour }, CancellationToken.None, $"{list.EditionLabel} • {hour.HourText} • coming up");
                FinalizeComingUpHooksInHour171(hour);
                planned += assigned.Count;
                placeholders += assigned.Count(x => ResolveRankingEntrySong(x, true) is null);
                if (queue.Count == 0) break;
            }
            _periodPlans[date.Date] = hours.Select(CloneHour).ToList();
        }

        var adText = useAutoAdvertising
            ? $" • automatische reclame rond {string.Join(", ", advertisingMinutes.Select(x => $":{x:00}"))} (B1-B{advertisingMinutes.Count} per uur)"
            : "";
        var modeText = exclusiveListHours
            ? $" • EXCLUSIEVE lijsturen: normale templates/Tune of the Week/gewone jingleplanning uit{(keepTothInExclusiveHours ? "; TOTH behouden" : "; ook TOTH uit")}"
            : " • gemengde lijstmodus";
        RankingStatusText.Text = $"{planned} lijstposities gepland van {start:dd/MM/yyyy} t.e.m. {end:dd/MM/yyyy}. Tijdelijke placeholders: {placeholders}. Nog niet gepland: {queue.Count}.{adText}{modeText}. Koppel ontbrekende songs later en klik daarna op 'Ververs geplande lijst'.";
        var firstPlannedListDay = _periodPlans.Keys.Where(x => x.Date >= start.Date && x.Date <= end.Date).OrderBy(x => x).FirstOrDefault();
        if (firstPlannedListDay != default)
        {
            PlanningDatePicker.SelectedDate = firstPlannedListDay;
            BuildDay();
        }
    }

    static List<int> ParseRankingAdvertisingMinutes(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return new List<int>();
        return Regex.Split(text, @"[^0-9]+")
            .Where(x => !string.IsNullOrWhiteSpace(x) && int.TryParse(x, out _))
            .Select(int.Parse)
            .Where(x => x >= 0 && x <= 59)
            .Distinct()
            .OrderBy(x => x)
            .ToList();
    }

    static bool IsDirectListSongItem(PlaylistItem item)
        => item.PlanningContext.Equals("DirectListSong", StringComparison.OrdinalIgnoreCase)
           || item.Source.Equals("Lijstplanner – placeholder", StringComparison.OrdinalIgnoreCase)
           || item.Source.Equals("Lijstplanner – gekoppelde song", StringComparison.OrdinalIgnoreCase);

    static bool IsDirectListNumberJingleItem(PlaylistItem item)
        => item.PlanningContext.Equals("ListNumberJingle", StringComparison.OrdinalIgnoreCase)
           && item.Notes.Contains("DirectListPlan=true", StringComparison.OrdinalIgnoreCase);

    static bool IsDirectListAutoAdvertisingItem(PlaylistItem item)
        => item.Type.Equals("Advertising", StringComparison.OrdinalIgnoreCase)
           && item.Notes.Contains("DirectListAutoAdvertising=true", StringComparison.OrdinalIgnoreCase);

    static double RankingEffectiveSeconds(PlaylistItem item)
        => Math.Max(0, item.Duration.TotalSeconds - item.OverlapSeconds);

    PlaylistItem BuildDirectRankingSongItem(HourBlock hour, RankedList list, RankedListEntry row, DateTime start, bool exclusiveListHour, bool keepToth)
    {
        var song = ResolveRankingEntrySong(row, true);
        var family = list.IsWeeklyChart ? list.ChartName : list.Name;
        var linkNote = $"RankedListId={list.Id}; DirectListPlan=true; ListKey={row.Key}; DirectListExclusive={exclusiveListHour.ToString().ToLowerInvariant()}; DirectListKeepToth={keepToth.ToString().ToLowerInvariant()}";
        if (song is null)
        {
            var display = string.Join(" – ", new[] { row.Artist, row.Title }.Where(x => !string.IsNullOrWhiteSpace(x)));
            return new PlaylistItem
            {
                Start = start,
                Type = "Lijstpositie",
                Artist = row.Artist,
                Title = string.IsNullOrWhiteSpace(display) ? $"{family} #{row.Key} – nog niet gekoppeld" : $"{display}  [nog niet gekoppeld]",
                Category = "Lijst – nog niet gekoppeld",
                Station = hour.Station,
                Source = "Lijstplanner – placeholder",
                Duration = TimeSpan.FromMinutes(3.5),
                Locked = false,
                IsListItem = true,
                ListName = family,
                ListKey = row.Key,
                ListOrder = row.Order,
                PlanningContext = "DirectListSong",
                Notes = $"{linkNote}; EstimatedDuration=03:30. Koppel de song later in LIJSTEN en gebruik 'Ververs geplande lijst'."
            };
        }

        return new PlaylistItem
        {
            SongId = song.Id,
            Start = start,
            Type = "Muziek",
            Artist = song.Artist,
            Title = song.Title,
            FileName = ResolveSongAudioPath(song),
            Category = song.Category,
            Station = hour.Station,
            Source = "Lijstplanner – gekoppelde song",
            Duration = song.Duration,
            Locked = false,
            IsListItem = true,
            ListName = family,
            ListKey = row.Key,
            ListOrder = row.Order,
            PlanningContext = "DirectListSong",
            Notes = string.IsNullOrWhiteSpace(row.Notes) ? linkNote : $"{row.Notes} • {linkNote}"
        };
    }

    PlaylistItem BuildDirectListAdvertisingItem(HourBlock hour, int blockNumber, int targetMinute, DateTime start, RankedList list, bool exclusiveListHour, bool keepToth)
    {
        return new PlaylistItem
        {
            Start = start,
            Type = "Advertising",
            Title = $"Advertising blok {blockNumber}",
            Category = "Advertising",
            Station = hour.Station,
            Source = "Lijstplanner – automatische Advertising placeholder",
            Duration = TimeSpan.Zero,
            Locked = true,
            TemplateAdvertisingBlockNumber = blockNumber,
            Notes = $"AdvertisingBlock={blockNumber} • DirectListAutoAdvertising=true • TargetMinute={targetMinute} • RankedListId={list.Id} • DirectListExclusive={exclusiveListHour.ToString().ToLowerInvariant()} • DirectListKeepToth={keepToth.ToString().ToLowerInvariant()}"
        };
    }

    void RebuildDirectRankingHour(HourBlock hour, IReadOnlyList<RankedListEntry> rows, RankedList list, IReadOnlyList<int> advertisingMinutes, bool exclusiveListHour = false, bool keepToth = false)
    {
        var useAutoAdvertising = advertisingMinutes.Count > 0;

        // In exclusieve lijstmodus is dit uur eigendom van de lijstplanner. We laten bewust geen
        // normale muziek, Tune of the Week, gewone jingles of andere template-items terugkomen.
        // Alleen TOTH mag optioneel als hard uuranker blijven bestaan.
        var preserved = exclusiveListHour
            ? hour.Items
                .Where(x => keepToth && x.Type.Equals("TOTH", StringComparison.OrdinalIgnoreCase))
                .Where(x => !IsDirectListSongItem(x) && !IsDirectListNumberJingleItem(x) && !IsDirectListAutoAdvertisingItem(x) && !IsHookOverviewItem(x))
                .OrderBy(x => x.Start)
                .ToList()
            : hour.Items
                .Where(x => !x.Type.Equals("Muziek", StringComparison.OrdinalIgnoreCase) || x.Locked)
                .Where(x => !IsDirectListSongItem(x) && !IsDirectListNumberJingleItem(x) && !IsDirectListAutoAdvertisingItem(x) && !IsHookOverviewItem(x))
                .Where(x => !(useAutoAdvertising && x.Type.Equals("Advertising", StringComparison.OrdinalIgnoreCase)))
                .OrderBy(x => x.Start)
                .ToList();

        hour.Items.Clear();
        var fixedIndex = 0;
        var adIndex = 0;
        var cursor = hour.HourStart;
        var targets = advertisingMinutes.Select(x => hour.HourStart.AddMinutes(x)).OrderBy(x => x).ToList();

        void AddFixed(PlaylistItem item)
        {
            if (!item.Locked && item.Start < cursor) item.Start = cursor;
            hour.Items.Add(item);
            cursor = item.Start.AddSeconds(RankingEffectiveSeconds(item));
        }

        void FlushFixedDue()
        {
            while (fixedIndex < preserved.Count && preserved[fixedIndex].Start <= cursor)
                AddFixed(preserved[fixedIndex++]);
        }

        void InsertAutoAdNow()
        {
            if (adIndex >= targets.Count) return;
            var targetMinute = advertisingMinutes[adIndex];
            var ad = BuildDirectListAdvertisingItem(hour, adIndex + 1, targetMinute, cursor, list, exclusiveListHour, keepToth);
            hour.Items.Add(ad);
            adIndex++;
        }

        foreach (var row in rows)
        {
            var placed = false;
            while (!placed)
            {
                FlushFixedDue();

                while (adIndex < targets.Count && targets[adIndex] <= cursor)
                    InsertAutoAdNow();

                // Hookoverzicht + nummerjingle + lijsttrack vormen één ondeelbare lijstgroep.
                // Daardoor kan reclame of een ander vast item nooit midden in een #20..#11 hookrecap
                // of tussen "Nummer 10" en song #10 terechtkomen.
                var hookOverview = list.HookOverviewEnabled && ParseHookTriggerPositions(list.HookOverviewTriggerPositionsCsv).Contains(row.Key)
                    ? BuildHookOverviewItems(list, row.Key, cursor, hour.Station)
                    : new List<PlaylistItem>();

                var jingle = string.IsNullOrWhiteSpace(list.NumberJingleFolder)
                    ? null
                    : BuildNumberJingleItem(list, row.Key, cursor, hour.Station, out _);
                if (jingle is not null)
                {
                    jingle.Notes = string.IsNullOrWhiteSpace(jingle.Notes)
                        ? $"DirectListPlan=true • RankedListId={list.Id} • DirectListExclusive={exclusiveListHour.ToString().ToLowerInvariant()} • DirectListKeepToth={keepToth.ToString().ToLowerInvariant()}"
                        : $"{jingle.Notes} • DirectListPlan=true • RankedListId={list.Id} • DirectListExclusive={exclusiveListHour.ToString().ToLowerInvariant()} • DirectListKeepToth={keepToth.ToString().ToLowerInvariant()}";
                }
                var songItem = BuildDirectRankingSongItem(hour, list, row, cursor, exclusiveListHour, keepToth);
                var pairSeconds = hookOverview.Sum(RankingEffectiveSeconds) + (jingle is null ? 0 : RankingEffectiveSeconds(jingle)) + RankingEffectiveSeconds(songItem);
                var pairEnd = cursor.AddSeconds(pairSeconds);
                var nextFixed = fixedIndex < preserved.Count ? preserved[fixedIndex].Start : DateTime.MaxValue;

                // Een echt vast item (TOTH, Regional, News, NEXT HOUR...) mag nooit door een lijsttrack
                // worden overschreden. Als het te dichtbij staat, komt eerst dat vaste item.
                if (nextFixed < pairEnd)
                {
                    if (cursor < nextFixed) cursor = nextFixed;
                    AddFixed(preserved[fixedIndex++]);
                    continue;
                }

                // Reclame is een soft target: plaats ze op de dichtstbijzijnde veilige songgrens
                // in plaats van een track af te breken of stilte tot exact :20/:30/:40 te maken.
                var putAdAfterPair = false;
                if (adIndex < targets.Count && targets[adIndex] < nextFixed && targets[adIndex] < pairEnd)
                {
                    var beforeDistance = Math.Abs((targets[adIndex] - cursor).TotalSeconds);
                    var afterDistance = Math.Abs((pairEnd - targets[adIndex]).TotalSeconds);
                    if (beforeDistance <= afterDistance)
                    {
                        InsertAutoAdNow();
                        continue;
                    }
                    putAdAfterPair = true;
                }

                foreach (var hookItem in hookOverview)
                {
                    hookItem.Start = cursor;
                    hour.Items.Add(hookItem);
                    cursor = cursor.AddSeconds(RankingEffectiveSeconds(hookItem));
                }
                if (jingle is not null)
                {
                    jingle.Start = cursor;
                    hour.Items.Add(jingle);
                    cursor = cursor.AddSeconds(RankingEffectiveSeconds(jingle));
                }
                songItem.Start = cursor;
                hour.Items.Add(songItem);
                cursor = cursor.AddSeconds(RankingEffectiveSeconds(songItem));
                placed = true;

                if (putAdAfterPair) InsertAutoAdNow();
            }
        }

        // Overblijvende vaste items blijven behouden. Auto-advertising zonder nog een lijsttrack
        // eromheen wordt niet geforceerd toegevoegd; zo ontstaat nooit een leeg reclameanker aan
        // het einde van een te korte lijst.
        while (fixedIndex < preserved.Count)
        {
            if (preserved[fixedIndex].Start > cursor) cursor = preserved[fixedIndex].Start;
            AddFixed(preserved[fixedIndex++]);
        }

        SortHour(hour);
    }

    static Guid? ReadRankedListIdFromNotes(string? notes)
    {
        var match = Regex.Match(notes ?? "", @"RankedListId=([0-9a-fA-F-]{36})", RegexOptions.IgnoreCase);
        return match.Success && Guid.TryParse(match.Groups[1].Value, out var id) ? id : null;
    }

    static bool ReadDirectListBoolean(string? notes, string key, bool fallback = false)
    {
        var match = Regex.Match(notes ?? "", $@"(?:^|[;•\s]){Regex.Escape(key)}=(true|false)(?:$|[;•\s])", RegexOptions.IgnoreCase);
        return match.Success ? match.Groups[1].Value.Equals("true", StringComparison.OrdinalIgnoreCase) : fallback;
    }

    static List<int> ReadDirectListAdvertisingMinutes(HourBlock hour)
    {
        return hour.Items
            .Where(IsDirectListAutoAdvertisingItem)
            .Select(x => Regex.Match(x.Notes ?? "", @"TargetMinute=(\d{1,2})", RegexOptions.IgnoreCase))
            .Where(x => x.Success && int.TryParse(x.Groups[1].Value, out _))
            .Select(x => int.Parse(x.Groups[1].Value))
            .Where(x => x >= 0 && x <= 59)
            .Distinct()
            .OrderBy(x => x)
            .ToList();
    }

    async void RefreshRankingPlannedPeriod_Click(object sender, RoutedEventArgs e)
    {
        if (_activeRankedList is null) { RankingStatusText.Text = "Selecteer eerst de lijst die je wilt verversen."; return; }
        var list = _activeRankedList;
        var start = RankingPeriodStartPicker.SelectedDate ?? _periodPlans.Keys.OrderBy(x => x).FirstOrDefault();
        var end = RankingPeriodEndPicker.SelectedDate ?? _periodPlans.Keys.OrderByDescending(x => x).FirstOrDefault();
        if (start == default || end == default || _periodPlans.Count == 0)
        {
            RankingStatusText.Text = "Er is nog geen geplande lijstperiode om te verversen.";
            return;
        }
        if (end < start) (start, end) = (end, start);

        await PrepareHookCacheForListAsync(list, CancellationToken.None, $"{list.EditionLabel}");

        var refreshedHours = 0;
        var linkedNow = 0;
        var stillMissing = 0;
        foreach (var date in _periodPlans.Keys.Where(x => x.Date >= start.Date && x.Date <= end.Date).OrderBy(x => x).ToList())
        {
            var hours = _periodPlans[date];
            foreach (var hour in hours)
            {
                var directSongs = hour.Items
                    .Where(IsDirectListSongItem)
                    .Where(x => ReadRankedListIdFromNotes(x.Notes) == list.Id)
                    .OrderBy(x => x.Start)
                    .ToList();
                if (directSongs.Count == 0) continue;

                var rows = directSongs
                    .Where(x => x.ListKey.HasValue)
                    .Select(x => list.Entries.FirstOrDefault(r => r.Key == x.ListKey!.Value))
                    .Where(x => x is not null)
                    .Cast<RankedListEntry>()
                    .ToList();
                if (rows.Count == 0) continue;

                var minutes = ReadDirectListAdvertisingMinutes(hour);
                var exclusiveListHour = directSongs.Any(x => ReadDirectListBoolean(x.Notes, "DirectListExclusive"));
                var keepToth = exclusiveListHour && directSongs.Any(x => ReadDirectListBoolean(x.Notes, "DirectListKeepToth"));
                if (exclusiveListHour && keepToth && !hour.Items.Any(x => x.Type.Equals("TOTH", StringComparison.OrdinalIgnoreCase)))
                {
                    var tothCursor = hour.HourStart;
                    ExecuteTothProfiles(hour, ref tothCursor);
                }
                RebuildDirectRankingHour(hour, rows, list, minutes, exclusiveListHour, keepToth);
                refreshedHours++;
                linkedNow += rows.Count(x => ResolveRankingEntrySong(x, true) is not null);
                stillMissing += rows.Count(x => ResolveRankingEntrySong(x, true) is null);
            }
        }

        if (_periodPlans.ContainsKey(PlanningDate.Date)) BuildDay();
        RankingStatusText.Text = $"Geplande lijst ververst: {refreshedHours} uur. Gekoppelde posities in die uren: {linkedNow}; nog niet gekoppeld: {stillMissing}. Exclusieve lijsturen blijven exclusief: Tune of the Week en gewone template/jingleplanning worden niet teruggezet. Reclameblokken zijn opnieuw op een veilige songgrens rond hun doelminuut gelegd.";
    }

    void OpenFirstRankingDay_Click(object sender, RoutedEventArgs e)
    {
        if (_periodPlans.Count == 0) return;
        var requestedStart = RankingPeriodStartPicker?.SelectedDate?.Date;
        var requestedEnd = RankingPeriodEndPicker?.SelectedDate?.Date;
        var candidates = _periodPlans.Keys.AsEnumerable();
        if (requestedStart.HasValue) candidates = candidates.Where(x => x.Date >= requestedStart.Value);
        if (requestedEnd.HasValue) candidates = candidates.Where(x => x.Date <= requestedEnd.Value);
        var first = candidates.OrderBy(x => x).FirstOrDefault();
        if (first == default) first = _periodPlans.Keys.OrderBy(x => x).First();
        PlanningDatePicker.SelectedDate = first;
        BuildDay();
    }

    void DjHourBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DjHourBox.SelectedItem is not HourBlock hour) return;
        DjPlaylistGrid.ItemsSource = hour.Items;
        HoursGrid.SelectedItem = hour;
    }

    void PlaylistGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (PlaylistGrid.SelectedItem is PlaylistItem item)
        {
            _djSelectedItem = item;
            DjPlaylistGrid.SelectedItem = item;
            LoadDjTextEditor(item);
            UpdatePlaylistSelectionAnalysis(item);
        }
    }

    void DjPlaylistGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DjPlaylistGrid.SelectedItem is PlaylistItem item)
        {
            _djSelectedItem = item;
            PlaylistGrid.SelectedItem = item;
            LoadDjTextEditor(item);
        }
    }

    void LoadDjTextEditor(PlaylistItem item)
    {
        DjSelectedItemText.Text = $"{item.StartText} • {item.Artist} – {item.Title}";
        DjPresenterTextEdit.Text = item.PresenterText;
        DjIntroTextEdit.Text = item.IntroText;
        DjOutroTextEdit.Text = item.OutroText;
        DjNotesEdit.Text = item.DjNotes;
    }

    void DjSongSearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (DjSongResults is null) return;
        _djSongResults.Clear();
        var q = DjSongSearchBox.Text.Trim();
        if (q.Length < 2) return;
        IEnumerable<Song> rows;
        if (q.StartsWith("#") && int.TryParse(q[1..], out var key))
        {
            rows = _rankedLists.SelectMany(x => x.Entries)
                .Where(x => x.Key == key)
                .Select(x => ResolveRankingEntrySong(x, true))
                .Where(x => x is not null)
                .Cast<Song>()
                .Distinct();
        }
        else
        {
            rows = _songs.Where(x => x.Artist.Contains(q, StringComparison.OrdinalIgnoreCase) || x.Title.Contains(q, StringComparison.OrdinalIgnoreCase) || x.AllFolders.Contains(q, StringComparison.OrdinalIgnoreCase) || x.Id.ToString() == q);
        }
        foreach (var song in rows.Take(250)) _djSongResults.Add(song);
    }

    void DjClearSearch_Click(object sender, RoutedEventArgs e) { DjSongSearchBox.Clear(); _djSongResults.Clear(); }
    void DjSongResults_MouseDoubleClick(object sender, MouseButtonEventArgs e) => AddDjSong(false, false);
    void DjAddBefore_Click(object sender, RoutedEventArgs e) => AddDjSong(true, false);
    void DjAddAfter_Click(object sender, RoutedEventArgs e) => AddDjSong(false, false);
    void DjAddAtEnd_Click(object sender, RoutedEventArgs e) => AddDjSong(false, true);

    void AddDjSong(bool before, bool atEnd)
    {
        if (DjHourBox.SelectedItem is not HourBlock hour || DjSongResults.SelectedItem is not Song song) return;
        InsertSongInHour(hour, song, null, atEnd ? null : _djSelectedItem, before);
        DjPlaylistGrid.ItemsSource = hour.Items;
        PlaylistGrid.ItemsSource = hour.Items;
        DjPlaylistGrid.SelectedItem = hour.Items.FirstOrDefault(x => x.SongId == song.Id && x.Start >= hour.HourStart);
    }

    void InsertSongInHour(HourBlock hour, Song song, RankedListEntry? listEntry, PlaylistItem? anchor, bool before)
    {
        var item = new PlaylistItem
        {
            SongId = song.Id, Type = "Muziek", Artist = song.Artist, Title = song.Title,
            FileName = ResolveSongAudioPath(song),
            Category = song.Category, Station = hour.Station, Source = listEntry is null ? "DJ Studio" : "Excel-lijst",
            Duration = song.Duration, Locked = false, IsListItem = listEntry is not null,
            ListName = listEntry is null ? "" : (_activeRankedList?.IsWeeklyChart == true ? _activeRankedList.ChartName : _activeRankedList?.Name ?? ""),
            ListKey = listEntry?.Key, ListOrder = listEntry?.Order,
            PlanningContext = listEntry is null ? "" : "ListPosition",
            Notes = listEntry?.Notes ?? ""
        };
        var ordered = hour.Items.OrderBy(x => x.Start).ToList();
        var boundaryIndex = ordered.FindIndex(x => x.Locked && x.Start >= hour.HourStart.AddMinutes(hour.BoundaryMinute));
        var index = anchor is null ? (boundaryIndex >= 0 ? boundaryIndex : ordered.Count) : Math.Max(0, ordered.IndexOf(anchor) + (before ? 0 : 1));
        ordered.Insert(index, item);
        ReflowManualHour(hour, ordered);
    }

    static void ReflowManualHour(HourBlock hour, List<PlaylistItem> ordered)
    {
        var cursor = hour.HourStart;
        foreach (var item in ordered)
        {
            if (item.Locked && item.Start > cursor) cursor = item.Start;
            else if (!item.Locked) item.Start = cursor;
            var effective = Math.Max(0, item.Duration.TotalSeconds - item.OverlapSeconds);
            cursor = item.Start.AddSeconds(effective);
        }
        hour.Items.Clear();
        foreach (var item in ordered.OrderBy(x => x.Start)) hour.Items.Add(item);
    }

    void DjRemovePlaylistItem_Click(object sender, RoutedEventArgs e)
    {
        if (DjHourBox.SelectedItem is not HourBlock hour || DjPlaylistGrid.SelectedItem is not PlaylistItem item || item.Locked) return;
        hour.Items.Remove(item); _djSelectedItem = null;
    }

    void DjSaveText_Click(object sender, RoutedEventArgs e)
    {
        if (_djSelectedItem is null) return;
        _djSelectedItem.PresenterText = DjPresenterTextEdit.Text;
        _djSelectedItem.IntroText = DjIntroTextEdit.Text;
        _djSelectedItem.OutroText = DjOutroTextEdit.Text;
        _djSelectedItem.DjNotes = DjNotesEdit.Text;
        DjSelectedItemText.Text = $"Opgeslagen • {_djSelectedItem.StartText} • {_djSelectedItem.Artist} – {_djSelectedItem.Title}";
        PlaylistGrid.Items.Refresh();
    }

    void DjCopyTextToNext_Click(object sender, RoutedEventArgs e)
    {
        if (_djSelectedItem is null || DjHourBox.SelectedItem is not HourBlock hour) return;
        var ordered = hour.Items.OrderBy(x => x.Start).ToList();
        var index = ordered.IndexOf(_djSelectedItem);
        if (index < 0 || index + 1 >= ordered.Count) return;
        ordered[index + 1].PresenterText = DjPresenterTextEdit.Text;
        ordered[index + 1].DjNotes = DjNotesEdit.Text;
        DjPlaylistGrid.SelectedItem = ordered[index + 1];
    }

    void DjExportScript_Click(object sender, RoutedEventArgs e)
    {
        if (DjHourBox.SelectedItem is not HourBlock hour) return;
        var dlg = new WpfSaveFileDialog { Filter = "Draaiboek (*.txt)|*.txt", FileName = $"Draaiboek_{hour.HourStart:yyyyMMdd_HH}.txt" };
        if (dlg.ShowDialog() != true) return;
        var lines = new List<string> { $"DRAAIBOEK • {hour.Station} • {hour.HourStart:dd/MM/yyyy HH:mm}", new string('=', 70), "" };
        foreach (var item in hour.Items.OrderBy(x => x.Start))
        {
            lines.Add($"{item.StartText}  {item.Type,-12} {item.ListKeyText,-6} {item.Artist} – {item.Title}");
            if (!string.IsNullOrWhiteSpace(item.PresenterText)) lines.Add("  TEKST: " + item.PresenterText.Replace("\r\n", "\n  "));
            if (!string.IsNullOrWhiteSpace(item.IntroText)) lines.Add("  INTRO: " + item.IntroText.Replace("\r\n", "\n  "));
            if (!string.IsNullOrWhiteSpace(item.OutroText)) lines.Add("  OUTRO: " + item.OutroText.Replace("\r\n", "\n  "));
            if (!string.IsNullOrWhiteSpace(item.DjNotes)) lines.Add("  NOTITIE: " + item.DjNotes.Replace("\r\n", "\n  "));
            lines.Add("");
        }
        File.WriteAllLines(dlg.FileName, lines);
        StatusText.Text = "Draaiboek geëxporteerd: " + dlg.FileName;
    }

    void LoadUsersAndPermissions()
    {
        _users.Clear();
        if (RemoteClientService1505.IsRemoteSession && (_currentUser.IsAdministrator || _currentUser.Permissions.Contains("GEBRUIKERS", StringComparer.OrdinalIgnoreCase)))
        {
            try
            {
                var serverUsers = RemoteClientService1505.GetServerUsersAsync().GetAwaiter().GetResult();
                if (_currentUser.IsAdministrator
                    && serverUsers.Count == 1
                    && serverUsers[0].UserName.Equals("admin", StringComparison.OrdinalIgnoreCase))
                {
                    var localUsers = _userStore.Load()
                        .Where(x => !x.UserName.Equals("admin", StringComparison.OrdinalIgnoreCase))
                        .ToList();
                    if (localUsers.Count > 0)
                    {
                        var migrated = RemoteClientService1505.ImportHashedUsersAsync(localUsers).GetAwaiter().GetResult();
                        if (migrated.Imported > 0)
                            StatusText.Text = $"{migrated.Imported} bestaande Rotation One-gebruiker(s) automatisch naar de centrale server gemigreerd.";
                        serverUsers = RemoteClientService1505.GetServerUsersAsync().GetAwaiter().GetResult();
                    }
                }
                foreach (var user in serverUsers) _users.Add(user);
            }
            catch
            {
                _users.Add(_currentUser);
            }
        }
        else
        {
            foreach (var user in _userStore.Load()) _users.Add(user);
        }
        UsersGrid.ItemsSource = _users;
        CurrentUserText.Text = $"Aangemeld als {_currentUser.DisplayName} ({_currentUser.UserName})" + (RemoteClientService1505.IsRemoteSession ? $" • server {RemoteClientService1505.ServerAddress}" : " • lokaal");
        foreach (var item in MainTabs.Items.OfType<TabItem>())
        {
            var area = (item.Header?.ToString() ?? "").Trim();
            if (area.Equals("FOUTEN & FEEDBACK", StringComparison.OrdinalIgnoreCase))
            {
                item.Visibility = Visibility.Visible;
                continue;
            }
            if (area == "GEBRUIKERS") item.Visibility = _currentUser.IsAdministrator || _currentUser.Permissions.Contains("GEBRUIKERS", StringComparer.OrdinalIgnoreCase) ? Visibility.Visible : Visibility.Collapsed;
            else if (!_currentUser.IsAdministrator && !_currentUser.Permissions.Contains(area, StringComparer.OrdinalIgnoreCase)) item.Visibility = Visibility.Collapsed;
        }
        ApplyMainNavigationPermissions184();
        SyncMainNavigation184();
    }
    async void AddUser_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new UserEditorWindow { Owner = this }; if (dlg.ShowDialog() != true || dlg.Result is null) return;
        if (_users.Any(x => x.UserName.Equals(dlg.Result.UserName, StringComparison.OrdinalIgnoreCase))) { WpfMessageBox.Show("Deze gebruikersnaam bestaat al."); return; }
        if (RemoteClientService1505.IsRemoteSession)
        {
            try { await RemoteClientService1505.SaveServerUserAsync(dlg.Result, dlg.EnteredPassword); _users.Add(dlg.Result); UsersGrid.Items.Refresh(); StatusText.Text = "Servergebruiker toegevoegd."; }
            catch (Exception ex) { WpfMessageBox.Show(ex.Message, "Gebruiker", MessageBoxButton.OK, MessageBoxImage.Error); }
            return;
        }
        _users.Add(dlg.Result); _userStore.Save(_users); UsersGrid.Items.Refresh();
    }
    async void EditUser_Click(object sender, RoutedEventArgs e)
    {
        if (UsersGrid.SelectedItem is not UserAccount user) return;
        var dlg = new UserEditorWindow(user) { Owner = this }; if (dlg.ShowDialog() != true || dlg.Result is null) return;
        if (RemoteClientService1505.IsRemoteSession)
        {
            try { await RemoteClientService1505.SaveServerUserAsync(dlg.Result, dlg.EnteredPassword); UsersGrid.Items.Refresh(); StatusText.Text = "Servergebruiker bijgewerkt."; }
            catch (Exception ex) { WpfMessageBox.Show(ex.Message, "Gebruiker", MessageBoxButton.OK, MessageBoxImage.Error); }
            return;
        }
        _userStore.Save(_users); UsersGrid.Items.Refresh();
    }
    async void ChangeUserPassword_Click(object sender, RoutedEventArgs e)
    {
        if (UsersGrid.SelectedItem is not UserAccount user) return;
        var password = Microsoft.VisualBasic.Interaction.InputBox($"Nieuw wachtwoord voor {user.UserName}", "Wachtwoord wijzigen", "");
        if (string.IsNullOrWhiteSpace(password)) return;
        if (RemoteClientService1505.IsRemoteSession)
        {
            try { await RemoteClientService1505.SaveServerUserAsync(user, password); StatusText.Text = "Serverwachtwoord gewijzigd."; }
            catch (Exception ex) { WpfMessageBox.Show(ex.Message, "Wachtwoord", MessageBoxButton.OK, MessageBoxImage.Error); }
            return;
        }
        UserStore.SetPassword(user, password); _userStore.Save(_users); StatusText.Text = "Wachtwoord gewijzigd.";
    }
    async void DeleteUser_Click(object sender, RoutedEventArgs e)
    {
        if (UsersGrid.SelectedItem is not UserAccount user || user.UserName.Equals(_currentUser.UserName, StringComparison.OrdinalIgnoreCase)) return;
        if (WpfMessageBox.Show($"Gebruiker {user.UserName} verwijderen?", "Gebruiker", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        if (RemoteClientService1505.IsRemoteSession)
        {
            try { await RemoteClientService1505.DeleteServerUserAsync(user.UserName); _users.Remove(user); StatusText.Text = "Servergebruiker verwijderd."; }
            catch (Exception ex) { WpfMessageBox.Show(ex.Message, "Gebruiker", MessageBoxButton.OK, MessageBoxImage.Error); }
            return;
        }
        _users.Remove(user); _userStore.Save(_users);
    }
    void Logout_Click(object sender, RoutedEventArgs e)
    {
        if (RemoteClientService1505.IsRemoteSession)
        {
            _suppressRemoteRelease1505 = true;
            try { RemoteClientService1505.ReleaseAsync().GetAwaiter().GetResult(); } catch { }
        }
        var login = new LoginWindow();
        if (login.ShowDialog() != true || login.AuthenticatedUser is null)
        {
            _suppressRemoteRelease1505 = false;
            return;
        }
        var next = new MainWindow(login.AuthenticatedUser); Application.Current.MainWindow = next; next.Show(); Close();
    }

    async void LookupSpotify_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedSong is null) return;
        try
        {
            SpotifyInfoText.Text = "Spotify wordt doorzocht…"; _spotifyResults.Clear();
            var rows = await _spotifyService.SearchAsync(_settings.SpotifyClientId, _settings.SpotifyClientSecret, _selectedSong.Artist, _selectedSong.Title);
            foreach (var row in rows) _spotifyResults.Add(row);
            SpotifyInfoText.Text = rows.Count == 0 ? "Geen Spotify-resultaten gevonden." : $"{rows.Count} resultaten gevonden. Selecteer de juiste versie.";
            if (rows.Count > 0) SpotifyResultsBox.SelectedIndex = 0;
        }
        catch (Exception ex) { SpotifyInfoText.Text = ex.Message; }
    }
    void SpotifyResultsBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (SpotifyResultsBox.SelectedItem is SpotifyTrackInfo t) SpotifyInfoText.Text = $"{t.Display} • populariteit {t.Popularity} • {TimeSpan.FromMilliseconds(t.DurationMs).ToString(@"mm\:ss")}" + (string.IsNullOrWhiteSpace(t.Genres) ? "" : $" • {t.Genres}") + (string.IsNullOrWhiteSpace(t.Isrc) ? "" : $" • ISRC {t.Isrc}");
    }
    void ApplySpotifyResult_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedSong is null || SpotifyResultsBox.SelectedItem is not SpotifyTrackInfo t) return;
        ApplySpotifyInfo(_selectedSong, t);
        if (_selectedSong.Year <= 0 && t.ReleaseDate.Length >= 4 && int.TryParse(t.ReleaseDate[..4], out var year)) { _selectedSong.Year = year; YearEdit.Text = year.ToString(); }
        SpotifyInfoText.Text = $"Gekoppeld: {t.Display}";
    }
    static void ApplySpotifyInfo(Song song, SpotifyTrackInfo t)
    {
        song.SpotifyId=t.Id; song.SpotifyUrl=t.Url; song.SpotifyAlbum=t.Album; song.SpotifyReleaseDate=t.ReleaseDate; song.SpotifyPopularity=t.Popularity;
        song.SpotifyIsrc=t.Isrc; song.SpotifyExplicit=t.Explicit; song.SpotifyImageUrl=t.ImageUrl; song.SpotifyGenres=t.Genres; song.SpotifyTempo=t.Tempo; song.SpotifyEnergy=t.Energy; song.SpotifyLoudness=t.Loudness; song.SpotifyMusicalKey=t.MusicalKey; song.SpotifyCamelotKey=t.CamelotKey;
        if (song.Bpm <= 0 && t.Tempo.HasValue) song.Bpm = (int)Math.Round(t.Tempo.Value);
        if (string.IsNullOrWhiteSpace(song.Genre) && !string.IsNullOrWhiteSpace(t.Genres)) song.Genre = t.Genres;
    }
    async void LookupSelectedSongInfo_Click(object sender, RoutedEventArgs e)
    {
        var selected = GetSelectedDatabaseSongs();
        if (selected.Count == 0 && _selectedSong is not null) selected.Add(_selectedSong);
        if (selected.Count == 0) { SongIntelligenceStatusText.Text = "Selecteer eerst één of meerdere songs."; return; }
        var enabledSources = new List<string> { "MusicBrainz" };
        if (!string.IsNullOrWhiteSpace(_settings.LastFmApiKey)) enabledSources.Add("Last.fm");
        if (!string.IsNullOrWhiteSpace(_settings.DiscogsToken)) enabledSources.Add("Discogs");
        var answer = WpfMessageBox.Show($"Song Intelligence uitvoeren voor {selected.Count} song(s)?\n\nBronnen: {string.Join(", ", enabledSources)}.\nTaal, genre, jaar, populariteit en brondata worden waar mogelijk aangevuld. Een fout bij één provider blokkeert de andere providers niet.", "Song Intelligence", MessageBoxButton.OKCancel, MessageBoxImage.Question);
        if (answer != MessageBoxResult.OK) return;

        var done = 0; var musicBrainzApplied = 0; var lastFmApplied = 0; var discogsApplied = 0; var providerErrors = 0;
        var details = new List<string>();
        using var cts = new CancellationTokenSource();
        foreach (var song in selected)
        {
            SongIntelligenceStatusText.Text = $"Opzoeken {done + 1}/{selected.Count}: {song.Display}";
            if (IntelligenceLookupStatusText is not null) IntelligenceLookupStatusText.Text = SongIntelligenceStatusText.Text;
            MusicBrainzLookupResult? best = null;

            // Iedere bron heeft bewust zijn eigen try/catch. Zo kan bv. een Discogs JSON-afwijking
            // niet langer verhinderen dat MusicBrainz- of Last.fm-data wordt opgeslagen.
            try
            {
                var rows = await _musicBrainzService.SearchAsync(song.Artist, song.Title, _settings.MusicBrainzContact, cts.Token);
                best = rows.OrderByDescending(x => x.Score).FirstOrDefault();
                if (best is not null && best.Score >= 90)
                {
                    if (!string.IsNullOrWhiteSpace(best.Artist)) song.Artist = best.Artist;
                    if (!string.IsNullOrWhiteSpace(best.Title)) song.Title = best.Title;
                    if (song.Year <= 0 && best.FirstReleaseDate.Length >= 4 && int.TryParse(best.FirstReleaseDate[..4], out var year)) song.Year = year;
                    if (!string.IsNullOrWhiteSpace(best.Isrc)) song.Isrc = best.Isrc;
                    if (string.IsNullOrWhiteSpace(song.Genre) && !string.IsNullOrWhiteSpace(best.GenreTags)) song.Genre = best.GenreTags.Split(',')[0].Trim();
                    song.MusicBrainzId = best.RecordingId;
                    song.MusicBrainzLookupStatus = $"Match {best.Score}%";
                    musicBrainzApplied++;

                    if (string.IsNullOrWhiteSpace(song.Language) && !string.IsNullOrWhiteSpace(song.MusicBrainzId))
                    {
                        try
                        {
                            var language = await _musicBrainzService.GetLyricsLanguageAsync(song.MusicBrainzId, _settings.MusicBrainzContact, cts.Token);
                            if (!string.IsNullOrWhiteSpace(language)) { song.Language = language; song.LanguageSource = "MusicBrainz work"; }
                        }
                        catch (Exception langEx)
                        {
                            details.Add($"{song.Display} • MusicBrainz taal: {langEx.Message}");
                        }
                    }
                }
                else song.MusicBrainzLookupStatus = best is null ? "Geen match" : $"Zwakke match {best.Score}%";
            }
            catch (Exception ex)
            {
                providerErrors++; song.MusicBrainzLookupStatus = "Fout: " + ex.Message;
                details.Add($"{song.Display} • MusicBrainz: {ex.Message}");
            }

            if (!string.IsNullOrWhiteSpace(_settings.LastFmApiKey))
            {
                try
                {
                    var lastFm = await _lastFmService.GetTrackInfoAsync(song.Artist, song.Title, _settings.LastFmApiKey, cts.Token);
                    if (lastFm is not null)
                    {
                        song.LastFmUrl = lastFm.Url;
                        song.LastFmListeners = lastFm.Listeners;
                        song.LastFmPlayCount = lastFm.PlayCount;
                        song.LastFmTags = lastFm.Tags;
                        song.LastFmMatchStrategy = lastFm.MatchStrategy;
                        song.LastFmLookupStatus = string.IsNullOrWhiteSpace(lastFm.MatchStrategy) ? "Match" : "Match via " + lastFm.MatchStrategy;
                        if (string.IsNullOrWhiteSpace(song.Genre) && !string.IsNullOrWhiteSpace(lastFm.Tags)) song.Genre = lastFm.Tags.Split(',')[0].Trim();
                        if (string.IsNullOrWhiteSpace(song.MusicBrainzId)) song.MusicBrainzId = lastFm.MusicBrainzId;
                        if (string.IsNullOrWhiteSpace(song.Language) && !string.IsNullOrWhiteSpace(lastFm.LanguageHint)) { song.Language = lastFm.LanguageHint; song.LanguageSource = "Last.fm tag"; }
                        lastFmApplied++;
                    }
                    else song.LastFmLookupStatus = "Geen match";
                }
                catch (Exception ex)
                {
                    providerErrors++; song.LastFmLookupStatus = "Fout: " + ex.Message;
                    details.Add($"{song.Display} • Last.fm: {ex.Message}");
                }
            }
            else song.LastFmLookupStatus = "Uit: API-key ontbreekt";

            if (!string.IsNullOrWhiteSpace(_settings.DiscogsToken))
            {
                try
                {
                    var discogs = await _discogsService.SearchBestAsync(song.Artist, song.Title, _settings.DiscogsToken, _settings.MusicBrainzContact, cts.Token);
                    if (discogs is not null)
                    {
                        song.DiscogsReleaseId = discogs.Id;
                        song.DiscogsLabel = discogs.Label;
                        song.DiscogsCountry = discogs.Country;
                        song.DiscogsGenres = discogs.Genres;
                        song.DiscogsStyles = discogs.Styles;
                        song.DiscogsFormat = discogs.Format;
                        song.DiscogsLookupStatus = $"Release {discogs.Id}";
                        if (song.Year <= 0 && discogs.Year > 0) song.Year = discogs.Year;
                        if (string.IsNullOrWhiteSpace(song.Genre))
                        {
                            var genreSource = !string.IsNullOrWhiteSpace(discogs.Styles) ? discogs.Styles : discogs.Genres;
                            if (!string.IsNullOrWhiteSpace(genreSource)) song.Genre = genreSource.Split(',')[0].Trim();
                        }
                        discogsApplied++;
                    }
                    else song.DiscogsLookupStatus = "Geen match";
                }
                catch (Exception ex)
                {
                    providerErrors++; song.DiscogsLookupStatus = "Fout: " + ex.Message;
                    details.Add($"{song.Display} • Discogs: {ex.Message}");
                }
            }
            else song.DiscogsLookupStatus = "Uit: token ontbreekt";

            ApplyDerivedSongIntelligence(song);
            done++;
            if (done % 5 == 0) await Task.Delay(50);
        }

        DatabaseSongsGrid.Items.Refresh();
        if (_selectedSong is not null)
        {
            // UI na lookup verversen zonder de TextChanged-handlers de bronmetadata
            // per ongeluk als "Handmatig" te laten markeren of andere velden terug te schrijven.
            _loadingSong = true;
            try
            {
                GenreEdit.Text = _selectedSong.Genre;
                LanguageEdit.Text = _selectedSong.Language;
                YearEdit.Text = _selectedSong.Year == 0 ? "" : _selectedSong.Year.ToString();
                BpmEdit.Text = _selectedSong.Bpm == 0 ? "" : _selectedSong.Bpm.ToString();
                ArtistEdit.Text = _selectedSong.Artist;
                TitleEdit.Text = _selectedSong.Title;
            }
            finally { _loadingSong = false; }
            UpdateSongIntelligenceDetails(_selectedSong);
        }
        SongIntelligenceStatusText.Text = $"Klaar: {done} onderzocht • MusicBrainz {musicBrainzApplied} • Last.fm {lastFmApplied} • Discogs {discogsApplied} • providerfouten {providerErrors}. De providers werken onafhankelijk; beschikbare data blijft bewaard." + (details.Count > 0 ? $" Eerste melding: {details[0]}" : "");
        if (IntelligenceLookupStatusText is not null) IntelligenceLookupStatusText.Text = SongIntelligenceStatusText.Text;
        StatusText.Text = SongIntelligenceStatusText.Text;
    }

    static void ApplyDerivedSongIntelligence(Song song)
    {
        if (song.Bpm <= 0 && song.SpotifyTempo.HasValue && song.SpotifyTempo.Value > 0) song.Bpm = (int)Math.Round(song.SpotifyTempo.Value);
        if (song.SpotifyEnergy.HasValue && song.SpotifyEnergy.Value >= 0 && song.SpotifyEnergy.Value <= 1 && song.Energy == 3)
            song.Energy = Math.Clamp((int)Math.Round(song.SpotifyEnergy.Value * 4) + 1, 1, 5);
        if (string.IsNullOrWhiteSpace(song.Era) && song.Year > 0) song.Era = song.EffectiveEra;
        if (string.IsNullOrWhiteSpace(song.Mood) && !string.IsNullOrWhiteSpace(song.LastFmTags))
        {
            var tags = song.LastFmTags.ToLowerInvariant();
            if (tags.Contains("chill") || tags.Contains("relax") || tags.Contains("ambient")) song.Mood = "Calm";
            else if (tags.Contains("happy") || tags.Contains("uplifting") || tags.Contains("feel good")) song.Mood = "Happy";
            else if (tags.Contains("dark") || tags.Contains("melanch") || tags.Contains("sad")) song.Mood = "Dark";
            else if (tags.Contains("energetic") || tags.Contains("party") || tags.Contains("club")) song.Mood = "Energetic";
        }
    }

    void SaveSongIntelligenceSettings_Click(object sender, RoutedEventArgs e)
    {
        _settings.MusicBrainzContact = MusicBrainzContactEdit.Text.Trim();
        _settings.DiscogsToken = DiscogsTokenEdit.Password.Trim();
        _settings.LastFmApiKey = LastFmApiKeyEdit.Text.Trim();
        _settings.LastFmSharedSecret = LastFmSharedSecretEdit.Password.Trim();
        _settings.AutoOpenLastProject = AutoOpenLastProjectCheck.IsChecked == true;
        _settings.AutoSaveProjectOnClose = AutoSaveProjectOnCloseCheck.IsChecked == true;
        _settings.BackupProjectOnClose = BackupProjectOnCloseCheck.IsChecked == true;
        StatusText.Text = "Song Intelligence- en projectstartinstellingen bijgewerkt.";
    }

    void SaveSpotifySettings_Click(object sender, RoutedEventArgs e)
    {
        _settings.SpotifyClientId = SpotifyClientIdEdit.Text.Trim(); _settings.SpotifyClientSecret = SpotifyClientSecretEdit.Password;
        StatusText.Text = "Spotify-instellingen lokaal opgeslagen. Gebruik een nieuw geheim wanneer het oude ooit zichtbaar gedeeld werd.";
    }

    List<Song> GetSelectedDatabaseSongs() => DatabaseSongsGrid.SelectedItems.Cast<Song>().Distinct().ToList();

    void BulkEditSongs_Click(object sender, RoutedEventArgs e)
    {
        var songs = GetSelectedDatabaseSongs();
        if (songs.Count == 0) { WpfMessageBox.Show("Selecteer eerst één of meerdere songs."); return; }

        var dialog = new BulkSongEditorWindow(songs.Count, _folders) { Owner = this };
        dialog.HookExportHandler = async (maxSeconds, progress) =>
        {
            var result = await BuildAndExportHooksAsync(songs, true, progress, maxSeconds);
            foreach (var song in songs) QueueMmdSync(song);
            DatabaseSongsGrid.Items.Refresh();
            return result;
        };
        dialog.ApplyHandler = async (request, progress) =>
        {
            _lastBulkSongStates = songs.Select(BulkSongState.FromSong).ToList();
            var changedFields = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var total = Math.Max(1, songs.Count);
            await Task.Run(() =>
            {
                for (var i = 0; i < songs.Count; i++)
                {
                    var song = songs[i];
                    ApplyBulkFolderAction(song, request, changedFields);
                    if (request.ItemType is not null) { song.ItemType = request.ItemType; changedFields.Add("type"); }
                    if (request.Genre is not null) { song.Genre = request.Genre; changedFields.Add("genre"); }
                    if (request.Language is not null) { song.Language = request.Language; song.LanguageSource = string.IsNullOrWhiteSpace(request.Language) ? "" : "Bulk editor"; changedFields.Add("taal"); }
                    if (request.Bpm.HasValue) { song.Bpm = request.Bpm.Value; changedFields.Add("BPM"); }
                    if (request.Energy.HasValue) { song.Energy = request.Energy.Value; changedFields.Add("energie"); }
                    if (request.SoundCode is not null) { song.SoundCode = request.SoundCode; changedFields.Add("soundcode"); }
                    if (request.ArtistGroup is not null) { song.ArtistGroup = request.ArtistGroup; changedFields.Add("artiestgroep"); }
                    if (request.TitleGroup is not null) { song.TitleGroup = request.TitleGroup; changedFields.Add("titelgroep"); }
                    if (request.Year.HasValue) { song.Year = request.Year.Value; changedFields.Add("jaar"); }
                    if (request.Mood is not null) { song.Mood = request.Mood; changedFields.Add("mood"); }
                    if (request.Era is not null) { song.Era = request.Era; changedFields.Add("era"); }
                    if (request.Gender is not null) { song.Gender = request.Gender; changedFields.Add("gender"); }
                    if (request.GainDb.HasValue) { song.GainDb = request.GainDb.Value; changedFields.Add("gain"); }
                    if (request.Priority.HasValue) { song.Priority = request.Priority.Value; changedFields.Add("prioriteit"); }
                    if (request.RotationMinutes.HasValue) { song.TargetRotationMinutes = request.RotationMinutes.Value; changedFields.Add("rotatie"); }
                    if (request.Active.HasValue) { song.Active = request.Active.Value; changedFields.Add("actief"); }
                    if (request.AutoPlanningEnabled.HasValue) { song.AutoPlanningEnabled = request.AutoPlanningEnabled.Value; changedFields.Add("automatische planning"); }
                    if (request.PlanningStationsCsv is not null) { song.PlanningStationsCsv = string.IsNullOrWhiteSpace(request.PlanningStationsCsv) ? "Alle" : request.PlanningStationsCsv; changedFields.Add("planning stations"); }
                    if (request.PlanningDaysCsv is not null) { song.PlanningDaysCsv = string.IsNullOrWhiteSpace(request.PlanningDaysCsv) ? "Ma,Di,Wo,Do,Vr,Za,Zo" : request.PlanningDaysCsv; changedFields.Add("planning dagen"); }
                    if (request.PlanningTimeWindows is not null) { song.PlanningTimeWindows = request.PlanningTimeWindows; changedFields.Add("planning uurvensters"); }
                    if (request.PlanningProgramsCsv is not null) { song.PlanningProgramsCsv = string.IsNullOrWhiteSpace(request.PlanningProgramsCsv) ? "Alle" : request.PlanningProgramsCsv; changedFields.Add("planning programma/templates"); }
                    if (request.ApplyPlanningValidFrom) { song.PlanningValidFrom = request.PlanningValidFrom?.Date; changedFields.Add("planning geldig vanaf"); }
                    if (request.ApplyPlanningValidTo) { song.PlanningValidTo = request.PlanningValidTo?.Date; changedFields.Add("planning geldig t/m"); }
                    if (request.PlanningWeight.HasValue) { song.PlanningWeight = request.PlanningWeight.Value; changedFields.Add("planning gewicht"); }
                    if (request.PlanningMinimumRestMinutes.HasValue) { song.PlanningMinimumRestMinutes = request.PlanningMinimumRestMinutes.Value; changedFields.Add("planning minimum rust"); }
                    if (request.PlanningMaxPerHour.HasValue) { song.PlanningMaxPerHour = request.PlanningMaxPerHour.Value; changedFields.Add("planning max/uur"); }

                    if ((i + 1) % 100 == 0 || i + 1 == songs.Count)
                        progress.Report((int)Math.Round((i + 1) * 100.0 / total));
                }
            });

            // MMD beheert alleen de velden die Rotation One naar mAirList kan doorgeven.
            // Queue alle betrokken songs; ongewijzigde MMD's worden door de writer overgeslagen.
            foreach (var song in songs) QueueMmdSync(song);

            if (request.FolderAction != BulkFolderAction.None)
            {
                RebuildDatabaseIndexes();
                RefreshFolderTree();
            }
            ApplyDatabaseFilter();
            var summary = $"{songs.Count} items aangepast: {string.Join(", ", changedFields.OrderBy(x => x))}.";
            StatusText.Text = summary + " MMD/ID3-writeback ingepland; de mAirList .mldb zelf blijft alleen-lezen.";
            return new BulkSongEditResult { ChangedSongs = songs.Count, Summary = summary };
        };
        dialog.ShowDialog();
    }

    static void ApplyBulkFolderAction(Song song, BulkSongEditRequest request, ISet<string> changedFields)
    {
        if (request.FolderAction == BulkFolderAction.None || request.Folders.Count == 0) return;
        var selectedFolders = request.Folders.DistinctBy(x => x.Id).ToList();
        var currentPaths = SongFolderList(song);
        var currentIds = song.FolderIdsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

        if (request.FolderAction == BulkFolderAction.Move)
        {
            song.Category = selectedFolders[0].FullPath;
            song.AllFolders = string.Join(" | ", selectedFolders.Select(x => x.FullPath));
            song.FolderIdsCsv = string.Join(",", selectedFolders.Select(x => x.Id));
            changedFields.Add($"alleen {selectedFolders.Count} gekozen map(pen) behouden");
            return;
        }

        if (request.FolderAction == BulkFolderAction.Add)
        {
            foreach (var folder in selectedFolders)
            {
                if (!currentPaths.Contains(folder.FullPath, StringComparer.OrdinalIgnoreCase)) currentPaths.Add(folder.FullPath);
                if (!currentIds.Contains(folder.Id.ToString(), StringComparer.OrdinalIgnoreCase)) currentIds.Add(folder.Id.ToString());
            }
            song.AllFolders = string.Join(" | ", currentPaths);
            song.FolderIdsCsv = string.Join(",", currentIds);
            if (string.IsNullOrWhiteSpace(song.Category) || song.Category.Equals("Onbekend", StringComparison.OrdinalIgnoreCase)) song.Category = selectedFolders[0].FullPath;
            changedFields.Add($"toegevoegd aan {selectedFolders.Count} map(pen)");
            return;
        }

        var removePaths = selectedFolders.Select(x => x.FullPath).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var removeIds = selectedFolders.Select(x => x.Id.ToString()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        currentPaths.RemoveAll(x => removePaths.Contains(x));
        currentIds.RemoveAll(x => removeIds.Contains(x));
        song.AllFolders = string.Join(" | ", currentPaths);
        song.FolderIdsCsv = string.Join(",", currentIds);
        if (removePaths.Contains(song.Category)) song.Category = currentPaths.FirstOrDefault() ?? "Onbekend";
        changedFields.Add($"verwijderd uit {selectedFolders.Count} map(pen)");
    }

    void UndoBulkEditSongs_Click(object sender, RoutedEventArgs e)
    {
        if (_lastBulkSongStates is null || _lastBulkSongStates.Count == 0)
        {
            WpfMessageBox.Show("Er is nog geen bulkactie om ongedaan te maken.");
            return;
        }
        if (WpfMessageBox.Show($"Laatste bulkactie voor {_lastBulkSongStates.Count} songs ongedaan maken?", "Bulkactie", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        var restored = 0;
        foreach (var state in _lastBulkSongStates)
        {
            var song = _songs.FirstOrDefault(x => x.Id == state.Id);
            if (song is null) continue;
            state.Restore(song);
            QueueMmdSync(song);
            restored++;
        }
        _lastBulkSongStates = null;
        RebuildDatabaseIndexes();
        RefreshFolderTree();
        ApplyDatabaseFilter();
        StatusText.Text = $"Laatste bulkactie ongedaan gemaakt voor {restored} songs. MMD/ID3-writeback ingepland; de mAirList .mldb zelf blijft alleen-lezen.";
    }

    sealed class BulkSongState
    {
        public long Id { get; init; }
        public string Category { get; init; } = "";
        public string AllFolders { get; init; } = "";
        public string FolderIdsCsv { get; init; } = "";
        public string ItemType { get; init; } = "Muziek";
        public string Genre { get; init; } = "";
        public string Language { get; init; } = "";
        public string LanguageSource { get; init; } = "";
        public int Bpm { get; init; }
        public int Energy { get; init; }
        public string SoundCode { get; init; } = "";
        public string ArtistGroup { get; init; } = "";
        public string TitleGroup { get; init; } = "";
        public int Year { get; init; }
        public string Mood { get; init; } = "";
        public string Era { get; init; } = "";
        public string Gender { get; init; } = "";
        public double GainDb { get; init; }
        public int Priority { get; init; }
        public int RotationMinutes { get; init; }
        public bool Active { get; init; }
        public bool AutoPlanningEnabled { get; init; }
        public string PlanningStationsCsv { get; init; } = "Alle";
        public string PlanningDaysCsv { get; init; } = "Ma,Di,Wo,Do,Vr,Za,Zo";
        public string PlanningTimeWindows { get; init; } = "";
        public string PlanningProgramsCsv { get; init; } = "Alle";
        public DateTime? PlanningValidFrom { get; init; }
        public DateTime? PlanningValidTo { get; init; }
        public int PlanningWeight { get; init; }
        public int PlanningMinimumRestMinutes { get; init; }
        public int PlanningMaxPerHour { get; init; }

        public static BulkSongState FromSong(Song song) => new()
        {
            Id = song.Id, Category = song.Category, AllFolders = song.AllFolders, FolderIdsCsv = song.FolderIdsCsv,
            ItemType = song.ItemType, Genre = song.Genre, Language = song.Language, LanguageSource = song.LanguageSource, Bpm = song.Bpm, Energy = song.Energy, SoundCode = song.SoundCode,
            ArtistGroup = song.ArtistGroup, TitleGroup = song.TitleGroup, Year = song.Year, Mood = song.Mood,
            Era = song.Era, Gender = song.Gender, GainDb = song.GainDb, Priority = song.Priority,
            RotationMinutes = song.TargetRotationMinutes, Active = song.Active, AutoPlanningEnabled = song.AutoPlanningEnabled,
            PlanningStationsCsv = song.PlanningStationsCsv, PlanningDaysCsv = song.PlanningDaysCsv, PlanningTimeWindows = song.PlanningTimeWindows,
            PlanningProgramsCsv = song.PlanningProgramsCsv, PlanningValidFrom = song.PlanningValidFrom, PlanningValidTo = song.PlanningValidTo,
            PlanningWeight = song.PlanningWeight, PlanningMinimumRestMinutes = song.PlanningMinimumRestMinutes, PlanningMaxPerHour = song.PlanningMaxPerHour
        };

        public void Restore(Song song)
        {
            song.Category = Category; song.AllFolders = AllFolders; song.FolderIdsCsv = FolderIdsCsv;
            song.ItemType = ItemType; song.Genre = Genre; song.Language = Language; song.LanguageSource = LanguageSource; song.Bpm = Bpm; song.Energy = Energy; song.SoundCode = SoundCode;
            song.ArtistGroup = ArtistGroup; song.TitleGroup = TitleGroup; song.Year = Year; song.Mood = Mood;
            song.Era = Era; song.Gender = Gender; song.GainDb = GainDb; song.Priority = Priority;
            song.TargetRotationMinutes = RotationMinutes; song.Active = Active; song.AutoPlanningEnabled = AutoPlanningEnabled;
            song.PlanningStationsCsv = PlanningStationsCsv; song.PlanningDaysCsv = PlanningDaysCsv; song.PlanningTimeWindows = PlanningTimeWindows;
            song.PlanningProgramsCsv = PlanningProgramsCsv; song.PlanningValidFrom = PlanningValidFrom; song.PlanningValidTo = PlanningValidTo;
            song.PlanningWeight = PlanningWeight; song.PlanningMinimumRestMinutes = PlanningMinimumRestMinutes; song.PlanningMaxPerHour = PlanningMaxPerHour;
        }
    }

    static List<string> SongFolderList(Song song) => song.AllFolders.Split(" | ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    void MoveSelectedSongs_Click(object sender, RoutedEventArgs e)
    {
        var songs = GetSelectedDatabaseSongs();
        if (songs.Count == 0) { WpfMessageBox.Show("Selecteer eerst één of meerdere songs."); return; }
        if (DatabaseTargetFolderBox.SelectedItem is not FolderInfo folder) { WpfMessageBox.Show("Kies eerst een doelmap."); return; }
        foreach (var song in songs)
        {
            song.Category = folder.FullPath;
            song.AllFolders = folder.FullPath;
            song.FolderIdsCsv = folder.Id.ToString();
        }
        RebuildDatabaseIndexes(); RefreshFolderTree(); ApplyDatabaseFilter();
        StatusText.Text = $"{songs.Count} songs verplaatst naar {folder.FullPath}.";
    }

    void CopySelectedSongsToFolder_Click(object sender, RoutedEventArgs e)
    {
        var songs = GetSelectedDatabaseSongs();
        if (songs.Count == 0) { WpfMessageBox.Show("Selecteer eerst één of meerdere songs."); return; }
        if (DatabaseTargetFolderBox.SelectedItem is not FolderInfo folder) { WpfMessageBox.Show("Kies eerst een doelmap."); return; }
        foreach (var song in songs)
        {
            var folders = SongFolderList(song);
            if (!folders.Contains(folder.FullPath, StringComparer.OrdinalIgnoreCase)) folders.Add(folder.FullPath);
            song.AllFolders = string.Join(" | ", folders);
            var ids = song.FolderIdsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
            if (!ids.Contains(folder.Id.ToString(), StringComparer.OrdinalIgnoreCase)) ids.Add(folder.Id.ToString());
            song.FolderIdsCsv = string.Join(",", ids);
            if (string.IsNullOrWhiteSpace(song.Category) || song.Category.Equals("Onbekend", StringComparison.OrdinalIgnoreCase)) song.Category = folder.FullPath;
        }
        RebuildDatabaseIndexes(); RefreshFolderTree(); ApplyDatabaseFilter();
        StatusText.Text = $"{songs.Count} songs ook toegevoegd aan {folder.FullPath}. De oorspronkelijke mapkoppelingen blijven bestaan.";
    }

    FolderInfo? GetSelectedDatabaseFolder()
    {
        if (FolderTree.SelectedItem is not TreeViewItem item) return null;
        var path = item.Tag?.ToString();
        return _folders.FirstOrDefault(x => x.FullPath.Equals(path, StringComparison.OrdinalIgnoreCase));
    }

    void DatabaseSongsGrid_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        // Rechtermuisklik selecteert eerst de rij onder de muis, zoals in klassieke
        // database-editors. Een bestaande multiselectie blijft behouden wanneer erop geklikt wordt.
        var row = FindVisualParent<DataGridRow>(e.OriginalSource as DependencyObject);
        if (row is null) return;
        if (!row.IsSelected)
        {
            DatabaseSongsGrid.SelectedItems.Clear();
            row.IsSelected = true;
            DatabaseSongsGrid.SelectedItem = row.Item;
        }
    }

    void MoveSelectedSongsToTreeFolder_Click(object sender, RoutedEventArgs e)
    {
        var folder = GetSelectedDatabaseFolder();
        if (folder is null) { WpfMessageBox.Show("Selecteer links eerst de doelmap."); return; }
        var songs = GetSelectedDatabaseSongs();
        if (songs.Count == 0) { WpfMessageBox.Show("Selecteer eerst één of meerdere database-items."); return; }
        _lastBulkSongStates = songs.Select(BulkSongState.FromSong).ToList();
        var request = new BulkSongEditRequest { FolderAction = BulkFolderAction.Move, Folders = new[] { folder } };
        var changed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var song in songs) ApplyBulkFolderAction(song, request, changed);
        RebuildDatabaseIndexes(); RefreshFolderTree(); ApplyDatabaseFilter();
        StatusText.Text = $"{songs.Count} item(s) verplaatst naar {folder.FullPath}.";
    }

    void AddSelectedSongsToTreeFolder_Click(object sender, RoutedEventArgs e)
    {
        var folder = GetSelectedDatabaseFolder();
        if (folder is null) { WpfMessageBox.Show("Selecteer links eerst de doelmap."); return; }
        var songs = GetSelectedDatabaseSongs();
        if (songs.Count == 0) { WpfMessageBox.Show("Selecteer eerst één of meerdere database-items."); return; }
        _lastBulkSongStates = songs.Select(BulkSongState.FromSong).ToList();
        var request = new BulkSongEditRequest { FolderAction = BulkFolderAction.Add, Folders = new[] { folder } };
        var changed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var song in songs) ApplyBulkFolderAction(song, request, changed);
        RebuildDatabaseIndexes(); RefreshFolderTree(); ApplyDatabaseFilter();
        StatusText.Text = $"{songs.Count} item(s) ook toegevoegd aan {folder.FullPath}.";
    }

    void DatabaseSongsGrid_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _databaseDragStartPoint = e.GetPosition(DatabaseSongsGrid);
        _databaseDragArmed = FindVisualParent<DataGridRow>(e.OriginalSource as DependencyObject) is not null;
    }

    void DatabaseSongsGrid_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (!_databaseDragArmed || e.LeftButton != MouseButtonState.Pressed) return;
        var current = e.GetPosition(DatabaseSongsGrid);
        if (Math.Abs(current.X - _databaseDragStartPoint.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(current.Y - _databaseDragStartPoint.Y) < SystemParameters.MinimumVerticalDragDistance) return;
        var songs = GetSelectedDatabaseSongs();
        if (songs.Count == 0) return;
        _databaseDragArmed = false;
        DragDrop.DoDragDrop(DatabaseSongsGrid, new DataObject("VersuzSongIds", songs.Select(x => x.Id).ToArray()), DragDropEffects.Copy | DragDropEffects.Move);
    }

    void FolderTree_DragOver(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent("VersuzSongIds")) { e.Effects = DragDropEffects.None; return; }
        var item = FindVisualParent<TreeViewItem>(e.OriginalSource as DependencyObject);
        var path = item?.Tag?.ToString();
        var isRealFolder = item is not null && _folders.Any(x => x.FullPath.Equals(path, StringComparison.OrdinalIgnoreCase));
        e.Effects = isRealFolder ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    void FolderTree_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData("VersuzSongIds") is not long[] ids) return;
        var item = FindVisualParent<TreeViewItem>(e.OriginalSource as DependencyObject);
        var path = item?.Tag?.ToString();
        var folder = _folders.FirstOrDefault(x => x.FullPath.Equals(path, StringComparison.OrdinalIgnoreCase));
        if (folder is null) return;
        var songs = _songs.Where(x => ids.Contains(x.Id)).ToList();
        if (songs.Count == 0) return;

        var choice = WpfMessageBox.Show(
            $"{songs.Count} song{(songs.Count == 1 ? "" : "s")} naar:\n{folder.FullPath}\n\nJa = verplaatsen (andere mappen verwijderen)\nNee = ook aan deze map toevoegen\nAnnuleren = niets doen",
            "Songs naar map slepen", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
        if (choice == MessageBoxResult.Cancel) return;

        _lastBulkSongStates = songs.Select(BulkSongState.FromSong).ToList();
        var request = new BulkSongEditRequest
        {
            FolderAction = choice == MessageBoxResult.Yes ? BulkFolderAction.Move : BulkFolderAction.Add,
            Folders = new[] { folder }
        };
        var changed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var song in songs) ApplyBulkFolderAction(song, request, changed);
        RebuildDatabaseIndexes();
        RefreshFolderTree();
        ApplyDatabaseFilter();
        StatusText.Text = choice == MessageBoxResult.Yes
            ? $"{songs.Count} songs verplaatst naar {folder.FullPath}. Projectdatabase gewijzigd; nog niet naar mAirList geschreven."
            : $"{songs.Count} songs ook toegevoegd aan {folder.FullPath}. Bestaande mapkoppelingen behouden.";
        e.Handled = true;
    }

    static T? FindVisualParent<T>(DependencyObject? child) where T : DependencyObject
    {
        while (child is not null)
        {
            if (child is T wanted) return wanted;
            child = VisualTreeHelper.GetParent(child);
        }
        return null;
    }

    void ToggleSelectedSongsActive_Click(object sender, RoutedEventArgs e)
    {
        var songs = GetSelectedDatabaseSongs();
        if (songs.Count == 0) { WpfMessageBox.Show("Selecteer eerst één of meerdere songs."); return; }
        var makeActive = songs.Any(x => !x.Active);
        foreach (var song in songs) song.Active = makeActive;
        DatabaseSongsGrid.Items.Refresh();
        StatusText.Text = $"{songs.Count} songs {(makeActive ? "geactiveerd" : "gedeactiveerd")}.";
    }

    void AddLocalFolder_Click(object sender, RoutedEventArgs e)
    {
        var name = Microsoft.VisualBasic.Interaction.InputBox("Naam van de nieuwe lokale map", "Nieuwe map", "Nieuwe map").Trim(); if (string.IsNullOrWhiteSpace(name)) return;
        var selected = FolderTree.SelectedItem as TreeViewItem;
        var parentPath = selected?.Tag?.ToString() ?? "Lokale bibliotheek";
        var parent = _folders.FirstOrDefault(x => x.FullPath.Equals(parentPath, StringComparison.OrdinalIgnoreCase));
        var id = _folders.Count == 0 ? -1 : Math.Min(-1, _folders.Min(x => x.Id) - 1);
        var fullPath = parent is null || parentPath == "*" ? $"Lokale bibliotheek / {name}" : $"{parent.FullPath} / {name}";
        _folders.Add(new FolderInfo { Id = id, ParentId = parent?.Id, Name = name, ParentName = parent?.Name ?? "Lokale bibliotheek", FullPath = fullPath, Notes = "Lokale planner-map" });
        RefreshFolderTree(); ApplyDatabaseFilter(); StatusText.Text = $"Lokale map gemaakt: {fullPath}";
    }
    string GetMairListExportRoot()
    {
        if (RemoteClientService1505.IsRemoteSession)
        {
            var staging = RemoteClientService1505.ExportStagingFolder;
            Directory.CreateDirectory(staging);
            return staging;
        }
        var exportRoot = ExportFolderEdit?.Text?.Trim();
        if (string.IsNullOrWhiteSpace(exportRoot)) exportRoot = _settings.ExportFolder?.Trim();
        if (string.IsNullOrWhiteSpace(exportRoot)) exportRoot = @"C:\RotationOne\export";
        Directory.CreateDirectory(exportRoot);
        return exportRoot;
    }

    string EnsureStationExportFolder(string stationName)
    {
        var stationFolder = IOPath.Combine(GetMairListExportRoot(), SafeFilePart(string.IsNullOrWhiteSpace(stationName) ? "Station" : stationName));
        Directory.CreateDirectory(stationFolder);
        GetSharedExportSongsFolder();
        return stationFolder;
    }

    string GetSharedExportSongsFolder()
    {
        // Nieuwe/lokale audio hoort niet bij één station. Alle extra imports delen één
        // vaste map naast de stationsmappen: <exportroot>\songs.
        var songsFolder = IOPath.Combine(GetMairListExportRoot(), "songs");
        Directory.CreateDirectory(songsFolder);
        return songsFolder;
    }

    static string CopyImportedAudioToSharedSongsFolder(string sourceFile, string songsFolder)
    {
        if (string.IsNullOrWhiteSpace(sourceFile) || !File.Exists(sourceFile))
            throw new FileNotFoundException("Audiobestand niet gevonden.", sourceFile);

        Directory.CreateDirectory(songsFolder);
        var sourceFull = IOPath.GetFullPath(sourceFile);
        var songsFolderFull = IOPath.GetFullPath(songsFolder).TrimEnd(IOPath.DirectorySeparatorChar, IOPath.AltDirectorySeparatorChar);
        var songsPrefix = songsFolderFull + IOPath.DirectorySeparatorChar;
        var sourceAlreadyInSharedFolder = sourceFull.StartsWith(songsPrefix, StringComparison.OrdinalIgnoreCase);

        // 1.4.68: alle Rotation One-owned audiobestanden krijgen een 7-bit ASCII-bestandsnaam.
        // Metadata (artiest/titel) blijft Unicode; alleen het fysieke F-pad wordt vereenvoudigd.
        var safeFileName = ExportFileNameService.ToAsciiFileName(IOPath.GetFileName(sourceFull));
        var destination = IOPath.Combine(songsFolderFull, safeFileName);

        if (sourceAlreadyInSharedFolder)
        {
            if (sourceFull.Equals(destination, StringComparison.OrdinalIgnoreCase)) return sourceFull;

            if (File.Exists(destination))
            {
                if (new FileInfo(destination).Length == new FileInfo(sourceFull).Length)
                {
                    try { File.Delete(sourceFull); } catch { }
                    var oldMmd = sourceFull + ".mmd";
                    var newMmd = destination + ".mmd";
                    try
                    {
                        if (File.Exists(oldMmd) && !File.Exists(newMmd)) File.Move(oldMmd, newMmd);
                        else if (File.Exists(oldMmd)) File.Delete(oldMmd);
                    }
                    catch { }
                    return destination;
                }

                var stem = IOPath.GetFileNameWithoutExtension(safeFileName);
                var ext = IOPath.GetExtension(safeFileName);
                var index = 2;
                do destination = IOPath.Combine(songsFolderFull, $"{stem} ({index++}){ext}");
                while (File.Exists(destination));
            }

            File.Move(sourceFull, destination);
            try
            {
                var oldMmd = sourceFull + ".mmd";
                var newMmd = destination + ".mmd";
                if (File.Exists(oldMmd)) File.Move(oldMmd, newMmd, true);
            }
            catch { }
            return destination;
        }

        if (File.Exists(destination))
        {
            // Zelfde naam en dezelfde grootte: gebruik de bestaande gedeelde kopie.
            // Bij een echte naamconflict bewaren we beide bestanden met een volgnummer.
            if (new FileInfo(destination).Length == new FileInfo(sourceFull).Length) return destination;
            var stem = IOPath.GetFileNameWithoutExtension(safeFileName);
            var ext = IOPath.GetExtension(safeFileName);
            var index = 2;
            do destination = IOPath.Combine(songsFolderFull, $"{stem} ({index++}){ext}");
            while (File.Exists(destination));
        }

        File.Copy(sourceFull, destination, false);
        return destination;
    }

    string EnsureLocalSongAudioInSharedExportFolder(Song song, List<string>? warnings = null)
    {
        // 1.4.68: herstel ook reeds opgeslagen paden naar een Unicode-bestandsnaam.
        // Als de gebruiker/een eerdere versie de ASCII-variant al heeft gemaakt, vinden we die
        // hier terug vóór ResolveSongAudioPath beslist dat het oude pad ontbreekt.
        var sharedFolder = GetSharedExportSongsFolder();
        if (song.Id < 0)
        {
            var migratedFile = EnsureOwnedExportAudioAsciiPath(song.FileName, sharedFolder, warnings);
            var migratedLocal = EnsureOwnedExportAudioAsciiPath(song.LocalFileName, sharedFolder, warnings);
            if (!string.IsNullOrWhiteSpace(migratedFile)) song.FileName = migratedFile;
            if (!string.IsNullOrWhiteSpace(migratedLocal)) song.LocalFileName = migratedLocal;
        }

        var source = ResolveSongAudioPath(song);
        if (string.IsNullOrWhiteSpace(source)) return "";
        try
        {
            var shared = CopyImportedAudioToSharedSongsFolder(source, sharedFolder);
            // Voor lokale Rotation One-songs wordt de gedeelde exportkopie voortaan de
            // master-audioreferentie, zodat elke station-TPI exact hetzelfde bestand gebruikt.
            if (song.Id < 0)
            {
                song.FileName = shared;
                song.LocalFileName = shared;
                song.PathResolutionInfo = "Rotation One gedeelde export\\songs • ASCII-safe";
            }
            // Ook de gedeelde F-file krijgt altijd de actuele Rotation One metadata/cuepunten.
            SyncSongMmdForExport(song, shared);
            return shared;
        }
        catch (Exception ex)
        {
            warnings?.Add($"Lokale audio kon niet naar export\\songs worden gekopieerd voor {song.Display}: {ex.Message}");
            return source;
        }
    }

    async void BulkAddSongs_Click(object sender, RoutedEventArgs e)
    {
        if (RemoteClientService1505.IsReadOnly)
        {
            WpfMessageBox.Show($"Dit centrale project is alleen-lezen. Actieve editor: {RemoteClientService1505.LockOwner} op {RemoteClientService1505.LockClientName}.");
            return;
        }
        var dlg = new WpfOpenFileDialog { Filter = "Audio|*.mp3;*.wav;*.flac;*.m4a;*.aac;*.ogg|Alle bestanden|*.*", Multiselect = true };
        if (dlg.ShowDialog() != true) return;
        var path = (FolderTree.SelectedItem as TreeViewItem)?.Tag?.ToString() ?? "Lokale bibliotheek";
        var folder = _folders.FirstOrDefault(x => x.FullPath.Equals(path, StringComparison.OrdinalIgnoreCase));
        if (folder is null) { WpfMessageBox.Show("Selecteer eerst een lokale map of maak er één aan."); return; }
        var nextId = _songs.Count == 0 ? -1 : Math.Min(-1, _songs.Min(x => x.Id) - 1);
        var files = dlg.FileNames.ToArray();
        var remote = RemoteClientService1505.IsRemoteSession;
        var sharedSongsFolder = remote ? "" : GetSharedExportSongsFolder();
        var added = 0;
        foreach (var file in files)
        {
            StatusText.Text = remote
                ? $"Uploaden naar Rotation One Server: {added + 1}/{files.Length} • {IOPath.GetFileName(file)}"
                : $"Kopiëren naar export\\songs + audioanalyse: {added + 1}/{files.Length} • {IOPath.GetFileName(file)}";
            await Dispatcher.Yield(DispatcherPriority.Background);
            var baseName = IOPath.GetFileNameWithoutExtension(file);
            var parts = baseName.Split(new[] { " - " }, 2, StringSplitOptions.TrimEntries);
            try
            {
                string masterPath;
                if (remote)
                {
                    var serverSubfolder = SafeRemoteLibrarySubfolder1507(folder.FullPath);
                    masterPath = await RemoteClientService1505.UploadAudioFileAsync(file, serverSubfolder);
                }
                else masterPath = CopyImportedAudioToSharedSongsFolder(file, sharedSongsFolder);

                var bins = Math.Clamp(_settings.WaveformCacheBins, 2000, 100000);
                var imported = await Task.Run(() =>
                {
                    // In servermodus analyseren we bewust het geselecteerde lokale bronbestand.
                    // De master staat ondertussen al op de server; de client hoeft hem niet terug te downloaden.
                    var analysisFile = remote ? file : masterPath;
                    var wf = _settings.PersistWaveformCache ? TryLoadWaveformDiskCache(analysisFile, bins, CancellationToken.None) : null;
                    wf ??= ReadWaveformPeaks(analysisFile, bins, CancellationToken.None);
                    if (_settings.PersistWaveformCache) SaveWaveformDiskCache(analysisFile, bins, wf);
                    var loudness = _settings.AutoLoudnessOnImport
                        ? EbuR128LoudnessService.Analyze(analysisFile, CancellationToken.None)
                        : null;
                    return (Waveform: wf, Loudness: loudness);
                });

                var song = new Song
                {
                    Id = nextId--,
                    Artist = parts.Length > 1 ? parts[0] : "",
                    Title = parts.Length > 1 ? parts[1] : baseName,
                    Category = folder.FullPath,
                    AllFolders = folder.FullPath,
                    FolderIdsCsv = folder.Id.ToString(),
                    FileName = masterPath,
                    LocalFileName = remote ? "" : masterPath,
                    ServerFileName = remote ? masterPath : "",
                    ServerPathResolutionInfo = remote ? $"Uploaded: rechtstreeks via {AppVersion1544.ProductLabel} Server" : "",
                    Duration = TimeSpan.FromSeconds(imported.Waveform.DurationSeconds),
                    DurationSource = "Volledig gedecodeerd audiobestand",
                    PathResolutionInfo = remote ? "Rotation One Server audio-upload" : "Rotation One gedeelde export\\songs"
                };
                var loud = imported.Loudness;
                if (loud is not null && loud.Success && loud.LoudnessLufs.HasValue)
                {
                    song.LoudnessLufs = loud.LoudnessLufs;
                    song.AudioPeakLinear = loud.PeakLinear;
                    song.LoudnessAnalyzedUtc = DateTime.UtcNow;
                    song.LoudnessSource = "Rotation One EBU R128";
                    RecalculateLoudnessNormalization(song);
                }
                ApplyAutoCue(song, imported.Waveform);
                _songs.Add(song);
                QueueMmdSync(song);
                _waveformCache[song.Id] = imported.Waveform;
                folder.SongCount++;
                added++;
            }
            catch (Exception ex)
            {
                StatusText.Text = $"Overgeslagen: {IOPath.GetFileName(file)} • {ex.Message}";
            }
        }
        RebuildDatabaseIndexes();
        RefreshFolderTree();
        ApplyDatabaseFilter();
        if (remote && added > 0 && !string.IsNullOrWhiteSpace(_currentProjectPath))
        {
            try { SaveProjectToPath(_currentProjectPath, false); }
            catch (Exception ex) { WpfMessageBox.Show("Songs zijn geüpload, maar het centrale project kon niet automatisch worden opgeslagen:\n\n" + ex.Message, "Remote songs", MessageBoxButton.OK, MessageBoxImage.Warning); }
        }
        StatusText.Text = remote
            ? $"{added}/{files.Length} songs toegevoegd • audio staat centraal op {RemoteClientService1505.ServerUploadAudioRoot} • projectsync loopt op de achtergrond."
            : $"{added}/{files.Length} songs toegevoegd en centraal gekopieerd naar {sharedSongsFolder}. AutoCue/LUFS zijn volgens de instellingen uitgevoerd; TPI-export kan deze bestanden rechtstreeks gebruiken.";
    }

    async void PreGenerateWaveforms_Click(object sender, RoutedEventArgs e)
    {
        SavePerformanceSettingsFromUi();
        var candidates = _songs.Where(x => x.Active).Select(x => (Song:x, Path:ResolveSongAudioPath(x))).Where(x => !string.IsNullOrWhiteSpace(x.Path) && File.Exists(x.Path)).ToList();
        if (candidates.Count == 0) { StatusText.Text = "Geen lokale audiobestanden gevonden om te cachen."; return; }
        var bins = Math.Clamp(_settings.WaveformCacheBins, 2000, 100000);
        var done = 0; var failed = 0;
        var details = new List<string>();
        foreach (var row in candidates)
        {
            StatusText.Text = $"Waveformcache voorbereiden: {done + failed + 1}/{candidates.Count} • {row.Song.Display}";
            await Dispatcher.Yield(DispatcherPriority.Background);
            try
            {
                var wf = await Task.Run(() => TryLoadWaveformDiskCache(row.Path, bins, CancellationToken.None) ?? ReadWaveformPeaks(row.Path, bins, CancellationToken.None));
                _waveformCache[row.Song.Id] = wf;
                await Task.Run(() => SaveWaveformDiskCache(row.Path, bins, wf));
                if (_settings.AutoCueOnImport && (_settings.AutoCueOverwriteExisting || row.Song.CueMarkers.Count == 0)) ApplyAutoCue(row.Song, wf);
                done++;
            }
            catch (Exception ex) { failed++; details.Add($"{row.Song.Display}: {ex.Message}"); }
        }
        StatusText.Text = $"Waveformcache klaar: {done} opgeslagen, {failed} mislukt. De Mix Editor kan deze bestanden voortaan direct openen." + (details.Count > 0 ? $" Eerste fout: {details[0]}" : "");
    }

    void ClearWaveformCache_Click(object sender, RoutedEventArgs e)
    {
        try { var root = WaveformCacheRoot(); if (Directory.Exists(root)) Directory.Delete(root, true); Directory.CreateDirectory(root); _waveformCache.Clear(); StatusText.Text = "Lokale waveformcache is leeggemaakt."; }
        catch (Exception ex) { StatusText.Text = "Cache kon niet worden leeggemaakt: " + ex.Message; }
    }

    sealed class ProjectIntegrityProbe1528
    {
        public string SaveFormatVersion { get; set; } = "";
        public DateTime SavedUtc { get; set; }
    }

    sealed class SaveModel
    {
        public string SaveFormatVersion { get; set; } = "1.5.29";
        public DateTime SavedUtc { get; set; } = DateTime.UtcNow;
        public ProjectSettings Settings { get; set; } = new();
        public List<SongSave> Songs { get; set; } = new();
        public List<MusicBlockSave> MusicBlocks { get; set; } = new();
        public List<HourTemplateSave> HourTemplates { get; set; } = new();
        public List<VisualTemplateAssignment> Assignments { get; set; } = new();
        public List<RuleGroupSave> RuleGroups { get; set; } = new();
        public List<PathMapping> PathMappings { get; set; } = new();
        public List<TothProfile> TothProfiles { get; set; } = new();
        public List<TuneOfWeekProfile> TuneProfiles { get; set; } = new();
        public List<JinglePlanningProfile> JingleProfiles { get; set; } = new();
        public List<SeasonPlanningProfile> SeasonProfiles { get; set; } = new();
        public List<RankedListSave> RankedLists { get; set; } = new();
        public List<FolderInfo> LocalFolders { get; set; } = new();
        public List<Station> Stations { get; set; } = new();
        public List<TemplateDefinition> Templates { get; set; } = new();
        public List<PlaylistVersionInfo> PlaylistVersions { get; set; } = new();
        public List<PlaylistItemSave> Traffic { get; set; } = new();
        // Geplande playlists zijn echte projectdata. Bewaar ze per station en datum,
        // zodat een herstart nooit opnieuw lege uren uit de templates hoeft te bouwen.
        public List<StationPlanningSave> PlannedPlaylists { get; set; } = new();
        public List<UserIssueReport> IssueReports { get; set; } = new();
    }
    sealed class StationPlanningSave { public string Station { get; set; } = ""; public List<DayPlanningSave> Days { get; set; } = new(); }
    sealed class DayPlanningSave { public DateTime Date { get; set; } public List<HourPlanningSave> Hours { get; set; } = new(); }
    sealed class HourPlanningSave
    {
        public DateTime HourStart { get; set; }
        public string Station { get; set; } = "";
        public string TemplateName { get; set; } = "";
        public string MusicTemplateName { get; set; } = "";
        public string TransitionTemplateName { get; set; } = "";
        public int BoundaryMinute { get; set; } = 58;
        public bool ForceNextHour { get; set; } = true;
        public string Command { get; set; } = "NEXT HOUR";
        public List<PlaylistItemSave> Items { get; set; } = new();
    }
    sealed class PlaylistItemSave
    {
        public long? SongId { get; set; }
        public DateTime Start { get; set; }
        public string Type { get; set; } = "Muziek";
        public string Artist { get; set; } = "";
        public string Title { get; set; } = "";
        public string Category { get; set; } = "";
        public string Station { get; set; } = "";
        public string Source { get; set; } = "Planner";
        public string FileName { get; set; } = "";
        public int TrafficBlockNumber { get; set; }
        public int TemplateAdvertisingBlockNumber { get; set; }
        public DateTime? TrafficBlockStart { get; set; }
        public string TrafficSourceFile { get; set; } = "";
        public double DurationSeconds { get; set; }
        public bool Locked { get; set; }
        public string Notes { get; set; } = "";
        public string PresenterText { get; set; } = "";
        public string DjNotes { get; set; } = "";
        public string IntroText { get; set; } = "";
        public string OutroText { get; set; } = "";
        public string ListName { get; set; } = "";
        public int? ListKey { get; set; }
        public int? ListOrder { get; set; }
        public bool IsListItem { get; set; }
        public double FadeInSeconds { get; set; }
        public double FadeOutSeconds { get; set; }
        public double OverlapSeconds { get; set; }
        public double StartNextOffsetSeconds { get; set; }
        public double GainDb { get; set; }
        public bool Muted { get; set; }
        public bool Solo { get; set; }
        public bool IsSweeper { get; set; }
        public double SweeperDuckDb { get; set; } = -8;
        public double SweeperBedOffsetSeconds { get; set; }
        public string TransitionCurve { get; set; } = "Lineair";
        public bool IsPlanningError { get; set; }
        public string ErrorReason { get; set; } = "";
        public string ErrorLocation { get; set; } = "";
        public string PlanningBlockName { get; set; } = "";
        public int PlanningBlockNumber { get; set; }
        public int PlanningPositionOrder { get; set; }
        public string PlanningIncludeFolders { get; set; } = "";
        public string PlanningContext { get; set; } = "";
        public string ExternalProfileId { get; set; } = "";
        public string ExternalKind { get; set; } = "";
        public string ExternalStatus { get; set; } = "";
        public string ExternalSourceFolder { get; set; } = "";
        public string ExternalFilePattern { get; set; } = "";
        public bool ExternalUseNewestFile { get; set; }
        public bool ExternalResolveAtPlayout { get; set; }
        public int ExternalMaxAgeMinutes { get; set; }
        public int ExternalPreloadMinutes { get; set; }
        public int ExternalPollSeconds { get; set; }
        public string ExternalFallbackMode { get; set; } = "";
        public string ExternalFallbackFileName { get; set; } = "";
        public string ExternalDjName { get; set; } = "";
        public string ExternalRdsText { get; set; } = "";
        public DateTime? ExternalTargetDate { get; set; }
        public int ExternalExpectedDurationSeconds { get; set; }
    }
    sealed class SongSave
    {
        public long Id { get; set; }
        public string Artist { get; set; } = "";
        public string Title { get; set; } = "";
        public string ItemType { get; set; } = "Muziek";
        public string Category { get; set; } = "";
        public string AllFolders { get; set; } = "";
        public string FolderIdsCsv { get; set; } = "";
        public string FileName { get; set; } = "";
        public string LocalFileName { get; set; } = "";
        public string ManualLocalFileName { get; set; } = "";
        public string ServerFileName { get; set; } = "";
        public string ServerPathResolutionInfo { get; set; } = "";
        public string PathResolutionInfo { get; set; } = "";
        public string RawDurationValue { get; set; } = "";
        public string DurationSource { get; set; } = "mAirList";
        public double DurationSeconds { get; set; }
        public int Energy { get; set; } = 3;
        public string Gender { get; set; } = "Mix";
        public int Priority { get; set; } = 50;
        public int TargetRotationMinutes { get; set; } = 240;
        public int StartHour { get; set; }
        public int EndHour { get; set; } = 24;
        public string Era { get; set; } = "";
        public string Mood { get; set; } = "";
        public bool Active { get; set; } = true;
        public bool AutoPlanningEnabled { get; set; } = true;
        public string PlanningStationsCsv { get; set; } = "Alle";
        public string PlanningDaysCsv { get; set; } = "Ma,Di,Wo,Do,Vr,Za,Zo";
        public string PlanningTimeWindows { get; set; } = "";
        public string PlanningProgramsCsv { get; set; } = "Alle";
        public DateTime? PlanningValidFrom { get; set; }
        public DateTime? PlanningValidTo { get; set; }
        public int PlanningWeight { get; set; } = 100;
        public int PlanningMinimumRestMinutes { get; set; }
        public int PlanningMaxPerHour { get; set; }
        public string Genre { get; set; } = "";
        public string Language { get; set; } = "";
        public string LanguageSource { get; set; } = "";
        public int Year { get; set; }
        public int Bpm { get; set; }
        public string SoundCode { get; set; } = "";
        public string ArtistGroup { get; set; } = "";
        public string TitleGroup { get; set; } = "";
        public double GainDb { get; set; }
        public double? LoudnessLufs { get; set; }
        public double? AudioPeakLinear { get; set; }
        public DateTime? LoudnessAnalyzedUtc { get; set; }
        public string LoudnessSource { get; set; } = "";
        public double? LoudnessNormalizationGainDb { get; set; }
        public double? LoudnessNormalizationTargetLufs { get; set; }
        public bool LoudnessNormalizationPeakLimited { get; set; }
        public string HookExportFileName { get; set; } = "";
        public DateTime? HookExportedUtc { get; set; }
        public string HookCacheKey { get; set; } = "";
        public string HookAnalysisMethod { get; set; } = "";
        public double HookAnalysisScore { get; set; }
        public DateTime? HookAnalyzedUtc { get; set; }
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
        public List<CueMarker> Markers { get; set; } = new();
        public List<StationSongProfile> StationProfiles { get; set; } = new();
        public List<PlayOccurrence> Occurrences { get; set; } = new();
    }
    sealed class MusicBlockSave { public long Id { get; set; } public string Name { get; set; } = ""; public string StationName { get; set; } = ""; public string Description { get; set; } = ""; public List<MusicBlockPosition> Positions { get; set; } = new(); }
    void NormalizeAdvertisingBlocksInSavedPlanning()
    {
        static int DetectSavedBlock(PlaylistItem item)
        {
            if (item.TemplateAdvertisingBlockNumber > 0) return item.TemplateAdvertisingBlockNumber;
            var m = Regex.Match($"{item.Notes} {item.Title}", @"(?:AdvertisingBlock=|Advertising\s*blok\s*)(\d+)", RegexOptions.IgnoreCase);
            if (m.Success && int.TryParse(m.Groups[1].Value, out var n)) return Math.Clamp(n, 1, 20);
            if (item.TrafficBlockNumber > 0) return Math.Clamp(item.TrafficBlockNumber, 1, 20);
            return 0;
        }

        void NormalizeHour(HourBlock hour)
        {
            var template = _hourTemplates.FirstOrDefault(t => t.Name.Equals(hour.TemplateName, StringComparison.OrdinalIgnoreCase));
            if (template is null) return;

            var expected = template.Elements
                .Where(e => e.Type.Equals("Advertising", StringComparison.OrdinalIgnoreCase))
                .Select(ResolveAdvertisingBlockNumber)
                .ToHashSet();
            if (expected.Count == 0) return;

            foreach (var item in hour.Items.Where(i => i.Type.Equals("Advertising", StringComparison.OrdinalIgnoreCase)))
            {
                var block = DetectSavedBlock(item);
                if (block <= 0 || !expected.Contains(block)) continue;
                item.TemplateAdvertisingBlockNumber = block;
                if (item.TrafficBlockNumber <= 0 && item.Source.Contains("placeholder", StringComparison.OrdinalIgnoreCase))
                    item.TrafficBlockNumber = block;
                item.Category = "Advertising";
                if (string.IsNullOrWhiteSpace(item.Notes) || !item.Notes.Contains("AdvertisingBlock=", StringComparison.OrdinalIgnoreCase))
                    item.Notes = string.IsNullOrWhiteSpace(item.Notes)
                        ? $"AdvertisingBlock={block}"
                        : item.Notes + $" • AdvertisingBlock={block}";
            }
        }

        foreach (var stationPlans in _periodPlansByStation.Values)
        foreach (var day in stationPlans.Values)
        foreach (var hour in day)
            NormalizeHour(hour);

        foreach (var day in _periodPlans.Values)
        foreach (var hour in day)
            NormalizeHour(hour);
    }

    sealed class HourTemplateSave { public long Id { get; set; } public string Name { get; set; } = ""; public string StationName { get; set; } = ""; public int TargetDurationMinutes { get; set; } = 60; public bool FillToTargetDuration { get; set; } = true; public bool RepeatLastMusicBlock { get; set; } = true; public List<HourTemplateElement> Elements { get; set; } = new(); }
    sealed class RankedListSave
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = "";
        public string SourceFile { get; set; } = "";
        public string SheetName { get; set; } = "";
        public bool IsWeeklyChart { get; set; }
        public string ChartName { get; set; } = "Top 50";
        public int ChartYear { get; set; }
        public int ChartWeek { get; set; }
        public int ChartSize { get; set; } = 50;
        public Guid? PreviousEditionId { get; set; }
        public string NumberJingleFolder { get; set; } = "";
        public string VariantPolicy { get; set; } = "Waarschuwen";
        public DateTime? BroadcastDate { get; set; }
        public DateTime? BroadcastEndDate { get; set; }
        public bool HookOverviewEnabled { get; set; }
        public string HookOverviewTriggerPositionsCsv { get; set; } = "10";
        public int HookOverviewCount { get; set; } = 10;
        public string HookOverviewDirection { get; set; } = "Afgelopen";
        public double HookMaxSeconds { get; set; } = 10;
        public bool HookNumberJingleBeforeEach { get; set; } = true;
        public string HookEffectArtist { get; set; } = "";
        public string HookEffectTitle { get; set; } = "";
        public string HookEffectFileName { get; set; } = "";
        public string HookEffectLocalFileName { get; set; } = "";
        public List<RankedListEntry> Entries { get; set; } = new();
    }
    sealed class RuleGroupSave
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string Name { get; set; } = "";
        public string Scope { get; set; } = "";
        public long? StationId { get; set; }
        public string StationName { get; set; } = "";
        public int StartHour { get; set; } = 0;
        public int EndHour { get; set; } = 24;
        public string DaysCsv { get; set; } = "Ma,Di,Wo,Do,Vr,Za,Zo";
        public List<SchedulerRule> Rules { get; set; } = new();
        public List<RuleGroupSave> Children { get; set; } = new();
    }
    static RuleGroupSave SaveRuleGroup(RuleTreeItem x) => new()
    {
        Id=x.Id, Name=x.Name, Scope=x.Scope, StationId=x.StationId, StationName=x.StationName, StartHour=x.StartHour, EndHour=x.EndHour, DaysCsv=x.DaysCsv,
        Rules=x.Rules.ToList(), Children=x.Children.Select(SaveRuleGroup).ToList()
    };
    static RuleTreeItem LoadRuleGroup(RuleGroupSave g)
    {
        var x=new RuleTreeItem
        {
            Id=g.Id == Guid.Empty ? Guid.NewGuid() : g.Id, Name=g.Name, Scope=g.Scope, StationId=g.StationId, StationName=g.StationName ?? "",
            StartHour=Math.Clamp(g.StartHour,0,23), EndHour=g.EndHour <= 0 ? 24 : Math.Clamp(g.EndHour,0,24), DaysCsv=string.IsNullOrWhiteSpace(g.DaysCsv) ? "Ma,Di,Wo,Do,Vr,Za,Zo" : g.DaysCsv
        };
        foreach(var r in g.Rules ?? new())x.Rules.Add(r);
        foreach(var c in g.Children ?? new())x.Children.Add(LoadRuleGroup(c));
        return x;
    }
    string _currentProjectPath = "";

    static PlaylistItemSave SavePlaylistItem(PlaylistItem x) => new()
    {
        SongId=x.SongId, Start=x.Start, Type=x.Type, Artist=x.Artist, Title=x.Title, Category=x.Category, Station=x.Station, Source=x.Source,
        FileName=x.FileName, TrafficBlockNumber=x.TrafficBlockNumber, TemplateAdvertisingBlockNumber=x.TemplateAdvertisingBlockNumber, TrafficBlockStart=x.TrafficBlockStart, TrafficSourceFile=x.TrafficSourceFile,
        DurationSeconds=x.Duration.TotalSeconds, Locked=x.Locked, Notes=x.Notes, PresenterText=x.PresenterText, DjNotes=x.DjNotes, IntroText=x.IntroText, OutroText=x.OutroText,
        ListName=x.ListName, ListKey=x.ListKey, ListOrder=x.ListOrder, IsListItem=x.IsListItem, FadeInSeconds=x.FadeInSeconds, FadeOutSeconds=x.FadeOutSeconds,
        OverlapSeconds=x.OverlapSeconds, StartNextOffsetSeconds=x.StartNextOffsetSeconds, GainDb=x.GainDb, Muted=x.Muted, Solo=x.Solo, IsSweeper=x.IsSweeper,
        SweeperDuckDb=x.SweeperDuckDb, SweeperBedOffsetSeconds=x.SweeperBedOffsetSeconds, TransitionCurve=x.TransitionCurve, IsPlanningError=x.IsPlanningError,
        ErrorReason=x.ErrorReason, ErrorLocation=x.ErrorLocation, PlanningBlockName=x.PlanningBlockName, PlanningBlockNumber=x.PlanningBlockNumber,
        PlanningPositionOrder=x.PlanningPositionOrder, PlanningIncludeFolders=x.PlanningIncludeFolders, PlanningContext=x.PlanningContext,
        ExternalProfileId=x.ExternalProfileId, ExternalKind=x.ExternalKind, ExternalStatus=x.ExternalStatus, ExternalSourceFolder=x.ExternalSourceFolder,
        ExternalFilePattern=x.ExternalFilePattern, ExternalUseNewestFile=x.ExternalUseNewestFile, ExternalResolveAtPlayout=x.ExternalResolveAtPlayout,
        ExternalMaxAgeMinutes=x.ExternalMaxAgeMinutes, ExternalPreloadMinutes=x.ExternalPreloadMinutes, ExternalPollSeconds=x.ExternalPollSeconds,
        ExternalFallbackMode=x.ExternalFallbackMode, ExternalFallbackFileName=x.ExternalFallbackFileName, ExternalDjName=x.ExternalDjName,
        ExternalRdsText=x.ExternalRdsText, ExternalTargetDate=x.ExternalTargetDate, ExternalExpectedDurationSeconds=x.ExternalExpectedDurationSeconds
    };

    static PlaylistItem LoadPlaylistItem(PlaylistItemSave x) => new()
    {
        SongId=x.SongId, Start=x.Start, Type=x.Type, Artist=x.Artist, Title=x.Title, Category=x.Category, Station=x.Station, Source=x.Source,
        FileName=x.FileName, TrafficBlockNumber=x.TrafficBlockNumber, TemplateAdvertisingBlockNumber=x.TemplateAdvertisingBlockNumber, TrafficBlockStart=x.TrafficBlockStart, TrafficSourceFile=x.TrafficSourceFile,
        Duration=TimeSpan.FromSeconds(Math.Max(0, x.DurationSeconds)), Locked=x.Locked, Notes=x.Notes, PresenterText=x.PresenterText, DjNotes=x.DjNotes, IntroText=x.IntroText, OutroText=x.OutroText,
        ListName=x.ListName, ListKey=x.ListKey, ListOrder=x.ListOrder, IsListItem=x.IsListItem, FadeInSeconds=x.FadeInSeconds, FadeOutSeconds=x.FadeOutSeconds,
        OverlapSeconds=x.OverlapSeconds, StartNextOffsetSeconds=x.StartNextOffsetSeconds, GainDb=x.GainDb, Muted=x.Muted, Solo=x.Solo, IsSweeper=x.IsSweeper,
        SweeperDuckDb=x.SweeperDuckDb, SweeperBedOffsetSeconds=x.SweeperBedOffsetSeconds, TransitionCurve=x.TransitionCurve, IsPlanningError=x.IsPlanningError,
        ErrorReason=x.ErrorReason, ErrorLocation=x.ErrorLocation, PlanningBlockName=x.PlanningBlockName, PlanningBlockNumber=x.PlanningBlockNumber,
        PlanningPositionOrder=x.PlanningPositionOrder, PlanningIncludeFolders=x.PlanningIncludeFolders, PlanningContext=x.PlanningContext,
        ExternalProfileId=x.ExternalProfileId, ExternalKind=x.ExternalKind, ExternalStatus=x.ExternalStatus, ExternalSourceFolder=x.ExternalSourceFolder,
        ExternalFilePattern=x.ExternalFilePattern, ExternalUseNewestFile=x.ExternalUseNewestFile, ExternalResolveAtPlayout=x.ExternalResolveAtPlayout,
        ExternalMaxAgeMinutes=x.ExternalMaxAgeMinutes, ExternalPreloadMinutes=x.ExternalPreloadMinutes, ExternalPollSeconds=x.ExternalPollSeconds,
        ExternalFallbackMode=x.ExternalFallbackMode, ExternalFallbackFileName=x.ExternalFallbackFileName, ExternalDjName=x.ExternalDjName,
        ExternalRdsText=x.ExternalRdsText, ExternalTargetDate=x.ExternalTargetDate, ExternalExpectedDurationSeconds=x.ExternalExpectedDurationSeconds
    };

    static HourPlanningSave SavePlannedHour(HourBlock h) => new()
    {
        HourStart=h.HourStart, Station=h.Station, TemplateName=h.TemplateName, MusicTemplateName=h.MusicTemplateName, TransitionTemplateName=h.TransitionTemplateName,
        BoundaryMinute=h.BoundaryMinute, ForceNextHour=h.ForceNextHour, Command=h.Command, Items=h.Items.Select(SavePlaylistItem).ToList()
    };

    static HourBlock LoadPlannedHour(HourPlanningSave h)
    {
        var result = new HourBlock
        {
            HourStart=h.HourStart, Station=h.Station, TemplateName=h.TemplateName, MusicTemplateName=h.MusicTemplateName, TransitionTemplateName=h.TransitionTemplateName,
            BoundaryMinute=h.BoundaryMinute, ForceNextHour=h.ForceNextHour, Command=h.Command
        };
        foreach (var item in h.Items ?? new()) result.Items.Add(LoadPlaylistItem(item));
        return result;
    }

    List<StationPlanningSave> BuildPlanningSaveModel()
    {
        // Eerst het momenteel zichtbare station/dag terugschrijven naar de centrale
        // stationscache. Zo wordt ook een zojuist geplande dag bewaard zonder eerst
        // van station of datum te moeten wisselen.
        SaveActiveStationPlanningContext();
        return _periodPlansByStation
            .Where(x => !IsGlobalStationName(x.Key))
            .OrderBy(x => x.Key)
            .Select(station => new StationPlanningSave
            {
                Station = station.Key,
                Days = station.Value.OrderBy(day => day.Key).Select(day => new DayPlanningSave
                {
                    Date = day.Key.Date,
                    Hours = day.Value.Where(h => StationNamesEqual(h.Station, station.Key)).OrderBy(h => h.HourStart).Select(SavePlannedHour).ToList()
                }).ToList()
            }).ToList();
    }

    void RestoreSavedPlanning(IEnumerable<StationPlanningSave>? plans)
    {
        _periodPlans.Clear();
        _periodPlansByStation.Clear();
        foreach (var station in plans ?? Enumerable.Empty<StationPlanningSave>())
        {
            if (string.IsNullOrWhiteSpace(station.Station) || IsGlobalStationName(station.Station)) continue;
            var days = new Dictionary<DateTime, List<HourBlock>>();
            foreach (var day in station.Days ?? new())
            {
                var hours = (day.Hours ?? new()).Select(LoadPlannedHour)
                    .Where(h => StationNamesEqual(h.Station, station.Station))
                    .OrderBy(h => h.HourStart).ToList();
                if (hours.Count > 0) days[day.Date.Date] = hours;
            }
            _periodPlansByStation[station.Station] = days;
        }

        _activeStationContext = CurrentStation;
        RestoreStationPlanningContext(CurrentStation);
    }

    void SaveProject_Click(object sender, RoutedEventArgs e)
    {
        // 1.4.51: de paarse Opslaan-knop is voortaan een echte normale Save.
        // Alleen de allereerste keer vragen we een bestandsnaam; daarna wordt altijd
        // exact hetzelfde .vmp-project bijgewerkt. Zo kan de gebruiker niet per ongeluk
        // wijzigingen in een tweede projectbestand opslaan en later het oude openen.
        if (!string.IsNullOrWhiteSpace(_currentProjectPath))
        {
            SaveProjectToPath(_currentProjectPath, true);
            return;
        }

        var dlg = new WpfSaveFileDialog
        {
            Filter = "Rotation One-project (*.vmp)|*.vmp",
            FileName = "RotationOneProject.vmp",
            Title = "Rotation One-project voor het eerst opslaan",
            InitialDirectory = !string.IsNullOrWhiteSpace(_settings.PreferredProjectFolder) && Directory.Exists(_settings.PreferredProjectFolder)
                ? _settings.PreferredProjectFolder
                : null
        };
        if (dlg.ShowDialog() != true) return;
        SaveProjectToPath(dlg.FileName, true);
    }

    static readonly JsonSerializerOptions CompactSaveJsonOptions = new() { WriteIndented = false };

    static bool MatchesDatabaseSearchTerm(Song song, string term)
    {
        if (song.Artist.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            song.Title.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            song.Category.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            song.AllFolders.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            song.FileName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            song.ItemType.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            song.CombinedGenres.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            song.Language.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            song.Mood.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            song.EffectiveEra.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            song.SpotifyReleaseDate.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            song.SpotifyCamelotKey.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            song.SpotifyMusicalKey.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            song.SpotifyAlbum.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            song.DiscogsLabel.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            song.DiscogsCountry.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            song.LastFmTags.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            song.SoundCode.Contains(term, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (int.TryParse(term, out var num))
        {
            if (song.Year == num || song.Bpm == num)
                return true;
        }

        return false;
    }

    void SaveProjectToPath(string path, bool showStatus)
    {
        if (RemoteClientService1505.IsReadOnly)
            throw new InvalidOperationException($"Dit centrale Rotation One-project is alleen-lezen. Actieve editor: {RemoteClientService1505.LockOwner} op {RemoteClientService1505.LockClientName}.");

        // 1.5.29: automatische mini-saves van een gewone remote client worden kort
        // gebundeld. Daardoor serializeert Rotation One niet bij elke muisklik opnieuw een
        // project van honderden MB. Een expliciete Opslaan-knop blijft wel meteen lokaal saven.
        if (DeferRemoteAutoSave1529(showStatus)) return;

        // 1.5.23: een gewone remote client schrijft eerst naar zijn lokale profielcache en uploadt daarna.
        // De volledige Server Client draait op dezelfde Windows Server als het centrale .vmp en schrijft
        // daarom rechtstreeks naar ProjectPath: geen projectdownload, geen cachekopie en geen uploadronde.
        var directServerClient1519 = RemoteClientService1505.IsRemoteSession && ServerClientMode1516.IsServerClient;
        if (RemoteClientService1505.IsRemoteSession && !directServerClient1519)
            path = RemoteClientService1505.GetWritableProjectCachePath1516();
        else if (directServerClient1519 && !string.IsNullOrWhiteSpace(ServerClientMode1516.ProjectPath))
            path = ServerClientMode1516.ProjectPath;

        // 1.5.33: a Server Client works against the same central .vmp as the web server.
        // Never let an older in-memory snapshot overwrite a newer web/server revision.
        if (directServerClient1519) EnsureServerClientSaveIsCurrent1533(path);

        // 1.4.51: ALLE actieve schermeditors worden gecommit vóór de snapshot wordt
        // gebouwd. Dit omvat scripts/regels, uurtemplates, muziekblokken, rooster,
        // profielschermen, hitlijsten, stationsvelden, paden en databasevelden.
        CommitAllProjectEditors();
        // Een project-save is ook een veilig synchronisatiepunt: eventuele metadata- of
        // cuewijzigingen van de laatste 700 ms worden nu meteen naar de MMD geschreven.
        FlushQueuedMmdSync(false);
        var oldLoudnessTarget = _settings.LoudnessTargetLufs;
        var oldLoudnessPeak = _settings.LoudnessPeakCeilingDbfs;
        var oldLoudnessBoost = _settings.LoudnessMaximumBoostDb;
        SavePerformanceSettingsFromUi();
        if (Math.Abs(oldLoudnessTarget - _settings.LoudnessTargetLufs) > 0.0001
            || Math.Abs(oldLoudnessPeak - _settings.LoudnessPeakCeilingDbfs) > 0.0001
            || Math.Abs(oldLoudnessBoost - _settings.LoudnessMaximumBoostDb) > 0.0001)
            RecalculateAllLoudnessNormalization(true);
        SaveItemTypePlanningDefaultsFromUi();
        if (RemoteClientService1505.IsRemoteSession)
        {
            SaveLocalMachineProfile1515();
            _settings.DatabasePath = directServerClient1519 ? DatabasePathEdit.Text.Trim() : _centralDatabasePath1515;
        }
        else _settings.DatabasePath = DatabasePathEdit.Text.Trim();
        SaveAdvertFolderForCurrentStation();
        _settings.RegionalPlayoutFolder = RegionalFolderEdit.Text.Trim();
        _settings.DefaultBoundaryMinute = int.TryParse(BoundaryMinuteEdit.Text, out var b) ? b : 58;
        _settings.BoundaryCommand = BoundaryCommandEdit.Text;
        _settings.ExportFolder = ExportFolderEdit.Text.Trim();
        _settings.MairListExportPeriodStart = ExportPeriodStartPicker?.SelectedDate ?? _settings.MairListExportPeriodStart;
        _settings.MairListExportPeriodEnd = ExportPeriodEndPicker?.SelectedDate ?? _settings.MairListExportPeriodEnd;
        _settings.MairListExportApprovedOnly = ExportApprovedOnlyCheck?.IsChecked == true;
        _settings.AutomaticBackupFolder = BackupFolderEdit?.Text?.Trim() ?? _settings.AutomaticBackupFolder;
        SaveStorageSettingsFromUi1503();
        _settings.MusicBrainzContact = MusicBrainzContactEdit.Text.Trim();
        _settings.DiscogsToken = DiscogsTokenEdit.Password.Trim();
        _settings.LastFmApiKey = LastFmApiKeyEdit.Text.Trim();
        _settings.LastFmSharedSecret = LastFmSharedSecretEdit.Password.Trim();
        _settings.SpotifyClientId = SpotifyClientIdEdit.Text.Trim();
        _settings.SpotifyClientSecret = SpotifyClientSecretEdit.Password;
        _settings.AutoOpenLastProject = AutoOpenLastProjectCheck.IsChecked == true;
        _settings.AutoSaveProjectOnClose = AutoSaveProjectOnCloseCheck.IsChecked == true;
        _settings.BackupProjectOnClose = BackupProjectOnCloseCheck.IsChecked == true;
        _settings.PathMappings = RemoteClientService1505.IsRemoteSession && !directServerClient1519
            ? _centralPathMappings1515.Select(ClonePathMapping1515).ToList()
            : _pathMappings.Select(ClonePathMapping1515).ToList();
        _settings.DatabaseCacheSongCount = _songs.Count;
        _settings.DatabaseCacheFolderCount = _folders.Count;
        _settings.DatabaseCacheStationCount = _stations.Count;
        var m = new SaveModel { SaveFormatVersion = "1.5.29", SavedUtc = DateTime.UtcNow, Settings = _settings, PathMappings = (RemoteClientService1505.IsRemoteSession && !directServerClient1519 ? _centralPathMappings1515.Select(ClonePathMapping1515).ToList() : _pathMappings.Select(ClonePathMapping1515).ToList()), Assignments = _assignments.ToList(), LocalFolders = _folders.ToList(), Stations = _stations.ToList(), Templates = _templates.ToList(), PlaylistVersions = _playlistVersions.ToList(), Traffic = _traffic.Select(SavePlaylistItem).ToList(), PlannedPlaylists = BuildPlanningSaveModel(), Songs = _songs.Select(s => new SongSave { Id = s.Id, Artist = s.Artist, Title = s.Title, ItemType = s.ItemType, Category = s.Category, AllFolders = s.AllFolders, FolderIdsCsv = s.FolderIdsCsv, FileName = s.FileName, LocalFileName = s.LocalFileName, ManualLocalFileName = s.ManualLocalFileName, ServerFileName = s.ServerFileName, ServerPathResolutionInfo = s.ServerPathResolutionInfo, PathResolutionInfo = s.PathResolutionInfo, RawDurationValue = s.RawDurationValue, DurationSource = s.DurationSource, DurationSeconds = s.Duration.TotalSeconds, Energy = s.Energy, Gender = s.Gender, Priority = s.Priority, TargetRotationMinutes = s.TargetRotationMinutes, StartHour = s.StartHour, EndHour = s.EndHour, Era = s.Era, Mood = s.Mood, Active = s.Active, AutoPlanningEnabled = s.AutoPlanningEnabled, PlanningStationsCsv = s.PlanningStationsCsv, PlanningDaysCsv = s.PlanningDaysCsv, PlanningTimeWindows = s.PlanningTimeWindows, PlanningProgramsCsv = s.PlanningProgramsCsv, PlanningValidFrom = s.PlanningValidFrom, PlanningValidTo = s.PlanningValidTo, PlanningWeight = s.PlanningWeight, PlanningMinimumRestMinutes = s.PlanningMinimumRestMinutes, PlanningMaxPerHour = s.PlanningMaxPerHour, Genre = s.Genre, Language = s.Language, LanguageSource = s.LanguageSource, Year = s.Year, Bpm = s.Bpm, SoundCode = s.SoundCode, ArtistGroup = s.ArtistGroup, TitleGroup = s.TitleGroup, GainDb = s.GainDb, LoudnessLufs=s.LoudnessLufs, AudioPeakLinear=s.AudioPeakLinear, LoudnessAnalyzedUtc=s.LoudnessAnalyzedUtc, LoudnessSource=s.LoudnessSource, LoudnessNormalizationGainDb=s.LoudnessNormalizationGainDb, LoudnessNormalizationTargetLufs=s.LoudnessNormalizationTargetLufs, LoudnessNormalizationPeakLimited=s.LoudnessNormalizationPeakLimited, HookExportFileName=s.HookExportFileName, HookExportedUtc=s.HookExportedUtc, HookCacheKey=s.HookCacheKey, HookAnalysisMethod=s.HookAnalysisMethod, HookAnalysisScore=s.HookAnalysisScore, HookAnalyzedUtc=s.HookAnalyzedUtc, SpotifyId=s.SpotifyId, SpotifyUrl=s.SpotifyUrl, SpotifyAlbum=s.SpotifyAlbum, SpotifyReleaseDate=s.SpotifyReleaseDate, SpotifyPopularity=s.SpotifyPopularity, SpotifyIsrc=s.SpotifyIsrc, SpotifyExplicit=s.SpotifyExplicit, SpotifyImageUrl=s.SpotifyImageUrl, SpotifyGenres=s.SpotifyGenres, SpotifyTempo=s.SpotifyTempo, SpotifyEnergy=s.SpotifyEnergy, SpotifyLoudness=s.SpotifyLoudness, SpotifyMusicalKey=s.SpotifyMusicalKey, SpotifyCamelotKey=s.SpotifyCamelotKey, Isrc=s.Isrc, MusicBrainzId=s.MusicBrainzId, DiscogsReleaseId=s.DiscogsReleaseId, DiscogsLabel=s.DiscogsLabel, DiscogsCountry=s.DiscogsCountry, DiscogsGenres=s.DiscogsGenres, DiscogsStyles=s.DiscogsStyles, DiscogsFormat=s.DiscogsFormat, LastFmUrl=s.LastFmUrl, LastFmTags=s.LastFmTags, LastFmListeners=s.LastFmListeners, LastFmPlayCount=s.LastFmPlayCount, LastFmMatchStrategy=s.LastFmMatchStrategy, LastFmLookupStatus=s.LastFmLookupStatus, MusicBrainzLookupStatus=s.MusicBrainzLookupStatus, DiscogsLookupStatus=s.DiscogsLookupStatus, Markers = s.CueMarkers.ToList(), StationProfiles = s.StationProfiles.ToList(), Occurrences = s.Occurrences.ToList() }).ToList(), MusicBlocks = _musicBlocks.Select(x => new MusicBlockSave { Id = x.Id, Name = x.Name, StationName = x.StationName, Description = x.Description, Positions = x.Positions.ToList() }).ToList(), HourTemplates = _hourTemplates.Select(x => new HourTemplateSave { Id = x.Id, Name = x.Name, StationName = x.StationName, TargetDurationMinutes = x.TargetDurationMinutes, FillToTargetDuration = x.FillToTargetDuration, RepeatLastMusicBlock = x.RepeatLastMusicBlock, Elements = x.Elements.ToList() }).ToList(), RuleGroups = _ruleGroups.Select(SaveRuleGroup).ToList(), TothProfiles = _tothProfiles.ToList(), TuneProfiles = _tuneProfiles.ToList(), JingleProfiles = _jingleProfiles.ToList(), SeasonProfiles = _seasonProfiles.ToList(), IssueReports = _issueReports.ToList(), RankedLists = _rankedLists.Select(x => new RankedListSave { Id=x.Id, Name = x.Name, SourceFile = x.SourceFile, SheetName = x.SheetName, IsWeeklyChart=x.IsWeeklyChart, ChartName=x.ChartName, ChartYear=x.ChartYear, ChartWeek=x.ChartWeek, ChartSize=x.ChartSize, PreviousEditionId=x.PreviousEditionId, NumberJingleFolder=x.NumberJingleFolder, VariantPolicy=x.VariantPolicy, BroadcastDate=x.BroadcastDate, BroadcastEndDate=x.BroadcastEndDate, HookOverviewEnabled=x.HookOverviewEnabled, HookOverviewTriggerPositionsCsv=x.HookOverviewTriggerPositionsCsv, HookOverviewCount=x.HookOverviewCount, HookOverviewDirection=x.HookOverviewDirection, HookMaxSeconds=x.HookMaxSeconds, HookNumberJingleBeforeEach=x.HookNumberJingleBeforeEach, HookEffectArtist=x.HookEffectArtist, HookEffectTitle=x.HookEffectTitle, HookEffectFileName=x.HookEffectFileName, HookEffectLocalFileName=x.HookEffectLocalFileName, Entries = x.Entries.ToList() }).ToList() };
        // 1.5.29 FAST PLAYLIST LANE: publiceer de volledige planning als klein
        // achtergrondpakket nog vóór de zware .vmp-serialisatie klaar is. Hierdoor ziet
        // Playout One nieuwe uren en elke playlistwijziging vrijwel onmiddellijk.
        if (RemoteClientService1505.IsRemoteSession && !directServerClient1519)
            RemoteFastSync1529.QueuePlaylistSnapshot(m.SavedUtc, m.PlannedPlaylists);

        // 1.5.29 REMOTE FAST SYNC: the remote UI must never sit waiting while a 200-300 MB
        // JSON file is written. The immutable SaveModel is handed to a background serializer;
        // playlist-fast-sync above is already free to reach Playout One immediately.
        if (RemoteClientService1505.IsRemoteSession && !directServerClient1519)
        {
            QueueRemoteLocalProjectSnapshot1529(m, path);
            SaveLastProjectPath(path);
            _currentProjectPath = path;
            _assignmentScheduleDirty = false;
            _hourTemplatesDirty = false;
            _musicBlocksDirty = false;
            MarkProjectClean1515();
            var remoteSummary = $"{_hourTemplates.Count} uurtemplates • {_musicBlocks.Count} muziekblokken • {_assignments.Count} roosterregels • {_ruleGroups.Sum(CountRuleGroupsRecursive)} regelgroepen • {_rankedLists.Count} lijsten";
            StatusText.Text = showStatus
                ? $"Wijzigingen vastgelegd: {remoteSummary} • playlist-sync direct, projectbackup op achtergrond."
                : $"Wijzigingen gebundeld: {remoteSummary} • je kunt meteen verder werken.";
            return;
        }

        var tempPath = path + ".tmp";

        // Bewaar vóór iedere overschrijving de vorige geldige projectversie. Dit gebeurt
        // niet alleen meer bij afsluiten: ook de normale Opslaan-knop heeft dus altijd
        // een terugvalbestand in de map Backups.
        if (File.Exists(path) && (!RemoteClientService1505.IsRemoteSession || directServerClient1519)) CreateRollingProjectBackup(path);

        Directory.CreateDirectory(IOPath.GetDirectoryName(path) ?? AppStateFolder);

        // 1.5.23: serialize rechtstreeks naar disk. De oude code bouwde eerst één enorme
        // JSON-string in RAM en las die daarna nogmaals volledig in. Bij projecten van
        // honderden MB kon de client daardoor richting meerdere GB working set gaan.
        using (var output = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 1024 * 256, FileOptions.SequentialScan))
        {
            JsonSerializer.Serialize(output, m, CompactSaveJsonOptions);
            output.Flush(true);
        }

        if (new FileInfo(tempPath).Length <= 2)
            throw new InvalidDataException("De tijdelijke projectsave bevat geen geldige gegevens.");

        // 1.5.29: valideer lokale saves zonder een TWEEDE volledige SaveModel in RAM te bouwen.
        // System.Text.Json doorloopt nog steeds het volledige JSON-document en valideert de syntax,
        // maar onbekende grote arrays worden overgeslagen in plaats van gematerialiseerd.
        if (!RemoteClientService1505.IsRemoteSession)
        {
            using var verifyStream = new FileStream(tempPath, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 256, FileOptions.SequentialScan);
            var verify = JsonSerializer.Deserialize<ProjectIntegrityProbe1528>(verifyStream)
                         ?? throw new InvalidDataException("De tijdelijke projectsave kon niet opnieuw worden gelezen.");
            if (string.IsNullOrWhiteSpace(verify.SaveFormatVersion))
                throw new InvalidDataException("Controle van de projectsave mislukte: SaveFormatVersion ontbreekt.");
        }

        // 1.5.33: check again after serialization. A web save can happen while a large
        // Server Client snapshot is being written; in that race the temp file is discarded.
        if (directServerClient1519)
        {
            try { EnsureServerClientSaveIsCurrent1533(path); }
            catch { try { File.Delete(tempPath); } catch { } throw; }
        }
        File.Move(tempPath, path, true);
        if (directServerClient1519) CaptureServerClientProjectBaseline1533(path);

        // 1.5.29: een gewone remote client WACHT NIET meer op de internet-upload.
        // De lokale .vmp-cache is nu veilig; de Fast Sync-worker comprimeert en verstuurt
        // de nieuwste snapshot op de achtergrond. Nieuwe saves vervangen oudere wachtende
        // generaties (latest snapshot wins).
        if (RemoteClientService1505.IsRemoteSession && !directServerClient1519)
            RemoteFastSync1529.QueueProject(path);

        SaveLastProjectPath(path);

        _currentProjectPath = path;
        _assignmentScheduleDirty = false;
        _hourTemplatesDirty = false;
        _musicBlocksDirty = false;
        MarkProjectClean1515();

        var saveSummary = $"{_hourTemplates.Count} uurtemplates • {_musicBlocks.Count} muziekblokken • {_assignments.Count} roosterregels • {_ruleGroups.Sum(CountRuleGroupsRecursive)} regelgroepen • {_rankedLists.Count} lijsten";
        if (RemoteClientService1505.IsRemoteSession && !directServerClient1519)
        {
            StatusText.Text = showStatus
                ? $"Lokaal veilig opgeslagen: {saveSummary} • server-sync loopt op de achtergrond."
                : $"Lokale cache bijgewerkt: {saveSummary} • achtergrondsync ingepland.";
        }
        else
        {
            StatusText.Text = showStatus
                ? $"Alles opgeslagen: {saveSummary} • {path}"
                : $"Project automatisch opgeslagen: {saveSummary} • {path}";
        }
    }

    static int CountRuleGroupsRecursive(RuleTreeItem group)
        => 1 + group.Children.Sum(CountRuleGroupsRecursive);

    void CreateRollingProjectBackup(string projectPath)
    {
        if (!File.Exists(projectPath)) return;

        var backupFolder = ResolveRollingBackupFolder1503(projectPath);
        Directory.CreateDirectory(backupFolder);

        var baseName = IOPath.GetFileNameWithoutExtension(projectPath);
        var rollingBackup = IOPath.Combine(backupFolder, $"{baseName}_backup.vmp");
        var tempBackup = rollingBackup + ".tmp";

        // Eerst naar een tijdelijk bestand kopiëren en daarna atomair vervangen.
        // Zo blijft er altijd maximaal één geldige projectbackup over.
        File.Copy(projectPath, tempBackup, true);
        File.Move(tempBackup, rollingBackup, true);

        // Oude timestamp-backups van Rotation One opruimen. Andere bestanden in
        // de Backups-map worden bewust niet aangeraakt.
        foreach (var oldBackup in Directory.EnumerateFiles(backupFolder, $"{baseName}_*.vmp"))
        {
            if (oldBackup.Equals(rollingBackup, StringComparison.OrdinalIgnoreCase)) continue;
            var fileName = IOPath.GetFileNameWithoutExtension(oldBackup);
            if (Regex.IsMatch(fileName, $"^{Regex.Escape(baseName)}_\\d{{8}}_\\d{{6}}$", RegexOptions.IgnoreCase))
            {
                try { File.Delete(oldBackup); }
                catch { /* Een vergrendelde oude backup mag afsluiten niet blokkeren. */ }
            }
        }
    }

    async void CheckForUpdates1536_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!RemoteClientService1505.IsRemoteSession)
            {
                var selfUpdateDialog = new SelfUpdateWindow { Owner = this };
                selfUpdateDialog.ShowDialog();
                return;
            }

            var status = await ClientUpdateService1536.CheckNowAsync();
            if (status?.UpdateAvailable == true)
            {
                var dialog = new UpdateWindow1536(status) { Owner = this };
                dialog.ShowDialog();
                return;
            }

            var version = RemoteClientService1505.ClientVersion1536;
            MessageBox.Show($"Rotation One {version} is actueel. Er is geen nieuwere clientrelease op de server gepubliceerd.", "Rotation One Update", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Updatecontrole mislukt: " + ex.Message, "Rotation One Update", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        try { _hookPreviewPlayer.Stop(); _hookPreviewPlayer.Close(); } catch { }

        // 1.5.23: lokale profielgegevens mogen afsluiten NOOIT blokkeren. Een fout/alleen-lezen
        // cachepad is geen reden om de gebruiker vast te houden met "Access to the path is denied".
        try { SaveLocalMachineProfile1515(); } catch { }

        // 1.5.29: de gewone remote client heeft tijdens het werken nooit op uploads gewacht.
        // Bij afsluiten proberen we de laatste gecomprimeerde background sync nog netjes af te
        // ronden. Als de server weg is mag de gebruiker bewust kiezen om lokaal veilig af te sluiten.
        if (RemoteClientService1505.IsRemoteSession && !ServerClientMode1516.IsServerClient
            && !ServerClientMode1516.IsPlanningWorker && !ServerClientMode1516.IsPlanningHost)
        {
            if (!FlushRemoteFastSyncOnClose1529())
            {
                e.Cancel = true;
                return;
            }
        }

        // 1.5.23: gewone remote clients schrijven bij afsluiten nooit een volledig project terug.
        // De Server Client is anders: die werkt rechtstreeks op het lokale centrale .vmp en mag, net
        // zoals de vroegere lokale Rotation One, alleen wanneer er echt wijzigingen zijn lokaal autosaven.
        if ((!RemoteClientService1505.IsRemoteSession || ServerClientMode1516.IsServerClient)
            && !ServerClientMode1516.IsPlanningWorker && !ServerClientMode1516.IsPlanningHost)
        {
            try
            {
                var saveOnlyChanged = LocalProfileService1510.Current.SaveOnlyWhenProjectChanged;
                var hasLocalChanges1533 = HasUnsavedProjectChanges1515();
                var shouldSave = _settings.AutoSaveProjectOnClose
                    && !string.IsNullOrWhiteSpace(_currentProjectPath)
                    && !RemoteClientService1505.IsReadOnly
                    && !_suppressRemoteRelease1505
                    // 1.5.33: Server Client NEVER rewrites the central project merely because
                    // it is closing. With no local edits, web/server changes remain untouched.
                    && (ServerClientMode1516.IsServerClient ? hasLocalChanges1533 : (!saveOnlyChanged || hasLocalChanges1533));

                if (shouldSave)
                {
                    SaveSongIntelligenceSettings_Click(this, new RoutedEventArgs());
                    SaveProjectToPath(_currentProjectPath, false);
                }
            }
            catch (Exception ex)
            {
                var result = WpfMessageBox.Show("Automatisch opslaan bij afsluiten is mislukt:\n\n" + ex.Message + "\n\nToch afsluiten?", "Opslaan", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (result != MessageBoxResult.Yes) e.Cancel = true;
            }
        }

        if (!e.Cancel)
        {
            try { _bassDatabasePlayer.Dispose(); } catch { }
            try { _multitrackPreview.Dispose(); } catch { }
            if (!_suppressRemoteRelease1505) { try { RemoteClientService1505.ReleaseAsync().GetAwaiter().GetResult(); } catch { } }
        }
    }

    async void LoadProject_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new WpfOpenFileDialog { Filter = "Rotation One-project (*.vmp)|*.vmp" };
        if (dlg.ShowDialog() != true) return;
        await LoadProjectFromPath(dlg.FileName);
    }

    async Task LoadProjectFromPath(string path, bool fastCachedReopen1515 = false)
    {
        var loaded1515 = false;
        BeginProjectLoad1515(fastCachedReopen1515);
        try
        {
            StatusText.Text = "Projectcache wordt geopend…";
            Mouse.OverrideCursor = Cursors.Wait;
            // 1.5.29 SAFE RESTORE: behoud exact de bewezen 1.5.23 SaveModel-loader,
            // maar lees rechtstreeks vanaf FileStream. Hierdoor ontstaat geen extra UTF-16
            // stringkopie van een .vmp van honderden MB en blijven ALLE bestaande velden,
            // stations, songs, templates en playlists via dezelfde SaveModel-mapping lopen.
            var m = await Task.Run(() =>
            {
                using var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 256, FileOptions.SequentialScan);
                return JsonSerializer.Deserialize<SaveModel>(input);
            });
            if (m is null) throw new InvalidDataException("Het projectbestand kon niet worden gelezen.");
            m.Settings ??= new ProjectSettings();
            m.PathMappings ??= new(); m.LocalFolders ??= new(); m.Stations ??= new(); m.Songs ??= new(); m.Templates ??= new();
            m.MusicBlocks ??= new(); m.HourTemplates ??= new(); m.Assignments ??= new(); m.RuleGroups ??= new();
            m.TothProfiles ??= new(); m.TuneProfiles ??= new(); m.JingleProfiles ??= new(); m.SeasonProfiles ??= new(); m.IssueReports ??= new(); m.RankedLists ??= new(); m.PlaylistVersions ??= new(); m.Traffic ??= new(); m.PlannedPlaylists ??= new();
            DatabaseSongsGrid.ItemsSource = null;
            _songs.Clear(); _folders.Clear(); _stations.Clear(); _templates.Clear();
            _seasonProfiles.Clear(); _playlistVersions.Clear(); _traffic.Clear();
            _hours.Clear(); _periodPlans.Clear(); _periodPlansByStation.Clear();
            _settings = m.Settings; if (string.IsNullOrWhiteSpace(_settings.ProjectId)) _settings.ProjectId = Guid.NewGuid().ToString("N"); EnsureExternalSettings1504(); DatabasePathEdit.Text = _settings.DatabasePath; AdvertFolderEdit.Text = _settings.AdvertTpiFolder; RegionalFolderEdit.Text = _settings.RegionalPlayoutFolder; ExportFolderEdit.Text = _settings.ExportFolder; BoundaryMinuteEdit.Text = _settings.DefaultBoundaryMinute.ToString(); BoundaryCommandEdit.Text = _settings.BoundaryCommand; InitializePerformanceControls(); SpotifyClientIdEdit.Text = _settings.SpotifyClientId; SpotifyClientSecretEdit.Password = _settings.SpotifyClientSecret; MusicBrainzContactEdit.Text = _settings.MusicBrainzContact; DiscogsTokenEdit.Password = _settings.DiscogsToken; LastFmApiKeyEdit.Text = _settings.LastFmApiKey; LastFmSharedSecretEdit.Password = _settings.LastFmSharedSecret; AutoOpenLastProjectCheck.IsChecked = _settings.AutoOpenLastProject; AutoSaveProjectOnCloseCheck.IsChecked = _settings.AutoSaveProjectOnClose; BackupProjectOnCloseCheck.IsChecked = _settings.BackupProjectOnClose; ExportPeriodStartPicker.SelectedDate = _settings.MairListExportPeriodStart ?? PlanningDate.Date; ExportPeriodEndPicker.SelectedDate = _settings.MairListExportPeriodEnd ?? _settings.MairListExportPeriodStart ?? PlanningDate.Date; ApprovalPeriodStartPicker.SelectedDate = PeriodStartPicker.SelectedDate ?? PlanningDate.Date; ApprovalPeriodEndPicker.SelectedDate = PeriodEndPicker.SelectedDate ?? PlanningDate.Date; ExportApprovedOnlyCheck.IsChecked = _settings.MairListExportApprovedOnly; if (!string.IsNullOrWhiteSpace(_settings.AutomaticBackupFolder)) BackupFolderEdit.Text = _settings.AutomaticBackupFolder;
            var projectMappings1515 = (m.PathMappings.Count > 0 ? m.PathMappings : m.Settings.PathMappings).ToList();
            CaptureCentralMachineSpecificSettings1515(m.Settings, projectMappings1515);
            _pathMappings.Clear(); foreach (var pm in projectMappings1515) _pathMappings.Add(pm);
            if (RemoteClientService1505.IsRemoteSession) ApplyLocalMachineProfile1515();
            foreach (var folder in m.LocalFolders) if (!_folders.Any(x => x.Id == folder.Id)) _folders.Add(folder);
            foreach (var template in m.Templates) _templates.Add(template);
            foreach (var savedStation in m.Stations)
            {
                var existingStation = _stations.FirstOrDefault(x => x.Id == savedStation.Id || x.Name.Equals(savedStation.Name, StringComparison.OrdinalIgnoreCase));
                if (existingStation is null) _stations.Add(savedStation);
                else
                {
                    existingStation.Code=savedStation.Code; existingStation.Description=savedStation.Description; existingStation.IsLocal=savedStation.IsLocal;
                    existingStation.DefaultTargetRotationMinutes=savedStation.DefaultTargetRotationMinutes; existingStation.DefaultMinimumRotationMinutes=savedStation.DefaultMinimumRotationMinutes;
                    existingStation.DefaultMaximumRotationMinutes=savedStation.DefaultMaximumRotationMinutes; existingStation.SameHourProtectionDays=savedStation.SameHourProtectionDays;
                    existingStation.SameHourToleranceMinutes=savedStation.SameHourToleranceMinutes; existingStation.RotationRandomnessPercent=savedStation.RotationRandomnessPercent;
                    existingStation.BalancedRotationEnabled=savedStation.BalancedRotationEnabled;
                    existingStation.AdvertTpiFolder=savedStation.AdvertTpiFolder ?? "";
                    existingStation.AdvertisingPubInReference=savedStation.AdvertisingPubInReference ?? "";
                    existingStation.AdvertisingPubOutReference=savedStation.AdvertisingPubOutReference ?? "";
                }
            }
            RefreshStationSelectors();
            RefreshAdvertisingStationUi();
            RefreshIssueStationChoices184();
            foreach (var season in m.SeasonProfiles) _seasonProfiles.Add(season);
            SeasonProfilesList.Items.Refresh();
            RefreshSeasonPreview182();
            LoadIssueReports184(m.IssueReports);
            StatusText.Text = $"Projectcache: {m.Songs.Count:N0} items worden voorbereid…";
            await Dispatcher.Yield(DispatcherPriority.Background);
            var target1515 = _settings.LoudnessTargetLufs; var maxBoost1515 = _settings.LoudnessMaximumBoostDb; var peak1515 = _settings.LoudnessPeakCeilingDbfs;
            var preparedSongs1515 = await Task.Run(() => m.Songs.Select(ss => BuildSongFromSave1515(ss, target1515, maxBoost1515, peak1515)).ToList());
            foreach (var song1515 in preparedSongs1515) _songs.Add(song1515);
            // Op een ongewijzigde remote cache vermijden we filesystemmigraties die bij 20k+ items
            // onnodig veel I/O kunnen veroorzaken. Padvertalingen van deze pc worden wel toegepast.
            var asciiMigration = fastCachedReopen1515 ? (ImportedSongs: 0, Hooks: 0) : MigrateOwnedExportAudioNamesToAscii();
            ApplyPathMappingsToAllSongs(false, false, false);
            RebuildDatabaseIndexes();
            RefreshFolderTree();
            DatabaseSongsGrid.ItemsSource = _songs;
            _musicBlocks.Clear(); foreach (var b in m.MusicBlocks) { var x = new MusicBlockTemplate { Id = b.Id != 0 ? b.Id : -DateTime.Now.Ticks, Name = b.Name, StationName = b.StationName, Description = b.Description }; foreach (var p in b.Positions ?? new()) x.Positions.Add(p); _musicBlocks.Add(x); }
            _hourTemplates.Clear(); foreach (var h in m.HourTemplates) { var isLegacyHourTemplate = h.TargetDurationMinutes <= 0; var x = new HourTemplateModel { Id = h.Id != 0 ? h.Id : -DateTime.Now.Ticks, Name = h.Name, StationName = h.StationName, TargetDurationMinutes = isLegacyHourTemplate ? 60 : Math.Clamp(h.TargetDurationMinutes, 1, 120), FillToTargetDuration = isLegacyHourTemplate ? true : h.FillToTargetDuration, RepeatLastMusicBlock = isLegacyHourTemplate ? true : h.RepeatLastMusicBlock }; foreach (var el in h.Elements ?? new()) {
                    if (el.Type.Equals("Muziekblok", StringComparison.OrdinalIgnoreCase))
                    {
                        var parsedBlock = ParseExplicitBlockNumber(el.Reference);
                        if (parsedBlock > 0) el.MusicBlockNumber = Math.Clamp(parsedBlock, 1, 20);
                        el.Reference = $"Muziekblok {Math.Clamp(el.MusicBlockNumber <= 0 ? 1 : el.MusicBlockNumber, 1, 20)}";
                    }
                    else if (el.Type.Equals("Advertising", StringComparison.OrdinalIgnoreCase))
                    {
                        el.AdvertisingBlock = ResolveAdvertisingBlockNumber(el);
                        el.Reference = $"Advertising blok {el.AdvertisingBlock}";
                    }
                    x.Elements.Add(el);
                } RenumberHourElements(x); _hourTemplates.Add(x); }
            _assignments.Clear(); foreach (var a in m.Assignments) _assignments.Add(a); _assignmentScheduleDirty = false; _hourTemplatesDirty = false; _musicBlocksDirty = false; _ruleGroups.Clear(); foreach (var g in m.RuleGroups) _ruleGroups.Add(LoadRuleGroup(g)); MigrateRuleStationLinks170(); foreach (var station in _stations) EnsureStationRuleRoot170(station); RefreshRuleStationSelectors170(CurrentStation); _tothProfiles.Clear(); foreach(var t in m.TothProfiles) _tothProfiles.Add(t); _tuneProfiles.Clear(); foreach(var t in m.TuneProfiles) _tuneProfiles.Add(t); _jingleProfiles.Clear(); foreach(var j in m.JingleProfiles) _jingleProfiles.Add(j); _rankedLists.Clear(); foreach (var saved in m.RankedLists) { saved.Entries ??= new(); var list = new RankedList { Id=saved.Id == Guid.Empty ? Guid.NewGuid() : saved.Id, Name = saved.Name, SourceFile = saved.SourceFile, SheetName = saved.SheetName, IsWeeklyChart=saved.IsWeeklyChart, ChartName=string.IsNullOrWhiteSpace(saved.ChartName) ? "Top 50" : saved.ChartName, ChartYear=saved.ChartYear > 0 ? saved.ChartYear : DateTime.Today.Year, ChartWeek=saved.ChartWeek > 0 ? saved.ChartWeek : ISOWeek.GetWeekOfYear(DateTime.Today), ChartSize=saved.ChartSize > 0 ? saved.ChartSize : Math.Max(1, saved.Entries.Count), PreviousEditionId=saved.PreviousEditionId, NumberJingleFolder=saved.NumberJingleFolder ?? "", VariantPolicy=string.IsNullOrWhiteSpace(saved.VariantPolicy) ? "Waarschuwen" : saved.VariantPolicy, BroadcastDate=saved.BroadcastDate, BroadcastEndDate=saved.BroadcastEndDate, HookOverviewEnabled=saved.HookOverviewEnabled, HookOverviewTriggerPositionsCsv=string.IsNullOrWhiteSpace(saved.HookOverviewTriggerPositionsCsv) ? "10" : saved.HookOverviewTriggerPositionsCsv, HookOverviewCount=saved.HookOverviewCount > 0 ? saved.HookOverviewCount : 10, HookOverviewDirection=string.IsNullOrWhiteSpace(saved.HookOverviewDirection) ? "Afgelopen" : saved.HookOverviewDirection, HookMaxSeconds=saved.HookMaxSeconds > 0 ? Math.Clamp(saved.HookMaxSeconds, 1, 10) : 10, HookNumberJingleBeforeEach=saved.HookNumberJingleBeforeEach, HookEffectArtist=saved.HookEffectArtist ?? "", HookEffectTitle=saved.HookEffectTitle ?? "", HookEffectFileName=saved.HookEffectFileName ?? "", HookEffectLocalFileName=saved.HookEffectLocalFileName ?? "" }; foreach (var entry in saved.Entries) list.Entries.Add(entry); _rankedLists.Add(list); }
            // 1.4.33: migreer oude hitlijstlinks éénmalig van technische IDs naar stabiele songkenmerken.
            if (!fastCachedReopen1515)
            {
                MigrateLegacyRankingLinksFromCurrentLibrary();
                RepairRankingLinksAfterLibraryChange(false);
            }
            // 1.4.69: lijstweek-edities zijn virtuele databasefolders en moeten na
            // het laden van RankedLists meteen in de linker databaseboom verschijnen.
            RefreshFolderTree();
            RefreshRankingFolderTree();
            ApplyRankingFolderFilter();
            RefreshJingleFolderTree();
            ApplyJingleFolderFilter();
            foreach (var version in m.PlaylistVersions) _playlistVersions.Add(version);
            foreach (var trafficItem in m.Traffic) _traffic.Add(LoadPlaylistItem(trafficItem));
            RefreshTrafficGridForStation();
            RestoreSavedPlanning(m.PlannedPlaylists);
            NormalizeAdvertisingBlocksInSavedPlanning();
            RefreshExternalItemsUi1504();
            RefreshStationScopedViews(); RefreshRulesTree(); RefreshTemplateChoices(); BuildDay();
            if (_seasonProfiles.Count > 0 && SeasonProfilesList.SelectedItem is null) SeasonProfilesList.SelectedIndex = 0;
            RefreshSeasonPreview182();
            _settings.AutoRefreshDatabaseOnOpen = false;
            if (_settings.DatabaseCacheSongCount <= 0) _settings.DatabaseCacheSongCount = _songs.Count;
            if (_settings.DatabaseCacheFolderCount <= 0) _settings.DatabaseCacheFolderCount = _folders.Count;
            if (_settings.DatabaseCacheStationCount <= 0) _settings.DatabaseCacheStationCount = _stations.Count;
            UpdateDatabaseCacheStatus();
            var loadedPlannedDays = _periodPlansByStation.Values.Sum(x => x.Count);
            var loadedPlannedItems = _periodPlansByStation.Values.SelectMany(x => x.Values).SelectMany(x => x).Sum(h => h.Items.Count);
            loaded1515 = true;
            StatusText.Text = $"Projectcache geladen in {_projectLoadStopwatch1515.Elapsed.TotalSeconds:0.0}s: {_songs.Count} items, {_folders.Count} mappen, {_stations.Count} stations en {loadedPlannedDays} geplande dagen ({loadedPlannedItems} playlistitems)."
                + (fastCachedReopen1515 ? " Snelle herstart: ongewijzigde servercache; zware migraties overgeslagen." : "")
                + (asciiMigration.ImportedSongs + asciiMigration.Hooks > 0 ? $" ASCII-bestandsnamen hersteld: {asciiMigration.ImportedSongs} lokale song(s), {asciiMigration.Hooks} hook(s)." : "");
        }
        catch (Exception ex) { WpfMessageBox.Show(ex.Message, "Project openen", MessageBoxButton.OK, MessageBoxImage.Error); }
        finally { Mouse.OverrideCursor = null; }
    
        if (File.Exists(path))
        {
            _currentProjectPath = path;
            SaveLastProjectPath(path);
            if (ServerClientMode1516.IsServerClient) CaptureServerClientProjectBaseline1533(path);
        }
        if (string.IsNullOrWhiteSpace(_settings.PreferredProjectFolder) && !string.IsNullOrWhiteSpace(_currentProjectPath))
            _settings.PreferredProjectFolder = IOPath.GetDirectoryName(_currentProjectPath) ?? "";
        RefreshStorageSettings1503();
        // 1.5.01: pas na een volledig geladen project kan een onderbroken hookjob
        // veilig aan de juiste song-ID's worden gekoppeld.
        TryOfferHookResume1501();
        EndProjectLoad1515(loaded1515);
    }

    static string AppStateFolder => IOPath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VersuzMusicPlanner");
    static string LastProjectStateFile => IOPath.Combine(AppStateFolder, "lastproject.txt");
    static void SaveLastProjectPath(string path)
    {
        Directory.CreateDirectory(AppStateFolder);
        File.WriteAllText(LastProjectStateFile, path);
    }
    async void TryOpenLastProject()
    {
        try
        {
            if (RemoteClientService1505.IsRemoteSession)
            {
                OpenRemoteProject1505();
                return;
            }
            if (!_settings.AutoOpenLastProject || !File.Exists(LastProjectStateFile)) return;
            var path = File.ReadAllText(LastProjectStateFile).Trim();
            if (File.Exists(path)) await LoadProjectFromPath(path);
        }
        catch (Exception ex) { StatusText.Text = "Laatste project kon niet automatisch openen: " + ex.Message; }
    }

}

using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using VersuzMusicPlanner.Models;
using VersuzMusicPlanner.Services;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    readonly ConcurrentDictionary<string, Task> _serverPlanningTrackers1516 = new(StringComparer.OrdinalIgnoreCase);

    async Task<bool> QueueServerPlanning1516Async(string kind, DateTime startDate, DateTime endDate, int startHour = 0, int endHour = 23, IEnumerable<string>? stations = null)
    {
        if (!RemoteClientService1505.IsRemoteSession || ServerClientMode1516.IsPlanningWorker) return false;
        try
        {
            // 1.5.29: normale bewerkingen synchroniseren non-blocking. Alleen een actie die
            // serverstate absoluut nodig heeft (zoals plannen) wacht bewust op de laatste sync.
            if (!RemoteClientService1505.IsReadOnly && !string.IsNullOrWhiteSpace(_currentProjectPath))
            {
                StatusText.Text = "Laatste wijzigingen afronden vóór serverplanning…";
                await FlushRemoteFastSyncBeforeServerOperation1529Async();
            }
            var stationList = (stations ?? Array.Empty<string>()).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var request = new ServerPlanningJobRequest1516
            {
                Kind = kind,
                Station = CurrentStation,
                Stations = stationList,
                StartDate = startDate.Date,
                EndDate = endDate.Date,
                StartHour = Math.Clamp(startHour, 0, 23),
                EndHour = Math.Clamp(endHour, 0, 23),
                ReplaceExisting = true,
                RequestedBy = _currentUser.UserName
            };
            StatusText.Text = $"Planning naar server sturen • {kind}…";
            var job = await RemoteClientService1505.EnqueuePlanningJob1516Async(request);
            StatusText.Text = $"SERVER JOB {job.Id[..Math.Min(8, job.Id.Length)]} in wachtrij • actuele projectsnapshot wordt bij start vastgelegd • je kunt Rotation One blijven gebruiken.";
            _serverPlanningTrackers1516.TryAdd(job.Id, TrackServerPlanning1516Async(job.Id));
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Serverplanning", MessageBoxButton.OK, MessageBoxImage.Error);
            StatusText.Text = "Serverplanning kon niet worden gestart.";
            return true; // remote planning mag nooit terugvallen naar zware clientplanning
        }
    }

    async Task TrackServerPlanning1516Async(string jobId)
    {
        try
        {
            while (RemoteClientService1505.IsRemoteSession)
            {
                await Task.Delay(1200);
                var job = await RemoteClientService1505.GetPlanningJob1516Async(jobId);
                if (job is null) return;
                ServerProjectState1534? projectState = null;
                try { projectState = await RemoteClientService1505.GetProjectState1534Async(); } catch { }

                var shortId = job.Id[..Math.Min(8, job.Id.Length)];
                var projectChangedNow = job.Status == "Running" && !string.IsNullOrWhiteSpace(job.SnapshotRevision)
                    && !string.IsNullOrWhiteSpace(projectState?.Revision)
                    && !string.Equals(job.SnapshotRevision, projectState.Revision, StringComparison.OrdinalIgnoreCase);
                var liveProjectText = projectChangedNow
                    ? $" • centraal project nu {ShortPlanningRevision1534(projectState?.Revision)} (gewijzigd; job blijft op snapshot)"
                    : "";
                await Dispatcher.InvokeAsync(() =>
                {
                    StatusText.Text = $"SERVER JOB {shortId} • {job.ProgressPercent}% • snapshot {ShortPlanningRevision1534(job.SnapshotRevision)}{liveProjectText} • {job.Detail}";
                    PlanningProgressBar.Visibility = Visibility.Visible;
                    PlanningProgressBar.Value = job.ProgressPercent;
                });

                if (job.Status is not ("Completed" or "Failed" or "Cancelled")) continue;

                await Dispatcher.InvokeAsync(() => PlanningProgressBar.Visibility = Visibility.Collapsed);
                if (job.Status == "Completed")
                {
                    var hasUnsaved = await Dispatcher.InvokeAsync(HasUnsavedProjectChanges1515).Task;
                    if (!hasUnsaved)
                    {
                        // 1.5.22: NOOIT meer het volledige .vmp downloaden/deserialiseren na één gepland uur.
                        // De server geeft alleen de uren van deze job terug en we voegen die in de actieve
                        // planningcache in. Daardoor blijft zowel remote als Server Client direct bedienbaar.
                        try
                        {
                            var refresh = await RemoteClientService1505.GetPlanningRefresh1519Async(job.Id);
                            await Dispatcher.InvokeAsync(() =>
                            {
                                ApplyServerPlanningRefresh1519(refresh);
                                var conflict = job.SkippedConflictHours > 0 ? $" • {job.SkippedConflictHours} gelijktijdig gewijzigd(e) uur/uren NIET overschreven" : "";
                                var changed = job.ProjectChangedDuringPlanning ? " • project werd tijdens planning verder gewijzigd" : "";
                                StatusText.Text = $"SERVERPLANNING KLAAR • snapshot {ShortPlanningRevision1534(job.SnapshotRevision)} • {refresh.Hours.Count} uur compact vernieuwd{changed}{conflict} • {job.Detail}";
                            });
                        }
                        catch (Exception ex)
                        {
                            await Dispatcher.InvokeAsync(() => StatusText.Text = "Serverplanning klaar; compacte playlistrefresh mislukte: " + ex.Message);
                        }
                    }
                    else
                    {
                        await Dispatcher.InvokeAsync(() => StatusText.Text = "Serverplanning klaar • lokaal zijn nog onopgeslagen wijzigingen, daarom is de compacte playlistrefresh uitgesteld.");
                    }
                }
                else
                {
                    await Dispatcher.InvokeAsync(() => StatusText.Text = $"SERVERPLANNING {job.Status.ToUpperInvariant()} • {job.Error} {job.Detail}".Trim());
                }
                return;
            }
        }
        catch (Exception ex)
        {
            await Dispatcher.InvokeAsync(() => StatusText.Text = "Planningstatus tijdelijk niet beschikbaar: " + ex.Message);
        }
        finally { _serverPlanningTrackers1516.TryRemove(jobId, out _); }
    }

    static string ShortPlanningRevision1534(string? value)
    {
        var text = (value ?? "").Trim();
        if (text.Length == 0) return "—";
        return text.Length <= 12 ? text : text[..12];
    }

    void ApplyServerPlanningRefresh1519(ServerPlanningRefresh1519 refresh)
    {
        if (refresh?.Hours is null || refresh.Hours.Count == 0) return;
        var selectedHour = HoursGrid.SelectedItem is HourBlock selected ? selected.HourStart.Hour : -1;
        SaveActiveStationPlanningContext();

        foreach (var group in refresh.Hours.GroupBy(x => x.Station ?? "", StringComparer.OrdinalIgnoreCase))
        {
            var station = group.Key;
            if (string.IsNullOrWhiteSpace(station)) continue;
            if (!_periodPlansByStation.TryGetValue(station, out var days))
                _periodPlansByStation[station] = days = new Dictionary<DateTime, List<HourBlock>>();

            foreach (var dayGroup in group.GroupBy(x => x.HourStart.Date))
            {
                if (!days.TryGetValue(dayGroup.Key, out var dayHours)) dayHours = new List<HourBlock>();
                foreach (var row in dayGroup)
                {
                    dayHours.RemoveAll(x => x.HourStart.Hour == row.HourStart.Hour);
                    dayHours.Add(ConvertServerHour1519(row));
                }
                days[dayGroup.Key] = dayHours.OrderBy(x => x.HourStart).ToList();
            }
        }

        RestoreStationPlanningContext(CurrentStation);
        if (_periodPlans.TryGetValue(PlanningDate.Date, out var activeDay))
        {
            _hours.Clear();
            foreach (var hour in activeDay.OrderBy(x => x.HourStart)) _hours.Add(CloneHour(hour));
            var nextIndex = selectedHour >= 0 ? _hours.ToList().FindIndex(x => x.HourStart.Hour == selectedHour) : -1;
            HoursGrid.SelectedIndex = nextIndex >= 0 ? nextIndex : (_hours.Count > 0 ? 0 : -1);
            if (HoursGrid.SelectedItem is HourBlock h)
            {
                PlaylistGrid.ItemsSource = h.Items;
                MixPlaylistGrid.ItemsSource = h.Items;
                DjPlaylistGrid.ItemsSource = h.Items;
            }
        }
        RefreshPlaylistCoverage196();
        // De wijziging kwam van de centrale server en is dus al opgeslagen. Zorg dat de volgende
        // planningjob niet eerst opnieuw een volledige 250+ MB projectsave uitvoert.
        MarkProjectClean1515();
    }

    static HourBlock ConvertServerHour1519(ServerPlanningHour1519 row)
    {
        var hour = new HourBlock
        {
            HourStart = row.HourStart,
            Station = row.Station ?? "",
            TemplateName = row.TemplateName ?? "",
            MusicTemplateName = row.MusicTemplateName ?? "",
            TransitionTemplateName = row.TransitionTemplateName ?? "",
            BoundaryMinute = row.BoundaryMinute,
            ForceNextHour = row.ForceNextHour,
            Command = row.Command ?? "NEXT HOUR"
        };
        foreach (var x in row.Items ?? new List<ServerPlanningItem1519>())
        {
            hour.Items.Add(new PlaylistItem
            {
                SongId=x.SongId, Start=x.Start, Type=x.Type??"Muziek", Artist=x.Artist??"", Title=x.Title??"", Category=x.Category??"", Station=x.Station??row.Station??"", Source=x.Source??"Planner", FileName=x.FileName??"",
                TrafficBlockNumber=x.TrafficBlockNumber, TemplateAdvertisingBlockNumber=x.TemplateAdvertisingBlockNumber, TrafficBlockStart=x.TrafficBlockStart, TrafficSourceFile=x.TrafficSourceFile??"", Duration=TimeSpan.FromSeconds(Math.Max(0,x.DurationSeconds)), Locked=x.Locked,
                Notes=x.Notes??"", PresenterText=x.PresenterText??"", DjNotes=x.DjNotes??"", IntroText=x.IntroText??"", OutroText=x.OutroText??"", ListName=x.ListName??"", ListKey=x.ListKey, ListOrder=x.ListOrder, IsListItem=x.IsListItem,
                FadeInSeconds=x.FadeInSeconds, FadeOutSeconds=x.FadeOutSeconds, OverlapSeconds=x.OverlapSeconds, StartNextOffsetSeconds=x.StartNextOffsetSeconds, GainDb=x.GainDb, Muted=x.Muted, Solo=x.Solo, IsSweeper=x.IsSweeper, SweeperDuckDb=x.SweeperDuckDb, SweeperBedOffsetSeconds=x.SweeperBedOffsetSeconds, TransitionCurve=x.TransitionCurve??"Lineair",
                IsPlanningError=x.IsPlanningError, ErrorReason=x.ErrorReason??"", ErrorLocation=x.ErrorLocation??"", PlanningBlockName=x.PlanningBlockName??"", PlanningBlockNumber=x.PlanningBlockNumber, PlanningPositionOrder=x.PlanningPositionOrder, PlanningIncludeFolders=x.PlanningIncludeFolders??"", PlanningContext=x.PlanningContext??"",
                ExternalProfileId=x.ExternalProfileId??"", ExternalKind=x.ExternalKind??"", ExternalStatus=x.ExternalStatus??"", ExternalSourceFolder=x.ExternalSourceFolder??"", ExternalFilePattern=x.ExternalFilePattern??"", ExternalUseNewestFile=x.ExternalUseNewestFile, ExternalResolveAtPlayout=x.ExternalResolveAtPlayout, ExternalMaxAgeMinutes=x.ExternalMaxAgeMinutes, ExternalPreloadMinutes=x.ExternalPreloadMinutes, ExternalPollSeconds=x.ExternalPollSeconds,
                ExternalFallbackMode=x.ExternalFallbackMode??"", ExternalFallbackFileName=x.ExternalFallbackFileName??"", ExternalDjName=x.ExternalDjName??"", ExternalRdsText=x.ExternalRdsText??"", ExternalTargetDate=x.ExternalTargetDate, ExternalExpectedDurationSeconds=x.ExternalExpectedDurationSeconds
            });
        }
        return hour;
    }

}

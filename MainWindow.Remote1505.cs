using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using VersuzMusicPlanner.Models;
using VersuzMusicPlanner.Services;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    readonly DispatcherTimer _remoteHeartbeat1505 = new() { Interval = TimeSpan.FromSeconds(30) };
    bool _remoteProjectOpening1505;
    bool _suppressRemoteRelease1505;

    void InitializeRemoteClient1505()
    {
        InitializeRemoteFastSync1529();
        if (!RemoteClientService1505.IsRemoteSession)
        {
            if (!ServerClientMode1516.IsPlanningWorker && !ServerClientMode1516.IsPlanningHost)
                Dispatcher.BeginInvoke(new Action(TryOpenLastProject), DispatcherPriority.Background);
            return;
        }

        Title = ServerClientMode1516.IsServerClient
            ? $"{AppVersion1544.ProductLabel} – SERVER CLIENT – LOKAAL PROJECT – {RemoteClientService1505.ServerAddress}" + (RemoteClientService1505.IsReadOnly ? " – ALLEEN LEZEN" : "")
            : $"{AppVersion1544.ProductLabel} – {RemoteClientService1505.ServerAddress}" + (RemoteClientService1505.IsReadOnly ? " – ALLEEN LEZEN" : " – SERVER");
        _remoteHeartbeat1505.Tick += async (_, _) =>
        {
            if (!RemoteClientService1505.HasEditLock) return;
            var ok = await RemoteClientService1505.HeartbeatAsync();
            if (!ok)
            {
                Title = $"{AppVersion1544.ProductLabel} – {RemoteClientService1505.ServerAddress} – LOCK VERLOREN / ALLEEN LEZEN";
                StatusText.Text = "Serververbinding is actief, maar de schrijflock is verloren. Sla niet lokaal verder; meld opnieuw aan om een nieuwe lock te krijgen.";
            }
        };
        _remoteHeartbeat1505.Start();
        if (ServerClientMode1516.IsServerClient)
            Dispatcher.BeginInvoke(new Action(OpenServerLocalProject1519), DispatcherPriority.Background);
        else
            Dispatcher.BeginInvoke(new Action(OpenRemoteProject1505), DispatcherPriority.Background);
    }


    async void OpenServerLocalProject1519()
    {
        if (_remoteProjectOpening1505) return;
        _remoteProjectOpening1505 = true;
        try
        {
            var path = ServerClientMode1516.ProjectPath;
            if (string.IsNullOrWhiteSpace(path))
                throw new InvalidOperationException("ProjectPath ontbreekt in serverconfig.json.");
            if (!File.Exists(path))
                throw new FileNotFoundException("Het centrale Rotation One-project bestaat niet op deze server.", path);

            StatusText.Text = "SERVER CLIENT • centraal .vmp rechtstreeks lokaal openen…";
            await LoadProjectFromPath(path, fastCachedReopen1515: false);
            StatusText.Text = RemoteClientService1505.IsReadOnly
                ? $"SERVER CLIENT • lokaal project geopend in alleen-lezen-modus • {path}"
                : $"SERVER CLIENT • lokaal project rechtstreeks geopend • geen download/cache/upload • {path}";
        }
        catch (Exception ex)
        {
            StatusText.Text = "Server Client kon het lokale centrale project niet openen: " + ex.Message;
            MessageBox.Show(
                "De Server Client is verbonden met Rotation One Server, maar het centrale project kon niet rechtstreeks lokaal worden geopend.\n\n" +
                ex.Message + "\n\nControleer ProjectPath in serverconfig.json.",
                "Rotation One Server Client", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally { _remoteProjectOpening1505 = false; }
    }

    async void OpenRemoteProject1505()
    {
        if (_remoteProjectOpening1505) return;
        _remoteProjectOpening1505 = true;
        try
        {
            StatusText.Text = "Centraal Rotation One-project wordt via de server geladen…";
            var path = await RemoteClientService1505.DownloadProjectIfChangedAsync();
            var fastReopen1515 = RemoteClientService1505.LastProjectLoadUsedCache && LocalProfileService1510.Current.FastRemoteOpen;
            await LoadProjectFromPath(path, fastReopen1515);
            var source = RemoteClientService1505.LastProjectLoadUsedCache ? "lokale profielcache (project ongewijzigd)" : "serverdownload";
            StatusText.Text = RemoteClientService1505.IsReadOnly
                ? $"Centraal project geopend via {source} in alleen-lezen-modus • editor: {RemoteClientService1505.LockOwner} op {RemoteClientService1505.LockClientName}."
                : $"Centraal project geopend via {source} • server {RemoteClientService1505.ServerAddress} • schrijflock actief.";
        }
        catch (Exception ex)
        {
            StatusText.Text = "Centraal project kon niet worden geopend: " + ex.Message;
            MessageBox.Show(
                "De verbinding met Rotation One Server is gelukt, maar het centrale project kon niet worden geopend.\n\n" +
                ex.Message + "\n\nControleer ProjectPath in serverconfig.json en zorg dat daar een bestaand .vmp-bestand staat.",
                "Rotation One Server",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
        finally { _remoteProjectOpening1505 = false; }
    }

    string RemoteServerSongPath1505(Song? song)
    {
        if (song is null) return "";
        if (!string.IsNullOrWhiteSpace(song.ServerFileName)) return song.ServerFileName;
        // Voor oude projecten zonder ServerFileName stuurt de client bewust eerst het
        // originele bronpad. RotationOne.Server 1.5.29 kan dat via servermappings oplossen.
        if (!string.IsNullOrWhiteSpace(song.FileName)) return song.FileName;
        if (!string.IsNullOrWhiteSpace(song.ManualLocalFileName)) return song.ManualLocalFileName;
        return song.LocalFileName ?? "";
    }

    string ResolveAuditionAudioPath1505(Song? song)
    {
        var local = ResolveSongAudioPath(song);
        if ((!RemoteClientService1505.IsRemoteSession || LocalProfileService1510.Current.PreferLocalAudioWhenAvailable)
            && !string.IsNullOrWhiteSpace(local) && File.Exists(local)) return local;
        if (!RemoteClientService1505.IsRemoteSession) return local;
        var serverPath = RemoteServerSongPath1505(song);
        if (string.IsNullOrWhiteSpace(serverPath)) return local;
        StatusText.Text = "Audio wordt vanaf Rotation One Server naar de lokale luistercache gehaald…";
        return RemoteClientService1505.GetAuditionAudioPath(serverPath);
    }

    async Task<string> ResolveAuditionAudioPathAsync1505(Song? song)
    {
        var local = ResolveSongAudioPath(song);
        if ((!RemoteClientService1505.IsRemoteSession || LocalProfileService1510.Current.PreferLocalAudioWhenAvailable)
            && !string.IsNullOrWhiteSpace(local) && File.Exists(local)) return local;
        if (!RemoteClientService1505.IsRemoteSession) return local;
        var serverPath = RemoteServerSongPath1505(song);
        if (string.IsNullOrWhiteSpace(serverPath)) return local;
        return await RemoteClientService1505.GetAuditionAudioPathAsync(serverPath);
    }
}

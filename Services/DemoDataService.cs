using System.Collections.ObjectModel;
using VersuzMusicPlanner.Models;
namespace VersuzMusicPlanner.Services;
public static class DemoDataService
{
    public static ObservableCollection<Song> CreateSongs()
    {
        var names = new[] {
            ("Bausa","Magnetic","TOPAA",3,18),("Calvin Harris & Jazzy","Satisfy","TOPAA",4,12),
            ("ANOTR","Talk To You","TOPAE",4,22),("Shakira & Burna Boy","Dai Dai","TOPAE",5,6),
            ("Martin Garrix & Ed Sheeran","Repeat It","Current B",4,35),("Prospa","Free Your Mind","Recurrent",5,48),
            ("Energy 52","Café Del Mar","Classic",4,0),("ATB","9 PM (Till I Come)","Classic",4,14),
            ("Hugel","Movin To The Sun","TOPAA",5,2),("Bebe Rexha","Sad Girls","Current B",3,40)
        };
        var now = DateTime.Today.AddHours(13);
        var songs = new ObservableCollection<Song>();
        long id = 1000;
        foreach (var n in names)
        {
            var song = new Song { Id=id++, Artist=n.Item1, Title=n.Item2, Category=n.Item3, Energy=n.Item4, Duration=TimeSpan.FromSeconds(185+n.Item5), FileName=$@"C:\RADIOCNO\Music\{n.Item1} - {n.Item2}.mp3" };
            song.Occurrences.Add(new PlayOccurrence { When=now.AddHours(-2).AddMinutes(n.Item5), Station="Versuz Radio", Source="mAirList-historiek", Kind=OccurrenceKind.History });
            song.Occurrences.Add(new PlayOccurrence { When=now.AddDays(-1).AddMinutes(n.Item5*3), Station="Club FM", Source="mAirList-historiek", Kind=OccurrenceKind.History });
            song.Occurrences.Add(new PlayOccurrence { When=now.AddHours(1).AddMinutes(n.Item5), Station="Versuz Radio", Source="Planner", Kind=OccurrenceKind.Future });
            songs.Add(song);
        }
        return songs;
    }

    public static ObservableCollection<PlaylistItem> CreatePlaylist(IEnumerable<Song> songs)
    {
        var list = new ObservableCollection<PlaylistItem>();
        var cursor = DateTime.Today.AddHours(13);
        int i=0;
        foreach (var song in songs.Take(8))
        {
            if (i == 3)
            {
                list.Add(new PlaylistItem { Start=cursor, Type="TPI reclameblok", Title="Regionaal reclameblok", Duration=TimeSpan.FromMinutes(2), Locked=true, Category="Traffic" });
                cursor += TimeSpan.FromMinutes(2);
            }
            list.Add(new PlaylistItem { Start=cursor, Type="Muziek", Artist=song.Artist, Title=song.Title, Category=song.Category, Duration=song.Duration, Notes="Automatisch gepland" });
            cursor += song.Duration;
            i++;
        }
        return list;
    }
}

using System.Windows;
using VersuzMusicPlanner.Models;

namespace VersuzMusicPlanner;

public partial class SongPlaysWindow : Window
{
    sealed class Row
    {
        public DateTime When { get; init; }
        public string WhenText => When.ToString("dd/MM/yyyy HH:mm:ss");
        public string KindText { get; init; } = "";
        public string Station { get; init; } = "";
        public string Source { get; init; } = "";
    }

    public SongPlaysWindow(Song song)
    {
        InitializeComponent();
        SongTitleText.Text = song.Display;
        var rows = song.Occurrences
            .OrderBy(x => x.When)
            .Select(x => new Row
            {
                When = x.When,
                KindText = x.Kind == OccurrenceKind.Future ? "Toekomst" : "Historiek",
                Station = x.Station,
                Source = x.Source
            }).ToList();
        PlaysGrid.ItemsSource = rows;
        var past = rows.Count(x => x.When <= DateTime.Now);
        var future = rows.Count - past;
        SummaryText.Text = $"Laatste draaibeurt: {song.LastPlayedText}   •   Volgende geplande draaibeurt: {song.NextScheduledText}   •   {past} historische en {future} toekomstige draaibeurten.";
    }

    void Close_Click(object sender, RoutedEventArgs e) => Close();
}

using System.Collections.Generic;
using System.Windows;

namespace VersuzMusicPlanner;

public partial class HistoryAuditWindow : Window
{
    public HistoryAuditWindow(string title, string summary, IEnumerable<HistoryAuditRow186> rows)
    {
        InitializeComponent();
        HeaderText.Text = title;
        SummaryText.Text = summary;
        HistoryGrid.ItemsSource = rows;
    }

    void Close_Click(object sender, RoutedEventArgs e) => Close();
}

public sealed class HistoryAuditRow186
{
    public string Section { get; set; } = "";
    public string WhenText { get; set; } = "";
    public string DistanceText { get; set; } = "";
    public string Artist { get; set; } = "";
    public string Title { get; set; } = "";
    public string Category { get; set; } = "";
    public string Source { get; set; } = "";
}

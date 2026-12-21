using System.Windows;

namespace VersuzMusicPlanner;

public partial class AuditTextWindow : Window
{
    public AuditTextWindow(string title, string body)
    {
        InitializeComponent();
        HeaderText.Text = title;
        BodyText.Text = body;
    }

    void Close_Click(object sender, RoutedEventArgs e) => Close();
}

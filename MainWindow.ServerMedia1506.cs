using System;
using System.Windows;
using VersuzMusicPlanner.Services;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    void OpenServerMediaStorage1506_Click(object sender, RoutedEventArgs e)
    {
        if (!RemoteClientService1505.IsRemoteSession)
        {
            MessageBox.Show(
                "Deze functie configureert de muziekopslag op RotationOne.Server.\n\nMeld eerst aan via 'Verbinden met Rotation One Server'. Je bestaande lokale padvertalingen blijven apart bestaan.",
                "Server muziekopslag",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        if (RemoteClientService1505.IsReadOnly)
        {
            MessageBox.Show(
                $"Het centrale project is momenteel alleen-lezen.\n\nActieve editor: {RemoteClientService1505.LockOwner} op {RemoteClientService1505.LockClientName}.\n\nMeld aan wanneer je de schrijflock kunt krijgen om serverpaden veilig in het project op te slaan.",
                "Server muziekopslag",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        var window = new ServerMediaStorageWindow1506(_songs) { Owner = this };
        window.ShowDialog();

        if (!window.ChangesApplied) return;
        try
        {
            SaveProjectToPath(_currentProjectPath, false);
            RebuildDatabaseIndexes();
            DatabaseSongsGrid.Items.Refresh();
            StatusText.Text = "Media Check opgeslagen in het centrale project. Oude bronpaden zijn behouden; aparte serverpaden zijn toegevoegd.";
        }
        catch (Exception ex)
        {
            MessageBox.Show("De Media Check is uitgevoerd, maar het project kon niet centraal worden opgeslagen.\n\n" + ex.Message, AppVersion1544.ProductLabel, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}

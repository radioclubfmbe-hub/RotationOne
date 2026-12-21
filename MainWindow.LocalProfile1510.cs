using System;
using System.Windows;
using VersuzMusicPlanner.Services;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    void InitializeLocalProfile1510()
    {
        Loaded += (_, _) =>
        {
            var p = LocalProfileService1510.Current;
            if (p.RememberWindowPlacement && p.WindowWidth >= 800 && p.WindowHeight >= 500)
            {
                Width = p.WindowWidth; Height = p.WindowHeight;
                if (p.WindowLeft >= SystemParameters.VirtualScreenLeft && p.WindowLeft < SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth) Left = p.WindowLeft;
                if (p.WindowTop >= SystemParameters.VirtualScreenTop && p.WindowTop < SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight) Top = p.WindowTop;
            }
            if (p.StartMaximized) WindowState = WindowState.Maximized;
        };
        Closing += (_, _) => SaveLocalWindowProfile1510();
    }

    void SaveLocalWindowProfile1510()
    {
        try
        {
            var p = LocalProfileService1510.Current;
            if (!p.RememberWindowPlacement) return;
            var bounds = RestoreBounds;
            if (bounds.Width >= 800) p.WindowWidth = bounds.Width;
            if (bounds.Height >= 500) p.WindowHeight = bounds.Height;
            p.WindowLeft = bounds.Left; p.WindowTop = bounds.Top;
            LocalProfileService1510.Save();
        }
        catch { }
    }

    void OpenLocalProfile1510_Click(object sender, RoutedEventArgs e)
    {
        SaveLocalWindowProfile1510();
        var win = new LocalProfileWindow1510 { Owner = this };
        if (win.ShowDialog() == true)
        {
            ApplyLocalMachineProfile1515();
            StatusText.Text = $"Lokale profielinstellingen opgeslagen • cache: {LocalProfileService1510.CurrentCacheRoot}";
        }
    }
}

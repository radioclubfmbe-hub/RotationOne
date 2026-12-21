using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    readonly Dictionary<FrameworkElement, DetachedPanel175> _detachedPanels175 = new();
    readonly HashSet<FrameworkElement> _decoratedPanels175 = new();
    bool _workspaceTraversalQueued175;

    sealed class DetachedPanel175
    {
        public required FrameworkElement Element { get; init; }
        public required DependencyObject OriginalParent { get; init; }
        public required FrameworkElement Placeholder { get; init; }
        public required Window Window { get; init; }
        public int OriginalIndex { get; init; } = -1;
        public object? OriginalContent { get; init; }
        public Thickness Margin { get; init; }
        public double Width { get; init; }
        public double Height { get; init; }
        public double MinWidth { get; init; }
        public double MinHeight { get; init; }
        public double MaxWidth { get; init; }
        public double MaxHeight { get; init; }
        public HorizontalAlignment HorizontalAlignment { get; init; }
        public VerticalAlignment VerticalAlignment { get; init; }
        public int GridRow { get; init; }
        public int GridColumn { get; init; }
        public int GridRowSpan { get; init; }
        public int GridColumnSpan { get; init; }
        public Dock Dock { get; init; }
        public double CanvasLeft { get; init; }
        public double CanvasTop { get; init; }
        public int CanvasZIndex { get; init; }
    }

    void InitializeUniversalPanelWorkspaces175()
    {
        if (!_settings.UniversalPanelPopoutEnabled || MainTabs is null || _workspaceTraversalQueued175) return;
        _workspaceTraversalQueued175 = true;
        Dispatcher.BeginInvoke(new Action(() =>
        {
            _workspaceTraversalQueued175 = false;
            if (!_settings.UniversalPanelPopoutEnabled) return;
            DecorateWorkspaceTree175(MainTabs);
        }), System.Windows.Threading.DispatcherPriority.Loaded);
    }

    void DecorateWorkspaceTree175(DependencyObject root)
    {
        foreach (var element in Descendants175(root).OfType<FrameworkElement>().ToList())
        {
            if (element is Border border && IsCardBorder175(border)) AddCardPopoutButton175(border);

            if (IsFineGrainedWorkspace175(element)) AddWorkspaceContextMenu175(element);
        }
    }

    static IEnumerable<DependencyObject> Descendants175(DependencyObject root)
    {
        var stack = new Stack<DependencyObject>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            var current = stack.Pop();
            yield return current;
            int count;
            try { count = VisualTreeHelper.GetChildrenCount(current); }
            catch { continue; }
            for (var i = count - 1; i >= 0; i--)
            {
                try { stack.Push(VisualTreeHelper.GetChild(current, i)); } catch { }
            }
        }
    }

    bool IsCardBorder175(Border border)
    {
        if (border.Child is null) return false;
        if (ReferenceEquals(border, MixProductionPanel)) return false;
        if (border.Style is null) return false;
        try
        {
            var cardStyle = FindResource("Card") as Style;
            return cardStyle is not null && ReferenceEquals(border.Style, cardStyle);
        }
        catch { return false; }
    }

    static bool IsFineGrainedWorkspace175(FrameworkElement element)
    {
        if (string.IsNullOrWhiteSpace(element.Name)) return false;
        if (element.Name.StartsWith("PART_", StringComparison.OrdinalIgnoreCase)
            || element.Name.StartsWith("DG_", StringComparison.OrdinalIgnoreCase)
            || element.Name.StartsWith("SV_", StringComparison.OrdinalIgnoreCase)) return false;
        return element is DataGrid
            || element is ListBox
            || element is TreeView
            || element is ScrollViewer
            || element is Canvas;
    }

    void AddCardPopoutButton175(Border border)
    {
        if (!_decoratedPanels175.Add(border) || border.Child is null) return;
        var original = border.Child;
        border.Child = null;
        var wrapper = new Grid();
        wrapper.Children.Add(original);
        var button = new Button
        {
            Content = "⛶",
            Width = 34,
            Height = 28,
            Margin = new Thickness(6),
            Padding = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            ToolTip = "Open dit volledige paneel in een apart venster / tweede scherm",
            Focusable = false
        };
        Panel.SetZIndex(button, 10000);
        button.Click += (_, _) => DetachWorkspaceElement175(border, true);
        wrapper.Children.Add(button);
        border.Child = wrapper;
    }

    void AddWorkspaceContextMenu175(FrameworkElement element)
    {
        if (!_decoratedPanels175.Add(element)) return;
        var menu = element.ContextMenu ?? new ContextMenu();
        if (element.ContextMenu is null) element.ContextMenu = menu;
        if (menu.Items.OfType<MenuItem>().Any(x => Equals(x.Tag, "RotationOneWorkspace175"))) return;
        if (menu.Items.Count > 0) menu.Items.Add(new Separator());

        var open = new MenuItem { Header = "Open in apart venster", Tag = "RotationOneWorkspace175" };
        open.Click += (_, _) => DetachWorkspaceElement175(element, false);
        menu.Items.Add(open);

        var maximize = new MenuItem { Header = "Maximaliseer in apart venster", Tag = "RotationOneWorkspace175Max" };
        maximize.Click += (_, _) => DetachWorkspaceElement175(element, true);
        menu.Items.Add(maximize);
    }

    void DetachWorkspaceElement175(FrameworkElement element, bool maximize)
    {
        if (!_settings.UniversalPanelPopoutEnabled)
        {
            StatusText.Text = "Paneel-popout staat uit. Activeer dit via Settings → Werkruimtes / panelen op tweede scherm.";
            return;
        }

        if (_detachedPanels175.TryGetValue(element, out var existing))
        {
            if (maximize) existing.Window.WindowState = WindowState.Maximized;
            existing.Window.Activate();
            return;
        }

        var parent = VisualTreeHelper.GetParent(element) ?? element.Parent;
        if (parent is null || parent is Window)
        {
            StatusText.Text = "Dit onderdeel kan vanuit deze positie niet losgemaakt worden.";
            return;
        }

        var placeholder = CreateWorkspacePlaceholder175(element);
        CopyLayoutAttachedProperties175(element, placeholder);
        var originalIndex = -1;
        object? originalContent = null;

        if (parent is Panel panel)
        {
            originalIndex = panel.Children.IndexOf(element);
            if (originalIndex < 0) return;
            panel.Children.RemoveAt(originalIndex);
            panel.Children.Insert(originalIndex, placeholder);
        }
        else if (parent is Decorator decorator && ReferenceEquals(decorator.Child, element))
        {
            decorator.Child = placeholder;
        }
        else if (parent is ContentControl contentControl && ReferenceEquals(contentControl.Content, element))
        {
            originalContent = contentControl.Content;
            contentControl.Content = placeholder;
        }
        else
        {
            StatusText.Text = $"{WorkspaceTitle175(element)} kan niet veilig uit deze speciale WPF-container worden losgemaakt.";
            return;
        }

        var state = new DetachedPanel175
        {
            Element = element,
            OriginalParent = parent,
            Placeholder = placeholder,
            Window = new Window(),
            OriginalIndex = originalIndex,
            OriginalContent = originalContent,
            Margin = element.Margin,
            Width = element.Width,
            Height = element.Height,
            MinWidth = element.MinWidth,
            MinHeight = element.MinHeight,
            MaxWidth = element.MaxWidth,
            MaxHeight = element.MaxHeight,
            HorizontalAlignment = element.HorizontalAlignment,
            VerticalAlignment = element.VerticalAlignment,
            GridRow = Grid.GetRow(element),
            GridColumn = Grid.GetColumn(element),
            GridRowSpan = Grid.GetRowSpan(element),
            GridColumnSpan = Grid.GetColumnSpan(element),
            Dock = DockPanel.GetDock(element),
            CanvasLeft = Canvas.GetLeft(element),
            CanvasTop = Canvas.GetTop(element),
            CanvasZIndex = Panel.GetZIndex(element)
        };

        element.Margin = new Thickness(0);
        element.Width = double.NaN;
        element.Height = double.NaN;
        element.MinWidth = 0;
        element.MinHeight = 0;
        element.MaxWidth = double.PositiveInfinity;
        element.MaxHeight = double.PositiveInfinity;
        element.HorizontalAlignment = HorizontalAlignment.Stretch;
        element.VerticalAlignment = VerticalAlignment.Stretch;

        var window = state.Window;
        window.Title = $"Rotation One – {WorkspaceTitle175(element)}";
        window.Background = TryFindResource("Bg") as Brush ?? Brushes.Black;
        window.Content = element;
        window.Width = Math.Max(900, SystemParameters.WorkArea.Width * 0.72);
        window.Height = Math.Max(600, SystemParameters.WorkArea.Height * 0.72);
        window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        window.Owner = this;
        window.Closed += (_, _) => RestoreWorkspaceElement175(element);
        _detachedPanels175[element] = state;
        window.Show();
        if (maximize || _settings.DetachedPanelsOpenMaximized) window.WindowState = WindowState.Maximized;
        StatusText.Text = $"{WorkspaceTitle175(element)} geopend in een apart venster. Sleep het venster naar het gewenste scherm; sluiten plaatst het terug.";
    }

    FrameworkElement CreateWorkspacePlaceholder175(FrameworkElement element)
    {
        var border = new Border
        {
            BorderThickness = new Thickness(1),
            BorderBrush = TryFindResource("Border") as Brush ?? Brushes.DimGray,
            Background = TryFindResource("Panel") as Brush ?? Brushes.Transparent,
            Margin = element.Margin,
            MinHeight = Math.Min(Math.Max(element.ActualHeight, 80), 220),
            Child = new TextBlock
            {
                Text = $"{WorkspaceTitle175(element)}\nGeopend in apart venster — sluit dat venster om dit onderdeel terug te plaatsen.",
                Foreground = TryFindResource("Muted") as Brush ?? Brushes.Gray,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(14)
            }
        };
        return border;
    }

    void RestoreWorkspaceElement175(FrameworkElement element)
    {
        if (!_detachedPanels175.TryGetValue(element, out var state)) return;
        _detachedPanels175.Remove(element);
        try { state.Window.Content = null; } catch { }

        element.Margin = state.Margin;
        element.Width = state.Width;
        element.Height = state.Height;
        element.MinWidth = state.MinWidth;
        element.MinHeight = state.MinHeight;
        element.MaxWidth = state.MaxWidth;
        element.MaxHeight = state.MaxHeight;
        element.HorizontalAlignment = state.HorizontalAlignment;
        element.VerticalAlignment = state.VerticalAlignment;
        Grid.SetRow(element, state.GridRow);
        Grid.SetColumn(element, state.GridColumn);
        Grid.SetRowSpan(element, state.GridRowSpan);
        Grid.SetColumnSpan(element, state.GridColumnSpan);
        DockPanel.SetDock(element, state.Dock);
        Canvas.SetLeft(element, state.CanvasLeft);
        Canvas.SetTop(element, state.CanvasTop);
        Panel.SetZIndex(element, state.CanvasZIndex);

        if (state.OriginalParent is Panel panel)
        {
            var index = panel.Children.IndexOf(state.Placeholder);
            if (index >= 0) panel.Children.RemoveAt(index);
            if (index < 0) index = Math.Clamp(state.OriginalIndex, 0, panel.Children.Count);
            panel.Children.Insert(Math.Clamp(index, 0, panel.Children.Count), element);
        }
        else if (state.OriginalParent is Decorator decorator && ReferenceEquals(decorator.Child, state.Placeholder))
        {
            decorator.Child = element;
        }
        else if (state.OriginalParent is ContentControl contentControl && ReferenceEquals(contentControl.Content, state.Placeholder))
        {
            contentControl.Content = element;
        }

        if (ReferenceEquals(element, MixTimelineScroller) || ReferenceEquals(element, MixMarkersGrid)) DrawMixTimeline();
    }

    static void CopyLayoutAttachedProperties175(FrameworkElement from, FrameworkElement to)
    {
        Grid.SetRow(to, Grid.GetRow(from));
        Grid.SetColumn(to, Grid.GetColumn(from));
        Grid.SetRowSpan(to, Grid.GetRowSpan(from));
        Grid.SetColumnSpan(to, Grid.GetColumnSpan(from));
        DockPanel.SetDock(to, DockPanel.GetDock(from));
        Canvas.SetLeft(to, Canvas.GetLeft(from));
        Canvas.SetTop(to, Canvas.GetTop(from));
        Panel.SetZIndex(to, Panel.GetZIndex(from));
    }

    static string WorkspaceTitle175(FrameworkElement element)
    {
        if (!string.IsNullOrWhiteSpace(element.Name))
        {
            var friendly = element.Name
                .Replace("Grid", "", StringComparison.OrdinalIgnoreCase)
                .Replace("List", "", StringComparison.OrdinalIgnoreCase)
                .Replace("Panel", "", StringComparison.OrdinalIgnoreCase)
                .Replace("Scroller", "", StringComparison.OrdinalIgnoreCase);
            if (!string.IsNullOrWhiteSpace(friendly)) return friendly;
        }

        var heading = Descendants175(element).OfType<TextBlock>()
            .Where(x => !string.IsNullOrWhiteSpace(x.Text))
            .OrderByDescending(x => x.FontSize)
            .FirstOrDefault();
        return heading?.Text?.Trim() ?? "Werkpaneel";
    }
}

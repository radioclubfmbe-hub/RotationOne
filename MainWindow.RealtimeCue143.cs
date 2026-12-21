using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using ShapePath = System.Windows.Shapes.Path;
using VersuzMusicPlanner.Models;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    // 1.4.43 – De waveform is een statische, gecachete laag. Cue-markers en playhead
    // zitten elk op een aparte overlay zodat een cursorbeweging nooit de waveform herbouwt.
    string _databaseWaveformBaseSignature = "";
    readonly Stopwatch _databaseRealtimeCursorClock = new();
    double _databaseRealtimeCursorAnchorSeconds;
    bool _databaseCursorDragging;
    bool _databaseCursorWasPlayingBeforeDrag;

    void InvalidateDatabaseWaveformBase() => _databaseWaveformBaseSignature = "";

    double GetDatabaseWaveformRenderWidth()
    {
        if (WaveformCanvas is not null && WaveformCanvas.Width > 20 && !double.IsNaN(WaveformCanvas.Width)) return WaveformCanvas.Width;
        if (DbWaveformSurface is not null && DbWaveformSurface.ActualWidth > 20) return DbWaveformSurface.ActualWidth;
        return Math.Max(600, DbWaveformScroller?.ViewportWidth ?? 600);
    }

    double DatabaseWaveformPointToSeconds(double x)
    {
        var width = Math.Max(20, GetDatabaseWaveformRenderWidth());
        var total = GetDatabaseWaveformDuration();
        return Math.Clamp((x - 10) / Math.Max(1, width - 20) * total, 0, total);
    }

    void SetDatabaseWaveformSurfaceWidth(double width)
    {
        width = Math.Max(600, width);
        if (DbWaveformSurface is not null) DbWaveformSurface.Width = width;
        if (WaveformCanvas is not null) WaveformCanvas.Width = width;
        if (DbWaveformMarkerCanvas is not null) DbWaveformMarkerCanvas.Width = width;
        if (DbWaveformCursorCanvas is not null) DbWaveformCursorCanvas.Width = width;
    }

    static double ChooseRealtimeGridStep(double totalSeconds, double drawableWidth)
    {
        // Houd de volledige visuele boom klein. Precisie komt van de cursor en markerwaarden,
        // niet van duizenden losse rasterlijnen.
        var wanted = Math.Max(totalSeconds / 220.0, totalSeconds / Math.Max(1, drawableWidth) * 85.0);
        double[] nice = { 0.05, 0.1, 0.25, 0.5, 1, 2, 5, 10, 15, 30, 60, 120, 300 };
        return nice.FirstOrDefault(x => x >= wanted) is var picked && picked > 0 ? picked : 300;
    }

    void DrawDatabaseWaveformBaseCached()
    {
        if (WaveformCanvas is null) return;
        var viewport = Math.Max(600, DbWaveformScroller?.ViewportWidth ?? 600);
        var total = GetDatabaseWaveformDuration();
        var requestedWidth = _dbWaveformFitAll ? viewport : Math.Max(viewport, 20 + total * _dbWaveformPixelsPerSecond);
        SetDatabaseWaveformSurfaceWidth(requestedWidth);
        var width = Math.Max(20, requestedWidth);
        var height = Math.Max(80, DbWaveformSurface?.ActualHeight > 0 ? DbWaveformSurface.ActualHeight : 205);
        var waveformLength = _selectedSong is not null && _waveformCache.TryGetValue(_selectedSong.Id, out var wfKey) ? wfKey.Length : 0;
        var signature = $"{_selectedSong?.Id ?? 0}|{waveformLength}|{Math.Round(total, 3)}|{Math.Round(width, 1)}|{Math.Round(height, 1)}";
        if (string.Equals(signature, _databaseWaveformBaseSignature, StringComparison.Ordinal)) return;
        _databaseWaveformBaseSignature = signature;

        WaveformCanvas.Children.Clear();
        var drawable = Math.Max(1, width - 20);
        var y = height / 2;

        // Baselines in één geometry in plaats van losse WPF-elementen.
        var baselineGeometry = new StreamGeometry();
        using (var ctx = baselineGeometry.Open())
        {
            ctx.BeginFigure(new Point(10, y), false, false);
            ctx.LineTo(new Point(width - 10, y), true, false);
        }
        baselineGeometry.Freeze();
        WaveformCanvas.Children.Add(new ShapePath
        {
            Data = baselineGeometry,
            Stroke = new SolidColorBrush(Color.FromRgb(71, 85, 105)),
            StrokeThickness = 1,
            IsHitTestVisible = false
        });

        if (_selectedSong is null)
        {
            var empty = new System.Windows.Controls.TextBlock
            {
                Text = "Selecteer een song met lokaal audiobestand om de waveform te laden.",
                Foreground = System.Windows.Media.Brushes.LightSlateGray,
                FontSize = 11,
                IsHitTestVisible = false
            };
            System.Windows.Controls.Canvas.SetLeft(empty, 18);
            System.Windows.Controls.Canvas.SetTop(empty, 12);
            WaveformCanvas.Children.Add(empty);
            return;
        }

        // Maximaal ca. 220 verticale gridlijnen over de VOLLEDIGE track.
        // Daardoor blijft extreem inzoomen even licht als uitgezoomd werken.
        var gridStep = ChooseRealtimeGridStep(total, drawable);
        var gridGeometry = new StreamGeometry();
        using (var ctx = gridGeometry.Open())
        {
            for (var sec = 0.0; sec <= total + 0.0001; sec += gridStep)
            {
                var x = 10 + sec / Math.Max(0.001, total) * drawable;
                ctx.BeginFigure(new Point(x, 0), false, false);
                ctx.LineTo(new Point(x, height), true, false);
            }
        }
        gridGeometry.Freeze();
        WaveformCanvas.Children.Add(new ShapePath
        {
            Data = gridGeometry,
            Stroke = new SolidColorBrush(Color.FromArgb(42, 148, 163, 184)),
            StrokeThickness = 1,
            IsHitTestVisible = false
        });

        // Tijdlabels blijven bewust schaars. Ze veranderen niet tijdens playback.
        var pixelsPerStep = gridStep / Math.Max(0.001, total) * drawable;
        var labelEvery = Math.Max(1, (int)Math.Ceiling(90 / Math.Max(1, pixelsPerStep)));
        var gridIndex = 0;
        for (var sec = 0.0; sec <= total + 0.0001; sec += gridStep, gridIndex++)
        {
            if (gridIndex % labelEvery != 0) continue;
            var x = 10 + sec / Math.Max(0.001, total) * drawable;
            if (x < 8 || x > width - 65) continue;
            var label = new System.Windows.Controls.TextBlock
            {
                Text = gridStep < 1 ? TimeSpan.FromSeconds(sec).ToString(@"mm\:ss\.f") : TimeSpan.FromSeconds(sec).ToString(@"mm\:ss"),
                Foreground = System.Windows.Media.Brushes.LightSlateGray,
                FontSize = 9,
                Background = new SolidColorBrush(Color.FromArgb(145, 15, 23, 42)),
                IsHitTestVisible = false
            };
            System.Windows.Controls.Canvas.SetLeft(label, x + 2);
            System.Windows.Controls.Canvas.SetTop(label, height - 38);
            WaveformCanvas.Children.Add(label);
        }

        if (!_waveformCache.TryGetValue(_selectedSong.Id, out var waveform) || waveform.Length == 0)
        {
            var empty = new System.Windows.Controls.TextBlock
            {
                Text = "Waveform wordt geladen…",
                Foreground = System.Windows.Media.Brushes.LightSlateGray,
                FontSize = 11,
                IsHitTestVisible = false
            };
            System.Windows.Controls.Canvas.SetLeft(empty, 18);
            System.Windows.Controls.Canvas.SetTop(empty, 12);
            WaveformCanvas.Children.Add(empty);
            return;
        }

        var points = Math.Min(waveform.Length, Math.Max(400, Math.Min(16000, (int)Math.Ceiling(drawable / 2.0))));

        void DrawChannel(float[] mins, float[] maxs, double center, double halfHeight, Color fillColor)
        {
            if (points <= 1) return;
            var upper = new List<Point>(points);
            var lower = new List<Point>(points);
            for (var i = 0; i < points; i++)
            {
                var source = (int)Math.Min(waveform.Length - 1, (long)i * waveform.Length / Math.Max(1, points));
                var x = 10 + drawable * i / Math.Max(1, points - 1);
                var maxValue = Math.Clamp(maxs[source], -1f, 1f);
                var minValue = Math.Clamp(mins[source], -1f, 1f);
                static double Shape(float value)
                {
                    var sign = Math.Sign(value);
                    return sign * Math.Pow(Math.Abs(value), 0.58);
                }
                upper.Add(new Point(x, center - Shape(maxValue) * halfHeight));
                lower.Add(new Point(x, center - Shape(minValue) * halfHeight));
            }

            var geometry = new StreamGeometry();
            using (var ctx = geometry.Open())
            {
                ctx.BeginFigure(upper[0], true, true);
                ctx.PolyLineTo(upper.Skip(1).ToList(), true, false);
                ctx.PolyLineTo(lower.AsEnumerable().Reverse().ToList(), true, false);
            }
            geometry.Freeze();
            var fill = new SolidColorBrush(fillColor); fill.Freeze();
            var stroke = new SolidColorBrush(Color.FromArgb(230, 56, 189, 248)); stroke.Freeze();
            WaveformCanvas.Children.Add(new ShapePath
            {
                Data = geometry,
                Fill = fill,
                Stroke = stroke,
                StrokeThickness = 0.45,
                IsHitTestVisible = false
            });
        }

        if (waveform.Channels > 1)
        {
            var channelHalfHeight = Math.Max(12, height * 0.205);
            var leftCenter = height * 0.265;
            var rightCenter = height * 0.735;
            var channelLines = new StreamGeometry();
            using (var ctx = channelLines.Open())
            {
                ctx.BeginFigure(new Point(10, leftCenter), false, false); ctx.LineTo(new Point(width - 10, leftCenter), true, false);
                ctx.BeginFigure(new Point(10, rightCenter), false, false); ctx.LineTo(new Point(width - 10, rightCenter), true, false);
            }
            channelLines.Freeze();
            WaveformCanvas.Children.Add(new ShapePath { Data = channelLines, Stroke = System.Windows.Media.Brushes.DarkSlateGray, StrokeThickness = 0.7, IsHitTestVisible = false });
            DrawChannel(waveform.LeftMin, waveform.LeftMax, leftCenter, channelHalfHeight, Color.FromArgb(205, 30, 144, 255));
            DrawChannel(waveform.RightMin, waveform.RightMax, rightCenter, channelHalfHeight, Color.FromArgb(205, 30, 144, 255));
        }
        else
        {
            DrawChannel(waveform.LeftMin, waveform.LeftMax, y, Math.Max(20, height / 2 - 22), Color.FromArgb(205, 30, 144, 255));
        }
    }

    void DrawDatabaseCueMarkerOverlay()
    {
        if (DbWaveformMarkerCanvas is null) return;
        DbWaveformMarkerCanvas.Children.Clear();
        if (_selectedSong is null) return;
        var width = Math.Max(20, GetDatabaseWaveformRenderWidth());
        var height = Math.Max(80, DbWaveformSurface?.ActualHeight > 0 ? DbWaveformSurface.ActualHeight : 205);
        var total = GetDatabaseWaveformDuration();

        // 1.4.48: markers zijn echte interactieve overlays. De waveform zelf blijft statisch;
        // tijdens slepen worden alleen de bestaande lijn/grip/label-objecten verplaatst.
        // Dat houdt cue-editing even licht als in de Mix Editor.
        var labelSlots = new List<(double X, int Row)>();

        foreach (var marker in _selectedSong.CueMarkers.OrderBy(x => x.Seconds).ToList())
        {
            var canonical = CanonicalMixMarkerName(marker.Name);
            var x = 10 + Math.Clamp(marker.Seconds, 0, total) / Math.Max(0.001, total) * Math.Max(1, width - 20);
            var brush = canonical == "Start Next" ? System.Windows.Media.Brushes.Orange
                : canonical == "Cue Out" ? System.Windows.Media.Brushes.OrangeRed
                : canonical.Contains("Fade", StringComparison.OrdinalIgnoreCase) ? System.Windows.Media.Brushes.LimeGreen
                : canonical.Contains("Ramp", StringComparison.OrdinalIgnoreCase) ? System.Windows.Media.Brushes.Gold
                : System.Windows.Media.Brushes.Cyan;

            var markerLine = new Line
            {
                X1 = x, X2 = x, Y1 = 4, Y2 = height - 4,
                Stroke = brush,
                StrokeThickness = canonical is "Start Next" or "Cue Out" ? 3 : 2,
                IsHitTestVisible = false,
                SnapsToDevicePixels = true
            };
            DbWaveformMarkerCanvas.Children.Add(markerLine);

            // Labels die dicht bij elkaar liggen worden over verschillende regels verdeeld.
            // Daardoor kun je ook overlappende Cue In/Fade In/Ramp-punten afzonderlijk vastnemen.
            var usedRows = labelSlots.Where(slot => Math.Abs(slot.X - x) < 95).Select(slot => slot.Row).ToHashSet();
            var labelRow = Enumerable.Range(0, 7).FirstOrDefault(row => !usedRows.Contains(row));
            labelSlots.Add((x, labelRow));
            var labelTop = canonical == "Cue Out"
                ? Math.Max(2, height - 24 - labelRow * 18)
                : Math.Min(Math.Max(2, height - 22), 5 + labelRow * 18);

            // Brede, transparante hitzone zoals in de Mix Editor: de dunne lijn is hierdoor
            // makkelijk vast te nemen zonder dat de gebruiker pixel-perfect moet klikken.
            var hit = new Rectangle
            {
                Width = 26,
                Height = height,
                Fill = System.Windows.Media.Brushes.Transparent,
                Cursor = Cursors.SizeWE,
                ToolTip = $"Sleep {(string.IsNullOrWhiteSpace(canonical) ? marker.Name : canonical)} met de muis"
            };
            System.Windows.Controls.Canvas.SetLeft(hit, Math.Clamp(x - 13, 0, Math.Max(0, width - 26)));
            System.Windows.Controls.Canvas.SetTop(hit, 0);
            DbWaveformMarkerCanvas.Children.Add(hit);

            var grip = new Ellipse
            {
                Width = 10,
                Height = 10,
                Fill = brush,
                Stroke = System.Windows.Media.Brushes.White,
                StrokeThickness = 1,
                IsHitTestVisible = false
            };
            System.Windows.Controls.Canvas.SetLeft(grip, Math.Clamp(x - 5, 0, Math.Max(0, width - 10)));
            System.Windows.Controls.Canvas.SetTop(grip, Math.Clamp(labelTop + 4, 2, Math.Max(2, height - 12)));
            DbWaveformMarkerCanvas.Children.Add(grip);

            var label = new System.Windows.Controls.TextBlock
            {
                Text = string.IsNullOrWhiteSpace(canonical) ? marker.Name : canonical,
                Foreground = System.Windows.Media.Brushes.White,
                FontSize = 10,
                Background = new SolidColorBrush(Color.FromArgb(220, 0, 0, 0)),
                Padding = new Thickness(3, 1, 3, 1),
                Cursor = Cursors.SizeWE,
                ToolTip = "Vastnemen en horizontaal slepen om dit cuepunt te verplaatsen"
            };
            System.Windows.Controls.Canvas.SetLeft(label, Math.Min(width - 105, Math.Max(0, x + 4)));
            System.Windows.Controls.Canvas.SetTop(label, labelTop);
            DbWaveformMarkerCanvas.Children.Add(label);

            bool dragging = false;
            bool moved = false;
            double dragStartX = x;
            UIElement? captureOwner = null;

            void BeginMarkerDrag(UIElement owner, MouseButtonEventArgs e)
            {
                if (e.ChangedButton != MouseButton.Left) return;

                // Dubbelklik op een marker: meteen vanaf dat cuepunt beluisteren.
                if (e.ClickCount >= 2)
                {
                    SelectDatabaseCueMarker(marker);
                    SetDatabasePlayhead(marker.Seconds, true);
                    CenterDatabaseWaveformOnSeconds(marker.Seconds);
                    AudioStatusText.Text = $"Vanaf {label.Text} afspelen: {FormatDatabaseMarkerTime(marker.Seconds)}.";
                    e.Handled = true;
                    return;
                }

                dragging = true;
                moved = false;
                dragStartX = e.GetPosition(DbWaveformMarkerCanvas).X;
                captureOwner = owner;
                owner.CaptureMouse();
                SelectDatabaseCueMarker(marker);
                markerLine.StrokeThickness = canonical is "Start Next" or "Cue Out" ? 4 : 3;
                AudioStatusText.Text = $"{label.Text} verslepen…";
                e.Handled = true;
            }

            void MoveMarkerDrag(MouseEventArgs e)
            {
                if (!dragging || e.LeftButton != MouseButtonState.Pressed) return;
                var localX = Math.Clamp(e.GetPosition(DbWaveformMarkerCanvas).X, 10, Math.Max(10, width - 10));
                moved |= Math.Abs(localX - dragStartX) > 0.5;
                var seconds = ClampDatabaseMarkerSeconds(DatabaseWaveformPointToSeconds(localX));
                marker.Seconds = seconds;
                marker.Source = "Lokaal";

                markerLine.X1 = markerLine.X2 = localX;
                System.Windows.Controls.Canvas.SetLeft(hit, Math.Clamp(localX - 13, 0, Math.Max(0, width - 26)));
                System.Windows.Controls.Canvas.SetLeft(grip, Math.Clamp(localX - 5, 0, Math.Max(0, width - 10)));
                System.Windows.Controls.Canvas.SetLeft(label, Math.Min(width - 105, Math.Max(0, localX + 4)));
                AudioStatusText.Text = $"{label.Text}: {FormatDatabaseMarkerTime(seconds)}";
                e.Handled = true;
            }

            void EndMarkerDrag(MouseButtonEventArgs e)
            {
                if (!dragging || e.ChangedButton != MouseButton.Left) return;
                dragging = false;
                try { captureOwner?.ReleaseMouseCapture(); } catch { }
                captureOwner = null;
                markerLine.StrokeThickness = canonical is "Start Next" or "Cue Out" ? 3 : 2;

                if (moved)
                {
                    InvalidateGeneratedHookIfMarker(_selectedSong, marker.Name);
                    CueMarkersGrid.Items.Refresh();
                    QueueMmdSync(_selectedSong);
                    // Eén eind-redraw sorteert labels opnieuw; tijdens het slepen zelf wordt niets herbouwd.
                    DrawDatabaseCueMarkerOverlay();
                    AudioStatusText.Text = $"{label.Text} staat nu op {FormatDatabaseMarkerTime(marker.Seconds)} en wordt naar MMD gesynchroniseerd.";
                }
                else
                {
                    AudioStatusText.Text = $"{label.Text} geselecteerd op {FormatDatabaseMarkerTime(marker.Seconds)}.";
                }
                e.Handled = true;
            }

            hit.MouseLeftButtonDown += (_, e) => BeginMarkerDrag(hit, e);
            hit.MouseMove += (_, e) => MoveMarkerDrag(e);
            hit.MouseLeftButtonUp += (_, e) => EndMarkerDrag(e);
            label.MouseLeftButtonDown += (_, e) => BeginMarkerDrag(label, e);
            label.MouseMove += (_, e) => MoveMarkerDrag(e);
            label.MouseLeftButtonUp += (_, e) => EndMarkerDrag(e);
        }
    }

    void EnsureDatabasePlayheadVisual()
    {
        if (DbWaveformCursorCanvas is null) return;
        if (_databasePlayheadVisual is not null && DbWaveformCursorCanvas.Children.Contains(_databasePlayheadVisual)) return;
        DbWaveformCursorCanvas.Children.Clear();
        _databasePlayheadVisual = new Line
        {
            Stroke = System.Windows.Media.Brushes.OrangeRed,
            StrokeThickness = 2,
            IsHitTestVisible = false,
            SnapsToDevicePixels = true
        };
        DbWaveformCursorCanvas.Children.Add(_databasePlayheadVisual);
        // De milliseconden-tekst naast de cursor is bewust verwijderd: die veroorzaakte
        // layout/measure-werk op de UI-thread en voegt voor cue-editing weinig toe.
        _databasePlayheadTextVisual = null;
    }

    void DbWaveformScroller_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        InvalidateDatabaseWaveformBase();
        DrawWaveformMarkers();
    }

    void WaveformCanvas_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_databaseCursorDragging || e.LeftButton != MouseButtonState.Pressed || _selectedSong is null) return;
        SetDatabaseCursorVisualOnly(DatabaseWaveformPointToSeconds(e.GetPosition(WaveformCanvas).X));
        e.Handled = true;
    }

    void WaveformCanvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_databaseCursorDragging || e.ChangedButton != MouseButton.Left) return;
        _databaseCursorDragging = false;
        try { DbWaveformSurface?.ReleaseMouseCapture(); } catch { }
        // Slepen heeft tot nu toe uitsluitend één lijn verplaatst. Pas hier, één keer,
        // de echte MediaPlayer seek toe.
        SetDatabasePlayhead(_playheadSeconds, _databaseCursorWasPlayingBeforeDrag);
        e.Handled = true;
    }

    void SetDatabaseCursorVisualOnly(double seconds)
    {
        _playheadSeconds = ClampDatabaseMarkerSeconds(seconds);
        UpdateDatabasePlayheadOverlay(false);
    }

    void StartDatabaseRealtimeCursor(double seconds)
    {
        _databaseRealtimeCursorAnchorSeconds = Math.Max(0, seconds);
        _databaseRealtimeCursorClock.Restart();
    }

    void StopDatabaseRealtimeCursor(bool syncFromPlayer)
    {
        if (syncFromPlayer)
        {
            try
            {
                if (_databaseUsingBass && _bassDatabasePlayer.HasStream)
                    _playheadSeconds = Math.Max(0, _bassDatabasePlayer.PositionSeconds);
                else if (_player.Source is not null)
                    _playheadSeconds = Math.Max(0, _player.Position.TotalSeconds);
            }
            catch { }
        }
        _databaseRealtimeCursorClock.Stop();
    }

    void SyncDatabaseRealtimeCursorFromPlayer()
    {
        if (!_databaseAudioPlaying || _databaseCursorDragging) return;
        try
        {
            double actual;
            if (_databaseUsingBass && _bassDatabasePlayer.HasStream)
                actual = Math.Max(0, _bassDatabasePlayer.PositionSeconds);
            else if (_player.Source is not null)
                actual = Math.Max(0, _player.Position.TotalSeconds);
            else
                return;

            var predicted = _databaseRealtimeCursorClock.IsRunning
                ? _databaseRealtimeCursorAnchorSeconds + _databaseRealtimeCursorClock.Elapsed.TotalSeconds
                : _playheadSeconds;
            // Alleen corrigeren als de echte audio-klok merkbaar afwijkt. Zo blijft de
            // compositorcursor vloeiend bij zowel BASS als de veilige MediaPlayer-fallback.
            if (!_databaseRealtimeCursorClock.IsRunning || Math.Abs(actual - predicted) > 0.075)
            {
                _databaseRealtimeCursorAnchorSeconds = actual;
                _databaseRealtimeCursorClock.Restart();
                _playheadSeconds = actual;
            }
        }
        catch { }
    }

    void UpdateDatabaseRealtimePlayhead()
    {
        if (!_databaseAudioPlaying || _databaseCursorDragging || !_databaseRealtimeCursorClock.IsRunning || _selectedSong is null) return;
        var predicted = _databaseRealtimeCursorAnchorSeconds + _databaseRealtimeCursorClock.Elapsed.TotalSeconds;
        var total = GetDatabaseWaveformDuration();
        _playheadSeconds = Math.Clamp(predicted, 0, total);
        UpdateDatabasePlayheadOverlay(false);
    }
}

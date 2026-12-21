using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using NAudio.Wave;

namespace VersuzMusicPlanner.VoiceTrack;

/// <summary>
/// 1.5.44 – VoiceTrack Studio is volledig onderdeel van Rotation One.
/// Naast opnemen/terugluisteren kan de gebruiker de vorige outro, volgende intro en
/// de volledige vorige -> VT -> volgende workflow lokaal voorbeluisteren. De MainWindow
/// bewaart/uploadt de take en kan daarna meteen dezelfde drie items in de Mix Editor openen.
/// </summary>
public partial class VoiceTrackRecorderWindow1538 : Window
{
    readonly string _temporaryFolder;
    readonly string _previousAudioPath;
    readonly string _nextAudioPath;
    readonly double _previousPreviewStartSeconds;
    readonly double _nextPreviewStartSeconds;
    readonly Stopwatch _recordClock = new();
    readonly DispatcherTimer _uiTimer = new() { Interval = TimeSpan.FromMilliseconds(100) };
    WaveInEvent? _waveIn;
    WaveFileWriter? _writer;
    WaveOutEvent? _previewOut;
    AudioFileReader? _previewReader;
    string _recordingPath = "";
    TimeSpan _duration;
    bool _closing;
    int _previewGeneration;

    public string RecordingPath => _recordingPath;
    public TimeSpan RecordingDuration => _duration;
    public string VoiceTrackTitle => string.IsNullOrWhiteSpace(TitleEdit.Text) ? "Voice track" : TitleEdit.Text.Trim();
    public bool OpenMixAfterSave => OpenMixAfterSaveCheck.IsChecked == true;

    public VoiceTrackRecorderWindow1538(
        string station,
        DateTime hourStart,
        string previousItem,
        string nextItem,
        string temporaryFolder,
        string previousAudioPath = "",
        string nextAudioPath = "",
        double previousPreviewStartSeconds = 0,
        double nextPreviewStartSeconds = 0)
    {
        InitializeComponent();
        _temporaryFolder = temporaryFolder;
        _previousAudioPath = previousAudioPath ?? "";
        _nextAudioPath = nextAudioPath ?? "";
        _previousPreviewStartSeconds = Math.Max(0, previousPreviewStartSeconds);
        _nextPreviewStartSeconds = Math.Max(0, nextPreviewStartSeconds);
        Directory.CreateDirectory(_temporaryFolder);
        ContextText.Text = $"{station} • {hourStart:dd/MM/yyyy HH:mm} • alles gebeurt in Rotation One; de take wordt pas toegevoegd wanneer je 'Opslaan in playlist' kiest.";
        PreviousItemText.Text = string.IsNullOrWhiteSpace(previousItem) ? "—" : previousItem;
        NextItemText.Text = string.IsNullOrWhiteSpace(nextItem) ? "—" : nextItem;
        TitleEdit.Text = $"Voice track {hourStart:HH:mm}";
        PreviousPreviewButton.IsEnabled = File.Exists(_previousAudioPath);
        NextPreviewButton.IsEnabled = File.Exists(_nextAudioPath);

        LoadInputDevices();
        _uiTimer.Tick += (_, _) =>
        {
            if (_recordClock.IsRunning) ElapsedText.Text = _recordClock.Elapsed.ToString(@"mm\:ss\.f");
        };
        Closing += (_, _) => Cleanup();
    }

    void LoadInputDevices()
    {
        InputDeviceBox.Items.Clear();
        for (var i = 0; i < WaveIn.DeviceCount; i++)
        {
            var caps = WaveIn.GetCapabilities(i);
            InputDeviceBox.Items.Add(new InputDevice1538(i, caps.ProductName));
        }
        if (InputDeviceBox.Items.Count > 0) InputDeviceBox.SelectedIndex = 0;
        else
        {
            StatusText.Text = "Geen Windows-opnameapparaat gevonden. Controleer microfoon en Windows privacy-instellingen.";
            RecordButton.IsEnabled = false;
        }
    }

    void InputDeviceBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_waveIn is null) return;
        StatusText.Text = "Stop eerst de huidige opname om van microfoon te wisselen.";
    }

    void Record_Click(object sender, RoutedEventArgs e)
    {
        if (InputDeviceBox.SelectedItem is not InputDevice1538 input) return;
        StopPreview();
        DeleteTemporaryRecording();

        try
        {
            Directory.CreateDirectory(_temporaryFolder);
            _recordingPath = Path.Combine(_temporaryFolder, $"VT_{DateTime.Now:yyyyMMdd_HHmmss_fff}.wav");
            _waveIn = new WaveInEvent
            {
                DeviceNumber = input.DeviceNumber,
                WaveFormat = new WaveFormat(48000, 16, 1),
                BufferMilliseconds = 50,
                NumberOfBuffers = 3
            };
            _writer = new WaveFileWriter(_recordingPath, _waveIn.WaveFormat);
            _waveIn.DataAvailable += WaveIn_DataAvailable;
            _waveIn.RecordingStopped += WaveIn_RecordingStopped;
            _duration = TimeSpan.Zero;
            _recordClock.Restart();
            _uiTimer.Start();
            _waveIn.StartRecording();

            RecordButton.IsEnabled = false;
            StopButton.IsEnabled = true;
            PlayButton.IsEnabled = false;
            DeleteButton.IsEnabled = false;
            SaveButton.IsEnabled = false;
            TransitionPreviewButton.IsEnabled = false;
            InputDeviceBox.IsEnabled = false;
            StatusText.Text = "Opname loopt… spreek in de microfoon. Stop wanneer je klaar bent.";
        }
        catch (Exception ex)
        {
            CleanupRecordingObjects();
            DeleteTemporaryRecording();
            StatusText.Text = "Opname kon niet starten: " + ex.Message;
        }
    }

    void WaveIn_DataAvailable(object? sender, WaveInEventArgs e)
    {
        try { _writer?.Write(e.Buffer, 0, e.BytesRecorded); }
        catch { return; }

        var peak = 0f;
        for (var i = 0; i + 1 < e.BytesRecorded; i += 2)
        {
            var sample = (short)(e.Buffer[i] | (e.Buffer[i + 1] << 8));
            var value = Math.Abs(sample / 32768f);
            if (value > peak) peak = value;
        }
        Dispatcher.BeginInvoke(new Action(() => InputMeter.Value = Math.Min(1, peak)));
    }

    void WaveIn_RecordingStopped(object? sender, StoppedEventArgs e)
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            _recordClock.Stop();
            _uiTimer.Stop();
            _duration = _recordClock.Elapsed;
            CleanupRecordingObjects();
            try
            {
                if (File.Exists(_recordingPath))
                {
                    using var reader = new WaveFileReader(_recordingPath);
                    _duration = reader.TotalTime;
                }
            }
            catch { }
            InputMeter.Value = 0;
            InputDeviceBox.IsEnabled = true;
            RecordButton.IsEnabled = true;
            StopButton.IsEnabled = false;
            var valid = File.Exists(_recordingPath) && new FileInfo(_recordingPath).Length > 44 && _duration.TotalMilliseconds >= 250;
            PlayButton.IsEnabled = valid;
            DeleteButton.IsEnabled = valid;
            SaveButton.IsEnabled = valid;
            TransitionPreviewButton.IsEnabled = valid;
            StatusText.Text = e.Exception is null
                ? (valid ? $"Opname klaar • {_duration.ToString(@"mm\:ss\.f")}. Luister terug, test de hele overgang of sla op." : "De opname was te kort. Neem opnieuw op.")
                : "Opname gestopt met fout: " + e.Exception.Message;
        }));
    }

    void Stop_Click(object sender, RoutedEventArgs e)
    {
        try { _waveIn?.StopRecording(); }
        catch (Exception ex) { StatusText.Text = "Stoppen mislukt: " + ex.Message; }
    }

    async void Play_Click(object sender, RoutedEventArgs e)
    {
        if (!File.Exists(_recordingPath)) return;
        StatusText.Text = "Voice track wordt afgespeeld…";
        if (await PlaySnippetAsync(_recordingPath, 0, Math.Max(0.25, _duration.TotalSeconds)))
            StatusText.Text = "Voice track terugluisteren klaar.";
    }

    async void PreviousPreview_Click(object sender, RoutedEventArgs e)
    {
        if (!File.Exists(_previousAudioPath)) return;
        StatusText.Text = "Vorige item/outro voorbeluisteren…";
        if (await PlaySnippetAsync(_previousAudioPath, _previousPreviewStartSeconds, 10))
            StatusText.Text = "Vorige item/outro klaar.";
    }

    async void NextPreview_Click(object sender, RoutedEventArgs e)
    {
        if (!File.Exists(_nextAudioPath)) return;
        StatusText.Text = "Volgende item/intro voorbeluisteren…";
        if (await PlaySnippetAsync(_nextAudioPath, _nextPreviewStartSeconds, 10))
            StatusText.Text = "Volgende item/intro klaar.";
    }

    async void TransitionPreview_Click(object sender, RoutedEventArgs e)
    {
        if (!File.Exists(_recordingPath)) return;
        StopPreview();
        StatusText.Text = "Overgang testen: vorige → voice track → volgende…";
        if (File.Exists(_previousAudioPath) && !await PlaySnippetAsync(_previousAudioPath, _previousPreviewStartSeconds, 7)) return;
        if (!await PlaySnippetAsync(_recordingPath, 0, Math.Max(0.25, _duration.TotalSeconds))) return;
        if (File.Exists(_nextAudioPath) && !await PlaySnippetAsync(_nextAudioPath, _nextPreviewStartSeconds, 8)) return;
        if (!_closing) StatusText.Text = "Overgangstest klaar. Fijne overlap/ducking kun je na opslaan direct in de Mix Editor zetten.";
    }

    async Task<bool> PlaySnippetAsync(string path, double startSeconds, double maxSeconds)
    {
        if (_closing || !File.Exists(path)) return false;
        StopPreview();
        var generation = ++_previewGeneration;
        try
        {
            _previewReader = new AudioFileReader(path);
            var total = Math.Max(0, _previewReader.TotalTime.TotalSeconds);
            var start = Math.Clamp(startSeconds, 0, Math.Max(0, total - 0.05));
            _previewReader.CurrentTime = TimeSpan.FromSeconds(start);
            var seconds = Math.Max(0.05, Math.Min(Math.Max(0.05, maxSeconds), Math.Max(0.05, total - start)));
            _previewOut = new WaveOutEvent();
            _previewOut.Init(_previewReader);
            _previewOut.Play();
            await Task.Delay(TimeSpan.FromSeconds(seconds));
            if (generation != _previewGeneration || _closing) return false;
            StopPreview(false);
            return true;
        }
        catch (Exception ex)
        {
            if (!_closing) StatusText.Text = "Voorbeluisteren mislukt: " + ex.Message;
            StopPreview(false);
            return false;
        }
    }

    void Delete_Click(object sender, RoutedEventArgs e)
    {
        StopPreview();
        DeleteTemporaryRecording();
        _duration = TimeSpan.Zero;
        ElapsedText.Text = "00:00.0";
        PlayButton.IsEnabled = false;
        DeleteButton.IsEnabled = false;
        SaveButton.IsEnabled = false;
        TransitionPreviewButton.IsEnabled = false;
        StatusText.Text = "Vorige take verwijderd. Je kunt opnieuw opnemen.";
    }

    void Save_Click(object sender, RoutedEventArgs e)
    {
        if (!File.Exists(_recordingPath) || _duration.TotalMilliseconds < 250) return;
        StopPreview();
        DialogResult = true;
        Close();
    }

    void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    void Cleanup()
    {
        _closing = true;
        _uiTimer.Stop();
        try { _waveIn?.StopRecording(); } catch { }
        CleanupRecordingObjects();
        StopPreview();
        if (DialogResult != true) DeleteTemporaryRecording();
    }

    void CleanupRecordingObjects()
    {
        try { _waveIn?.Dispose(); } catch { }
        _waveIn = null;
        try { _writer?.Dispose(); } catch { }
        _writer = null;
    }

    void StopPreview(bool invalidate = true)
    {
        if (invalidate) _previewGeneration++;
        try { _previewOut?.Stop(); } catch { }
        try { _previewOut?.Dispose(); } catch { }
        try { _previewReader?.Dispose(); } catch { }
        _previewOut = null;
        _previewReader = null;
    }

    void DeleteTemporaryRecording()
    {
        if (string.IsNullOrWhiteSpace(_recordingPath)) return;
        try { if (File.Exists(_recordingPath)) File.Delete(_recordingPath); } catch { }
        _recordingPath = "";
    }

    sealed record InputDevice1538(int DeviceNumber, string Name)
    {
        public override string ToString() => Name;
    }
}

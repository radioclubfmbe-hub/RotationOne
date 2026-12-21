using System;
using System.Diagnostics;
using System.Threading;

namespace VersuzMusicPlanner.Services;

/// <summary>
/// Lightweight process-wide hook job diagnostics. Kept independent from WPF so
/// the App crash guard can include hook state even when the UI is already failing.
/// </summary>
public static class HookJobRuntime1501
{
    static readonly object Sync = new();
    static string _label = "";
    static int _current;
    static int _total;
    static DateTime _startedUtc;
    static DateTime _updatedUtc;
    static int _active;

    public static bool IsActive => Volatile.Read(ref _active) != 0;

    public static void Begin(string label, int current = 0, int total = 0)
    {
        lock (Sync)
        {
            _label = label ?? "Hook job";
            _current = Math.Max(0, current);
            _total = Math.Max(0, total);
            _startedUtc = DateTime.UtcNow;
            _updatedUtc = _startedUtc;
            Volatile.Write(ref _active, 1);
        }
    }

    public static void Update(int current, int total, string? label = null)
    {
        lock (Sync)
        {
            if (!string.IsNullOrWhiteSpace(label)) _label = label!;
            _current = Math.Max(0, current);
            _total = Math.Max(0, total);
            _updatedUtc = DateTime.UtcNow;
        }
    }

    public static void End()
    {
        lock (Sync)
        {
            _updatedUtc = DateTime.UtcNow;
            Volatile.Write(ref _active, 0);
        }
    }

    public static string DiagnosticSummary()
    {
        try
        {
            using var process = Process.GetCurrentProcess();
            var ws = process.WorkingSet64 / 1024d / 1024d;
            var priv = process.PrivateMemorySize64 / 1024d / 1024d;
            lock (Sync)
            {
                var state = IsActive ? "ACTIEF" : "niet actief";
                var progress = _total > 0 ? $"{_current}/{_total}" : _current.ToString();
                return $"Hook job: {state} • {_label} • {progress} • gestart {_startedUtc:O} • update {_updatedUtc:O} • working set {ws:0} MB • private {priv:0} MB";
            }
        }
        catch
        {
            return IsActive ? "Hook job: ACTIEF (diagnostiek niet beschikbaar)" : "Hook job: niet actief";
        }
    }
}

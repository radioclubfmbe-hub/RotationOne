using System;
using System.IO;
using VersuzMusicPlanner.Services;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    readonly object _serverClientRevisionGate1533 = new();
    string _serverClientBaselinePath1533 = "";
    long _serverClientBaselineLength1533 = -1;
    DateTime _serverClientBaselineWriteUtc1533 = DateTime.MinValue;

    void CaptureServerClientProjectBaseline1533(string? path)
    {
        if (!ServerClientMode1516.IsServerClient || string.IsNullOrWhiteSpace(path)) return;
        try
        {
            var info = new FileInfo(path);
            lock (_serverClientRevisionGate1533)
            {
                _serverClientBaselinePath1533 = Path.GetFullPath(path);
                _serverClientBaselineLength1533 = info.Exists ? info.Length : -1;
                _serverClientBaselineWriteUtc1533 = info.Exists ? info.LastWriteTimeUtc : DateTime.MinValue;
            }
        }
        catch
        {
            lock (_serverClientRevisionGate1533)
            {
                _serverClientBaselinePath1533 = path ?? "";
                _serverClientBaselineLength1533 = -1;
                _serverClientBaselineWriteUtc1533 = DateTime.MinValue;
            }
        }
    }

    bool ServerClientProjectChangedExternally1533(string? path, out string detail)
    {
        detail = "";
        if (!ServerClientMode1516.IsServerClient || string.IsNullOrWhiteSpace(path)) return false;
        try
        {
            var full = Path.GetFullPath(path);
            var info = new FileInfo(full);
            string baselinePath;
            long baselineLength;
            DateTime baselineWrite;
            lock (_serverClientRevisionGate1533)
            {
                baselinePath = _serverClientBaselinePath1533;
                baselineLength = _serverClientBaselineLength1533;
                baselineWrite = _serverClientBaselineWriteUtc1533;
            }

            // No baseline means this is the first save after an unusual open path. Capture rather
            // than guessing stale state; normal Server Client opens always set the baseline.
            if (string.IsNullOrWhiteSpace(baselinePath))
            {
                CaptureServerClientProjectBaseline1533(full);
                return false;
            }
            if (!string.Equals(full, baselinePath, StringComparison.OrdinalIgnoreCase)) return false;

            var length = info.Exists ? info.Length : -1;
            var write = info.Exists ? info.LastWriteTimeUtc : DateTime.MinValue;
            if (length == baselineLength && write == baselineWrite) return false;

            detail = $"Het centrale project is sinds het openen gewijzigd door een andere client/webomgeving. " +
                     $"Geladen basis: {baselineWrite:O} / {baselineLength:n0} bytes; server nu: {write:O} / {length:n0} bytes.";
            return true;
        }
        catch (Exception ex)
        {
            // A failed revision check must never silently permit a potentially destructive overwrite.
            detail = "De actuele centrale projectrevision kon niet veilig worden gecontroleerd: " + ex.Message;
            return true;
        }
    }

    void EnsureServerClientSaveIsCurrent1533(string? path)
    {
        if (!ServerClientMode1516.IsServerClient) return;
        if (!ServerClientProjectChangedExternally1533(path, out var detail)) return;
        throw new InvalidOperationException(
            "STALE PROJECT WRITE GEBLOKKEERD.\n\n" + detail +
            "\n\nDe nieuwere server/web-playlists zijn NIET overschreven. Herlaad het centrale project en voer je lokale wijziging daarna opnieuw uit.");
    }
}

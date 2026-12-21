using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace VersuzMusicPlanner.Services;

internal sealed record BassBeatSnapResult(double HookInSeconds, double HookOutSeconds, double? Bpm, int BeatCount, string Detail);

/// <summary>
/// BASS_FX beat-grid helper. De bestaande energie/refrein-scan blijft leidend;
/// deze service schuift het gevonden venster alleen naar nabije muzikale beatgrenzen.
/// </summary>
internal static class BassBeatAnalysisService197
{
    internal static BassBeatSnapResult? TrySnapHook(string audioPath, double proposedIn, double proposedOut, double maxSeconds)
    {
        if (string.IsNullOrWhiteSpace(audioPath) || !File.Exists(audioPath)) return null;
        try
        {
            BassAudioRuntime197.EnsureInitialized();
            var stream = BassNative197.BASS_StreamCreateFile(
                BassNative197.BASS_FILE_NAME,
                audioPath,
                0,
                0,
                BassNative197.BASS_UNICODE | BassNative197.BASS_SAMPLE_FLOAT | BassNative197.BASS_STREAM_DECODE);
            if (stream == 0) return null;

            try
            {
                var lengthBytes = BassNative197.BASS_ChannelGetLength(stream, BassNative197.BASS_POS_BYTE);
                var total = lengthBytes == ulong.MaxValue ? 0 : BassNative197.BASS_ChannelBytes2Seconds(stream, lengthBytes);
                if (total <= 1) return null;

                maxSeconds = Math.Clamp(maxSeconds, 2, 10);
                var scanStart = Math.Max(0, proposedIn - 4.0);
                var scanEnd = Math.Min(total, Math.Max(proposedOut + 4.0, proposedIn + maxSeconds + 3.0));
                if (scanEnd - scanStart < 3) return null;

                var beats = new List<double>(64);
                BassNative197.BeatProc callback = (_, beat, _) =>
                {
                    if (!double.IsNaN(beat) && !double.IsInfinity(beat) && beat >= scanStart - 0.1 && beat <= scanEnd + 0.1)
                        beats.Add(beat);
                };

                if (!BassNative197.BASS_FX_BPM_BeatDecodeGet(stream, scanStart, scanEnd, 0, callback, IntPtr.Zero))
                    return null;

                beats = beats.Distinct().OrderBy(x => x).ToList();
                if (beats.Count < 4) return null;

                // BPM is aanvullend: detecteer in hetzelfde relevante fragment zodat auto-hooks
                // geen volledige songs opnieuw hoeven te scannen.
                double? bpm = null;
                try
                {
                    var value = BassNative197.BASS_FX_BPM_DecodeGet(stream, scanStart, scanEnd, 0, BassNative197.BASS_FX_BPM_MULT2, IntPtr.Zero, IntPtr.Zero);
                    if (value is >= 40 and <= 260) bpm = value;
                }
                catch { }

                var start = beats.OrderBy(x => Math.Abs(x - proposedIn)).First();
                // Alleen werkelijk naar de beat schuiven wanneer die in de buurt ligt. Zo blijft
                // de energie/refrein-scan beslissend bij moeilijke live/ambient tracks.
                if (Math.Abs(start - proposedIn) > 1.15) start = proposedIn;

                var desiredEnd = Math.Min(total, start + maxSeconds);
                var minimumEnd = start + Math.Min(4.0, maxSeconds * 0.60);
                var endCandidates = beats.Where(x => x > minimumEnd && x <= desiredEnd + 0.04).ToList();
                var end = endCandidates.Count > 0 ? endCandidates[^1] : Math.Min(total, proposedOut);
                if (end <= start + 1.0) return null;

                // Houd de automatische hook hard binnen de ingestelde maximumduur.
                end = Math.Min(end, start + maxSeconds);
                return new BassBeatSnapResult(start, end, bpm, beats.Count,
                    bpm.HasValue ? $"BASS_FX beat-grid • {bpm.Value:0.0} BPM" : "BASS_FX beat-grid");
            }
            finally
            {
                BassNative197.BASS_StreamFree(stream);
            }
        }
        catch
        {
            // Beatdetectie is een enhancement. Falen mag de bestaande Auto Hook nooit blokkeren.
            return null;
        }
    }
}

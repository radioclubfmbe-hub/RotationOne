using System;
using System.IO;
using System.Linq;
using VersuzMusicPlanner.Models;

namespace VersuzMusicPlanner.Services;

public sealed record MediaTagWriteResult(bool Success, bool Changed, bool RetryRecommended, string AudioPath, string Message);

/// <summary>
/// 1.4.75 – schrijft de gewone bestandstags van MP3-audio bij wanneer metadata in
/// Rotation One verandert. Dit staat los van de mAirList companion MMD: de MMD bevat
/// cue-/mixdata en uitgebreide attributes, terwijl deze writer de standaard ID3-velden
/// bijhoudt die ook buiten mAirList bruikbaar zijn.
///
/// Onbekende/custom ID3 frames worden door TagLibSharp behouden. Rotation One beheert
/// hier bewust alleen de velden die het zelf eenduidig kent: artiest, titel, genre,
/// jaar en BPM. Een locked bestand wordt niet geforceerd; de caller kan het later opnieuw
/// proberen zodra mAirList/de player het bestand heeft vrijgegeven.
/// </summary>
public static class MediaTagSyncService
{
    public static bool SupportsStandardId3(string? audioPath)
        => !string.IsNullOrWhiteSpace(audioPath)
           && Path.GetExtension(audioPath).Equals(".mp3", StringComparison.OrdinalIgnoreCase);

    public static MediaTagWriteResult WriteStandardTags(Song song, string audioPath)
    {
        if (song is null) return new(false, false, false, audioPath ?? "", "Song ontbreekt.");
        if (string.IsNullOrWhiteSpace(audioPath)) return new(false, false, false, "", "Audiopad ontbreekt.");

        string full;
        try { full = Path.GetFullPath(audioPath); }
        catch (Exception ex) { return new(false, false, false, audioPath, ex.Message); }

        if (!File.Exists(full)) return new(false, false, false, full, "Audiobestand bestaat niet.");
        if (!SupportsStandardId3(full))
            return new(true, false, false, full, "Geen MP3: standaard ID3-writeback niet van toepassing.");

        try
        {
            using var media = TagLib.File.Create(full);
            var tag = media.Tag;
            var changed = false;

            var title = (song.Title ?? "").Trim();
            if (!string.Equals(tag.Title ?? "", title, StringComparison.Ordinal))
            {
                tag.Title = title;
                changed = true;
            }

            var artist = (song.Artist ?? "").Trim();
            var performers = string.IsNullOrWhiteSpace(artist) ? Array.Empty<string>() : new[] { artist };
            if (!StringArrayEquals(tag.Performers, performers))
            {
                tag.Performers = performers;
                changed = true;
            }

            var genre = (song.Genre ?? "").Trim();
            var genres = string.IsNullOrWhiteSpace(genre) ? Array.Empty<string>() : new[] { genre };
            if (!StringArrayEquals(tag.Genres, genres))
            {
                tag.Genres = genres;
                changed = true;
            }

            var year = song.Year > 0 ? (uint)Math.Clamp(song.Year, 1, 9999) : 0u;
            if (tag.Year != year)
            {
                tag.Year = year;
                changed = true;
            }

            var bpm = song.Bpm > 0 ? (uint)Math.Clamp(song.Bpm, 1, 999) : 0u;
            if (tag.BeatsPerMinute != bpm)
            {
                tag.BeatsPerMinute = bpm;
                changed = true;
            }

            if (!changed)
                return new(true, false, false, full, "ID3 was al actueel.");

            media.Save();
            return new(true, true, false, full, "ID3 bijgewerkt.");
        }
        catch (UnauthorizedAccessException ex)
        {
            return new(false, false, true, full, ex.Message);
        }
        catch (IOException ex)
        {
            return new(false, false, true, full, ex.Message);
        }
        catch (Exception ex)
        {
            return new(false, false, false, full, ex.Message);
        }
    }

    static bool StringArrayEquals(string[]? left, string[]? right)
    {
        left ??= Array.Empty<string>();
        right ??= Array.Empty<string>();
        return left.Select(x => x?.Trim() ?? "").SequenceEqual(right.Select(x => x?.Trim() ?? ""), StringComparer.Ordinal);
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using VersuzMusicPlanner.Models;
using VersuzMusicPlanner.Services;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    /// <summary>
    /// Normaliseert alleen bestanden in Rotation One's eigen export\songs of export\hooks-map.
    /// Externe/mAirList-bronbestanden worden nooit hernoemd.
    /// </summary>
    string EnsureOwnedExportAudioAsciiPath(string? path, string ownedFolder, List<string>? warnings = null)
    {
        if (string.IsNullOrWhiteSpace(path)) return "";
        string full;
        string folder;
        try
        {
            full = Path.GetFullPath(path);
            folder = Path.GetFullPath(ownedFolder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
        catch { return path; }

        var prefix = folder + Path.DirectorySeparatorChar;
        if (!full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return full;

        var target = Path.Combine(folder, ExportFileNameService.ToAsciiFileName(Path.GetFileName(full)));
        if (string.Equals(full, target, StringComparison.OrdinalIgnoreCase)) return full;

        try
        {
            Directory.CreateDirectory(folder);

            // Belangrijk voor reeds geplande playlists: als het oude Unicode-pad niet meer
            // bestaat maar de ASCII-variant wel, retourneer meteen de echte bestaande file.
            if (!File.Exists(full) && File.Exists(target)) { MairListMmdService.RepointCompanionFilename(target); return target; }

            if (!File.Exists(full)) return full;

            if (File.Exists(target))
            {
                var srcInfo = new FileInfo(full);
                var dstInfo = new FileInfo(target);
                if (srcInfo.Length == dstInfo.Length)
                {
                    // Zelfde exportasset reeds aanwezig. Oude variant opruimen indien mogelijk.
                    try { File.Delete(full); } catch { }
                    MoveCompanionMmdIfNeeded(full, target, overwriteTarget: false);
                    MairListMmdService.RepointCompanionFilename(target);
                    return target;
                }

                target = NextAvailableAsciiSibling(target);
            }

            File.Move(full, target);
            MoveCompanionMmdIfNeeded(full, target, overwriteTarget: true);
            MairListMmdService.RepointCompanionFilename(target);
            return target;
        }
        catch (Exception ex)
        {
            warnings?.Add($"Bestandsnaam kon niet ASCII-veilig worden gemaakt: {Path.GetFileName(full)} • {ex.Message}");
            return File.Exists(target) ? target : full;
        }
    }

    string EnsureHookExportAsciiPath(Song song, double maxSeconds = 10, List<string>? warnings = null)
    {
        if (song is null || string.IsNullOrWhiteSpace(song.HookExportFileName)) return "";
        var old = song.HookExportFileName;
        var normalized = EnsureOwnedExportAudioAsciiPath(old, GetHookExportFolder(), warnings);
        if (!string.IsNullOrWhiteSpace(normalized) && !string.Equals(old, normalized, StringComparison.OrdinalIgnoreCase))
        {
            song.HookExportFileName = normalized;
            // Companion opnieuw schrijven zodat <Filename> exact naar het nieuwe ASCII-pad wijst.
            if (File.Exists(normalized))
            {
                var mmd = MairListMmdService.WriteHookCompanion(song, normalized, maxSeconds);
                if (!mmd.Success) warnings?.Add($"Hook-MMD kon na bestandsmigratie niet worden bijgewerkt voor {song.Display}: {mmd.Message}");
            }
        }
        return song.HookExportFileName;
    }

    string EnsurePlaylistExternalFileAsciiPath(PlaylistItem item, string? file, Song? song, List<string>? warnings = null)
    {
        if (string.IsNullOrWhiteSpace(file)) return "";
        var result = file;

        // Hooks zijn altijd Rotation One-eigendom en moeten in export\hooks 7-bit ASCII zijn.
        if (item.Type.Equals("Hook", StringComparison.OrdinalIgnoreCase)
            || string.Equals(item.PlanningContext, "ListHookClip", StringComparison.OrdinalIgnoreCase))
        {
            result = EnsureOwnedExportAudioAsciiPath(result, GetHookExportFolder(), warnings);
            if (!string.IsNullOrWhiteSpace(result)) item.FileName = result;
            if (song is not null && string.Equals(song.HookExportFileName, file, StringComparison.OrdinalIgnoreCase)) song.HookExportFileName = result;
            return result;
        }

        // Alle audio die Rotation One zelf naar export\songs heeft geïmporteerd krijgt dezelfde behandeling.
        result = EnsureOwnedExportAudioAsciiPath(result, GetSharedExportSongsFolder(), warnings);
        if (!string.IsNullOrWhiteSpace(result) && !string.Equals(result, file, StringComparison.OrdinalIgnoreCase))
        {
            item.FileName = result;
            if (song is not null && song.Id < 0)
            {
                song.FileName = result;
                song.LocalFileName = result;
                song.PathResolutionInfo = "Rotation One gedeelde export\\songs • ASCII-safe";
                SyncSongMmdForExport(song, result);
            }
        }
        return result;
    }


    (int ImportedSongs, int Hooks) MigrateOwnedExportAudioNamesToAscii()
    {
        var imported = 0;
        var hooks = 0;
        var songsFolder = GetSharedExportSongsFolder();
        var hooksFolder = GetHookExportFolder();

        foreach (var song in _songs)
        {
            if (song.Id < 0)
            {
                var beforeFile = song.FileName;
                var beforeLocal = song.LocalFileName;
                var migratedFile = EnsureOwnedExportAudioAsciiPath(beforeFile, songsFolder);
                var migratedLocal = EnsureOwnedExportAudioAsciiPath(beforeLocal, songsFolder);
                if (!string.IsNullOrWhiteSpace(migratedFile)) song.FileName = migratedFile;
                if (!string.IsNullOrWhiteSpace(migratedLocal)) song.LocalFileName = migratedLocal;
                if (!string.Equals(beforeFile, song.FileName, StringComparison.OrdinalIgnoreCase)
                    || !string.Equals(beforeLocal, song.LocalFileName, StringComparison.OrdinalIgnoreCase))
                {
                    song.PathResolutionInfo = "Rotation One gedeelde export\\songs • ASCII-safe";
                    imported++;
                    var audio = File.Exists(song.LocalFileName) ? song.LocalFileName : song.FileName;
                    if (!string.IsNullOrWhiteSpace(audio) && File.Exists(audio)) SyncSongMmdForExport(song, audio);
                }
            }

            if (!string.IsNullOrWhiteSpace(song.HookExportFileName))
            {
                var beforeHook = song.HookExportFileName;
                var migratedHook = EnsureOwnedExportAudioAsciiPath(beforeHook, hooksFolder);
                if (!string.IsNullOrWhiteSpace(migratedHook)) song.HookExportFileName = migratedHook;
                if (!string.Equals(beforeHook, song.HookExportFileName, StringComparison.OrdinalIgnoreCase)) hooks++;
            }
        }

        return (imported, hooks);
    }

    static string NextAvailableAsciiSibling(string desired)
    {
        var folder = Path.GetDirectoryName(desired) ?? ".";
        var stem = Path.GetFileNameWithoutExtension(desired);
        var ext = Path.GetExtension(desired);
        var index = 2;
        var candidate = desired;
        while (File.Exists(candidate)) candidate = Path.Combine(folder, $"{stem} ({index++}){ext}");
        return candidate;
    }

    static void MoveCompanionMmdIfNeeded(string oldAudio, string newAudio, bool overwriteTarget)
    {
        var oldMmd = oldAudio + ".mmd";
        var newMmd = newAudio + ".mmd";
        if (!File.Exists(oldMmd)) return;
        try
        {
            if (File.Exists(newMmd))
            {
                if (overwriteTarget) File.Delete(newMmd);
                else { File.Delete(oldMmd); return; }
            }
            File.Move(oldMmd, newMmd);
        }
        catch { }
    }
}

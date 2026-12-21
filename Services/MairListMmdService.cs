using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Text;
using System.Xml.Linq;
using VersuzMusicPlanner.Models;

namespace VersuzMusicPlanner.Services;

public sealed record MmdWriteResult(bool Success, bool Changed, string MmdPath, string Message);

/// <summary>
/// Read-only snapshot van de playoutmetadata die mAirList uit een companion MMD kan halen.
/// Rotation One gebruikt deze sidecar als enige cuepoint-master voor TPI File-imports, zodat een nieuw Rotation One-bestand
/// niet met andere/oudere cuepunten in de playlist terechtkomt dan in zijn .mmd.
/// </summary>
public sealed record MmdPlaybackSnapshot(
    bool Success,
    string MmdPath,
    string ItemType,
    double? DurationSeconds,
    double? AmplificationDb,
    double? PeakDbfs,
    double? LoudnessLufs,
    IReadOnlyDictionary<string, double> CueMarkers,
    string Message);

/// <summary>
/// Schrijft/actualiseert de companion .mmd van een audiobestand zonder onbekende
/// mAirList-metadata onnodig weg te gooien. Rotation One beheert hier alleen de
/// velden die het zelf kent: artiest, titel, type, duur, gain, audioniveaus en cue-/mixmarkers.
/// </summary>
public static class MairListMmdService
{
    public static string GetMmdPath(string audioPath) => audioPath + ".mmd";

    /// <summary>
    /// Leest de actuele sidecar zoals mAirList die op schijf ziet. Geen database-cache,
    /// geen planner-snapshot: dit is bewust de publicatiebron voor nieuwe/externe bestanden.
    /// Marker keys zijn de native mAirList-types (CueIn, StartNext, FadeOut, CueOut, ...).
    /// </summary>
    public static MmdPlaybackSnapshot ReadPlaybackSnapshot(string audioPath)
    {
        if (string.IsNullOrWhiteSpace(audioPath))
            return new(false, "", "", null, null, null, null, new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase), "Audiopad ontbreekt.");

        string fullAudioPath;
        try { fullAudioPath = Path.GetFullPath(audioPath); }
        catch (Exception ex)
        {
            return new(false, audioPath + ".mmd", "", null, null, null, null, new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase), ex.Message);
        }

        var mmdPath = GetMmdPath(fullAudioPath);
        if (!File.Exists(mmdPath))
            return new(false, mmdPath, "", null, null, null, null, new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase), "Companion MMD ontbreekt.");

        try
        {
            var doc = XDocument.Load(mmdPath);
            var item = FindPlaylistItem(doc.Root) ?? throw new InvalidDataException("MMD bevat geen herkenbaar PlaylistItem.");
            var markers = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            var cueData = Child(item, "CueData");
            if (cueData is not null)
            {
                foreach (var cue in cueData.Elements().Where(x => x.Name.LocalName.Equals("CueDataItem", StringComparison.OrdinalIgnoreCase)))
                {
                    var cls = (string?)cue.Attribute("Class") ?? "Marker";
                    var type = ((string?)cue.Attribute("Type") ?? "").Trim();
                    var rawPosition = ((string?)cue.Attribute("Position") ?? "").Trim();
                    if (!cls.Equals("Marker", StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(type)) continue;
                    if (!double.TryParse(rawPosition, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds) || seconds < 0) continue;
                    // Eén type hoort in een mAirList-item maar één actieve marker te hebben.
                    // Bij oude dubbele waarden nemen we de laatste XML-waarde, net zoals een
                    // expliciete update later in het bestand de eerdere waarde overschrijft.
                    markers[type] = seconds;
                }
            }

            static double? ReadNumber(XElement? parent, string name)
            {
                if (parent is null) return null;
                var value = parent.Elements().FirstOrDefault(x => x.Name.LocalName.Equals(name, StringComparison.OrdinalIgnoreCase))?.Value;
                return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : null;
            }

            var levels = Child(item, "Levels");
            return new(
                true,
                mmdPath,
                Child(item, "Type")?.Value ?? "",
                ReadNumber(item, "Duration"),
                ReadNumber(item, "Amplification"),
                ReadNumber(levels, "Peak"),
                ReadNumber(levels, "Loudness"),
                markers,
                "MMD gelezen.");
        }
        catch (Exception ex)
        {
            return new(false, mmdPath, "", null, null, null, null, new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase), ex.Message);
        }
    }

    /// <summary>
    /// 1.4.67 – schrijft naast een gerenderde hook-MP3 een eigen companion MMD.
    /// De cuepunten zijn relatief aan de korte hookclip (dus Hook/Cue In = 0).
    /// Hierdoor kan mAirList de hook als zelfstandig Music-item behandelen.
    /// De MP3 bevat zijn fade fysiek; Start Next staat op het begin van die fade.
    /// </summary>
    public static MmdWriteResult WriteHookCompanion(Song sourceSong, string hookAudioPath, double maxSeconds = 10)
    {
        if (sourceSong is null) return new(false, false, "", "Bronsong ontbreekt.");
        var range = HookAudioService.ReadHookRange(sourceSong, maxSeconds);
        if (range is null) return new(false, false, GetMmdPath(hookAudioPath), "Hook In/Hook Out ontbreken.");

        var duration = Math.Max(0.01, range.Value.Out - range.Value.In);
        var fadeStart = Math.Clamp(HookAudioService.ResolveFadeStartSeconds(sourceSong, range.Value.In, range.Value.Out), 0, duration);
        var startNext = Math.Clamp(HookAudioService.ResolveStartNextSeconds(sourceSong, range.Value.In, range.Value.Out), 0, fadeStart);
        var hook = new Song
        {
            Id = sourceSong.Id,
            Artist = sourceSong.Artist,
            Title = $"HOOK • {sourceSong.Title}",
            ItemType = "Music",
            Category = "Rotation One / Hooks",
            Duration = TimeSpan.FromSeconds(duration),
            Genre = sourceSong.Genre,
            Year = sourceSong.Year,
            Bpm = sourceSong.Bpm,
            Isrc = sourceSong.Isrc,
            SpotifyIsrc = sourceSong.SpotifyIsrc,
            // 1.4.77: de hook krijgt NIET blind de gemiddelde gain van de volledige song.
            // Een refreinclip kan merkbaar luider zijn dan het songgemiddelde. Hieronder
            // meten we daarom de gerenderde hook zelf en berekenen een eigen R128-correctie.
            GainDb = HookAudioService.InheritSourceGain ? sourceSong.GainDb : 0
        };
        ApplyHookLoudness(hook, sourceSong, hookAudioPath);
        hook.CueMarkers.Add(new CueMarker { Name = "Cue In", Seconds = 0, Source = "Rotation One Hook MMD" });
        hook.CueMarkers.Add(new CueMarker { Name = "Hook In", Seconds = 0, Source = "Rotation One Hook MMD" });
        // 1.4.78: hooks worden voor mAirList bewust als Music geschreven. De interne
        // Rotation One playlisttype-waarde mag "Hook" blijven, maar de companion MMD krijgt
        // <Type>Music</Type>. Zo doorloopt de clip in mAirList dezelfde itemroute als een
        // gewone song. Start Next blijft de playout-trigger; FadeOut/FadeEnd worden niet
        // toegevoegd omdat de korte fade al fysiek in de hook-MP3 zit.
        if (HookAudioService.WriteStartNextToMmd)
            hook.CueMarkers.Add(new CueMarker { Name = "Start Next", Seconds = startNext, Source = "Rotation One Hook MMD" });
        hook.CueMarkers.Add(new CueMarker { Name = "Hook Fade", Seconds = fadeStart, Source = "Rotation One Hook MMD" });
        hook.CueMarkers.Add(new CueMarker { Name = "Hook Out", Seconds = duration, Source = "Rotation One Hook MMD" });
        hook.CueMarkers.Add(new CueMarker { Name = "Cue Out", Seconds = duration, Source = "Rotation One Hook MMD" });
        return WriteOrUpdate(hook, hookAudioPath);
    }

    static void ApplyHookLoudness(Song hook, Song sourceSong, string hookAudioPath)
    {
        // Hergebruik een eerder gemeten hook-LUFS wanneer mogelijk; zo blijft een gewone
        // export snel. Ontbreekt de analyse (oude 1.4.67-1.4.75 MMD), dan meten we één keer.
        double? loudness = null;
        double? peakLinear = null;
        var mmdPath = GetMmdPath(hookAudioPath);
        if (File.Exists(mmdPath))
        {
            try
            {
                var old = XDocument.Load(mmdPath);
                var oldItem = FindPlaylistItem(old.Root);
                var levels = oldItem is null ? null : Child(oldItem, "Levels");
                if (double.TryParse(Child(levels ?? new XElement("x"), "Loudness")?.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var l))
                    loudness = l;
                if (double.TryParse(Child(levels ?? new XElement("x"), "Peak")?.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var peakDb))
                    peakLinear = Math.Pow(10.0, peakDb / 20.0);
            }
            catch { /* oude/defecte MMD: hieronder opnieuw analyseren */ }
        }

        if (!loudness.HasValue)
        {
            var measured = EbuR128LoudnessService.Analyze(hookAudioPath);
            if (measured.Success)
            {
                loudness = measured.LoudnessLufs;
                peakLinear = measured.PeakLinear;
            }
        }

        hook.LoudnessLufs = loudness;
        hook.AudioPeakLinear = peakLinear;
        if (!HookAudioService.InheritSourceGain || !loudness.HasValue) return;

        var target = sourceSong.LoudnessNormalizationTargetLufs ?? HookAudioService.LoudnessTargetLufs;
        var gain = Math.Clamp(target - loudness.Value, -24.0, HookAudioService.LoudnessMaximumBoostDb);
        var peakLimited = false;
        if (gain > 0 && peakLinear.HasValue && peakLinear.Value > 0)
        {
            var peakDbfs = 20.0 * Math.Log10(peakLinear.Value);
            var safeGain = HookAudioService.LoudnessPeakCeilingDbfs - peakDbfs;
            if (gain > safeGain)
            {
                gain = Math.Max(0.0, safeGain);
                peakLimited = true;
            }
        }

        hook.LoudnessNormalizationGainDb = Math.Round(gain, 3);
        hook.LoudnessNormalizationTargetLufs = target;
        hook.LoudnessNormalizationPeakLimited = peakLimited;
    }

    /// <summary>
    /// Herstelt alleen het Filename-veld van een reeds bestaande companion MMD.
    /// Handig wanneer Rotation One een eigen exportbestand naar een ASCII-veilige naam migreert.
    /// Alle andere mAirList-metadata/cuepunten blijven onaangeroerd.
    /// </summary>
    public static MmdWriteResult RepointCompanionFilename(string audioPath)
    {
        if (string.IsNullOrWhiteSpace(audioPath)) return new(false, false, "", "Audiopad ontbreekt.");
        var fullAudioPath = Path.GetFullPath(audioPath);
        var mmdPath = GetMmdPath(fullAudioPath);
        if (!File.Exists(mmdPath)) return new(true, false, mmdPath, "Geen companion MMD aanwezig.");
        try
        {
            var doc = XDocument.Load(mmdPath, LoadOptions.PreserveWhitespace);
            var item = FindPlaylistItem(doc.Root) ?? throw new InvalidDataException("Bestaande MMD bevat geen herkenbaar PlaylistItem.");
            UpsertElement(item, "Filename", fullAudioPath, "FileName");
            var newText = Serialize(doc);
            var oldText = File.ReadAllText(mmdPath);
            if (string.Equals(oldText, newText, StringComparison.Ordinal))
                return new(true, false, mmdPath, "MMD-bestandspad was al actueel.");
            var temp = mmdPath + ".rotationone.tmp";
            File.WriteAllText(temp, newText, new UTF8Encoding(false));
            File.Move(temp, mmdPath, true);
            return new(true, true, mmdPath, "MMD-bestandspad bijgewerkt.");
        }
        catch (Exception ex)
        {
            return new(false, false, mmdPath, ex.Message);
        }
    }

    public static MmdWriteResult WriteOrUpdate(Song song, string audioPath)
    {
        if (song is null) return new(false, false, "", "Song ontbreekt.");
        if (string.IsNullOrWhiteSpace(audioPath)) return new(false, false, "", "Audiopad ontbreekt.");

        var fullAudioPath = Path.GetFullPath(audioPath);
        if (!File.Exists(fullAudioPath)) return new(false, false, GetMmdPath(fullAudioPath), "Audiobestand bestaat niet.");

        var mmdPath = GetMmdPath(fullAudioPath);
        try
        {
            XDocument doc;
            XElement item;
            if (File.Exists(mmdPath))
            {
                doc = XDocument.Load(mmdPath, LoadOptions.PreserveWhitespace);
                item = FindPlaylistItem(doc.Root) ?? throw new InvalidDataException("Bestaande MMD bevat geen herkenbaar PlaylistItem.");
            }
            else
            {
                item = new XElement("PlaylistItem",
                    new XAttribute("Class", "File"),
                    new XAttribute("ID", Guid.NewGuid().ToString("B").ToUpperInvariant()),
                    new XAttribute("State", "Normal"));
                doc = new XDocument(new XDeclaration("1.0", "utf-8", "yes"), item);
            }

            UpsertElement(item, "Filename", fullAudioPath, "FileName");
            UpsertElement(item, "Artist", song.Artist ?? "");
            UpsertElement(item, "Title", song.Title ?? "");
            UpsertElement(item, "Type", MapItemType(song.ItemType));
            if (song.Duration > TimeSpan.Zero)
                UpsertElement(item, "Duration", song.Duration.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture));

            // 1.4.56: wanneer Rotation One R128 heeft geanalyseerd, krijgt de berekende
            // playoutcorrectie voorrang. Negatief betekent zachter afspelen, positief luider.
            // Zonder LUFS-normalisatie blijft een eventueel handmatig GainDb-veld de fallback.
            if (song.LoudnessNormalizationGainDb.HasValue)
                UpsertElement(item, "Amplification", song.LoudnessNormalizationGainDb.Value.ToString("0.###", CultureInfo.InvariantCulture));
            else if (Math.Abs(song.GainDb) > 0.0001)
                UpsertElement(item, "Amplification", song.GainDb.ToString("0.###", CultureInfo.InvariantCulture));
            else
                RemoveElement(item, "Amplification");

            UpdateLevels(item, song);
            UpdateCueData(item, song);

            // 1.4.75: alle metadata die Rotation One werkelijk beheert wordt als
            // mAirList-attribute bijgewerkt. Bestaande onbekende/custom attributes
            // blijven intact; alleen deze expliciet beheerde namen worden vervangen.
            UpsertAttribute(item, "RotationOneManaged", "1");
            UpsertAttribute(item, "RotationOneVersion", VersuzMusicPlanner.AppVersion1544.Current);
            UpsertAttribute(item, "Genre", song.Genre);
            UpsertAttribute(item, "Year", song.Year > 0 ? song.Year.ToString(CultureInfo.InvariantCulture) : "");
            UpsertAttribute(item, "BPM", song.Bpm > 0 ? song.Bpm.ToString(CultureInfo.InvariantCulture) : "");
            UpsertAttribute(item, "ISRC", !string.IsNullOrWhiteSpace(song.Isrc) ? song.Isrc : song.SpotifyIsrc);
            UpsertAttribute(item, "Language", song.Language);
            UpsertAttribute(item, "Energy", song.Energy > 0 ? song.Energy.ToString(CultureInfo.InvariantCulture) : "");
            UpsertAttribute(item, "Mood", song.Mood);
            UpsertAttribute(item, "Era", song.Era);
            UpsertAttribute(item, "Gender", song.Gender);
            UpsertAttribute(item, "SoundCode", song.SoundCode);
            UpsertAttribute(item, "ArtistGroup", song.ArtistGroup);
            UpsertAttribute(item, "TitleGroup", song.TitleGroup);
            UpsertAttribute(item, "Popularity", song.PopularityScore > 0 ? song.PopularityScore.ToString(CultureInfo.InvariantCulture) : "");
            UpsertAttribute(item, "Label", song.DiscogsLabel);
            UpsertAttribute(item, "Country", song.DiscogsCountry);
            UpsertAttribute(item, "DiscogsGenre", song.DiscogsGenres);
            UpsertAttribute(item, "DiscogsStyle", song.DiscogsStyles);
            UpsertAttribute(item, "LastFmTags", song.LastFmTags);

            Directory.CreateDirectory(Path.GetDirectoryName(mmdPath) ?? ".");
            var newText = Serialize(doc);
            var oldText = File.Exists(mmdPath) ? File.ReadAllText(mmdPath) : null;
            // Na de eerste normaliserende schrijfbeurt blijft onze serialisatie stabiel.
            // Vergelijk exact: whitespace binnen metadatawaarden mag nooit worden samengevouwen.
            if (oldText is not null && string.Equals(oldText, newText, StringComparison.Ordinal))
                return new(true, false, mmdPath, "MMD was al actueel.");

            var temp = mmdPath + ".rotationone.tmp";
            File.WriteAllText(temp, newText, new UTF8Encoding(false));
            File.Move(temp, mmdPath, true);
            return new(true, true, mmdPath, "MMD bijgewerkt.");
        }
        catch (Exception ex)
        {
            return new(false, false, mmdPath, ex.Message);
        }
    }

    static XElement? FindPlaylistItem(XElement? root)
    {
        if (root is null) return null;
        if (root.Name.LocalName.Equals("PlaylistItem", StringComparison.OrdinalIgnoreCase)) return root;
        var direct = root.Elements().FirstOrDefault(x => x.Name.LocalName.Equals("PlaylistItem", StringComparison.OrdinalIgnoreCase));
        if (direct is not null) return direct;
        var nested = root.Descendants().FirstOrDefault(x => x.Name.LocalName.Equals("PlaylistItem", StringComparison.OrdinalIgnoreCase));
        if (nested is not null) return nested;

        // Oudere/vereenvoudigde MMD's kunnen de itemvelden rechtstreeks aan de root hangen.
        if (root.Elements().Any(x => x.Name.LocalName.Equals("Filename", StringComparison.OrdinalIgnoreCase)
                                  || x.Name.LocalName.Equals("FileName", StringComparison.OrdinalIgnoreCase)
                                  || x.Name.LocalName.Equals("CueData", StringComparison.OrdinalIgnoreCase)))
            return root;
        return null;
    }

    static void UpdateLevels(XElement item, Song song)
    {
        // mAirList bewaart audio-analyse in <Levels>. Schrijf alleen waarden die
        // Rotation One werkelijk heeft gemeten; bestaande TruePeak/andere velden
        // worden bewust behouden wanneer Rotation One ze niet opnieuw berekent.
        if (!song.LoudnessLufs.HasValue && !song.AudioPeakLinear.HasValue) return;

        var levels = Child(item, "Levels");
        if (levels is null)
        {
            levels = new XElement("Levels");
            item.Add(levels);
        }

        if (song.AudioPeakLinear.HasValue && song.AudioPeakLinear.Value > 0)
        {
            // mAirList serialiseert Peak in dBFS (bv. -2.557), niet als lineaire samplewaarde.
            var peakDbfs = 20.0 * Math.Log10(song.AudioPeakLinear.Value);
            UpsertElement(levels, "Peak", peakDbfs.ToString("0.###", CultureInfo.InvariantCulture));
        }

        if (song.LoudnessLufs.HasValue)
            UpsertElement(levels, "Loudness", song.LoudnessLufs.Value.ToString("0.###", CultureInfo.InvariantCulture));
    }

    static void UpdateCueData(XElement item, Song song)
    {
        var cueData = Child(item, "CueData");
        if (cueData is null)
        {
            cueData = new XElement("CueData");
            item.Add(cueData);
        }

        // Alleen de marker-types vervangen die Rotation One werkelijk beheert.
        // Onbekende/custom mAirList CueData-items blijven hierdoor intact.
        var managedTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "CueIn", "FadeIn", "Ramp1", "Ramp2", "Ramp3", "HookIn", "HookFade", "HookOut",
            "LoopIn", "LoopOut", "Outro", "StartNext", "FadeOut", "FadeEnd", "CueOut", "Anchor"
        };
        cueData.Elements().Where(x => x.Name.LocalName.Equals("CueDataItem", StringComparison.OrdinalIgnoreCase)
            && ((string?)x.Attribute("Class") ?? "Marker").Equals("Marker", StringComparison.OrdinalIgnoreCase)
            && managedTypes.Contains((string?)x.Attribute("Type") ?? "")).Remove();

        foreach (var marker in song.CueMarkers
            .Where(x => x.Seconds >= 0 && !string.IsNullOrWhiteSpace(x.Name))
            .Select(x => new { Type = CueType(x.Name), x.Seconds })
            .Where(x => !string.IsNullOrWhiteSpace(x.Type))
            .GroupBy(x => x.Type, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.OrderBy(x => x.Seconds).First())
            .OrderBy(x => x.Seconds))
        {
            cueData.Add(new XElement("CueDataItem",
                new XAttribute("Class", "Marker"),
                new XAttribute("Type", marker.Type),
                new XAttribute("Position", marker.Seconds.ToString("0.###", CultureInfo.InvariantCulture))));
        }

        if (!cueData.Elements().Any()) cueData.Remove();
    }

    static string CueType(string value)
    {
        var canonical = (value ?? "").Trim().Replace(" ", "", StringComparison.OrdinalIgnoreCase);
        return canonical.ToLowerInvariant() switch
        {
            "cuein" => "CueIn",
            "fadein" => "FadeIn",
            "ramp1" => "Ramp1",
            "ramp2" => "Ramp2",
            "ramp3" => "Ramp3",
            "hookin" => "HookIn",
            "hookfade" => "HookFade",
            "hookout" => "HookOut",
            "loopin" => "LoopIn",
            "loopout" => "LoopOut",
            "outro" => "Outro",
            "startnext" => "StartNext",
            "fadeout" => "FadeOut",
            "fadeend" => "FadeEnd",
            "cueout" => "CueOut",
            "anchor" => "Anchor",
            _ => ""
        };
    }

    static string MapItemType(string? value)
    {
        var type = value ?? "";
        if (type.Contains("jingle", StringComparison.OrdinalIgnoreCase) || type.Contains("sweeper", StringComparison.OrdinalIgnoreCase)
            || type.Contains("imaging", StringComparison.OrdinalIgnoreCase) || type.Contains("liner", StringComparison.OrdinalIgnoreCase)
            || type.Contains("promo", StringComparison.OrdinalIgnoreCase)) return "Jingle";
        if (type.Contains("news", StringComparison.OrdinalIgnoreCase) || type.Contains("nieuws", StringComparison.OrdinalIgnoreCase)) return "News";
        if (type.Contains("advert", StringComparison.OrdinalIgnoreCase) || type.Contains("reclame", StringComparison.OrdinalIgnoreCase)
            || type.Contains("commercial", StringComparison.OrdinalIgnoreCase)) return "Advertising";
        if (type.Contains("music", StringComparison.OrdinalIgnoreCase) || type.Contains("muziek", StringComparison.OrdinalIgnoreCase)
            || type.Contains("song", StringComparison.OrdinalIgnoreCase)) return "Music";
        return string.IsNullOrWhiteSpace(type) ? "Unknown" : type;
    }

    static XElement? Child(XElement parent, params string[] names)
        => parent.Elements().FirstOrDefault(x => names.Any(n => x.Name.LocalName.Equals(n, StringComparison.OrdinalIgnoreCase)));

    static void UpsertElement(XElement parent, string preferredName, string value, params string[] aliases)
    {
        var names = new[] { preferredName }.Concat(aliases).ToArray();
        var element = Child(parent, names);
        if (element is null)
        {
            element = new XElement(preferredName);
            parent.Add(element);
        }
        element.Value = value ?? "";
    }

    static void RemoveElement(XElement parent, params string[] names)
        => parent.Elements().Where(x => names.Any(n => x.Name.LocalName.Equals(n, StringComparison.OrdinalIgnoreCase))).Remove();

    static void UpsertAttribute(XElement item, string name, string? value)
    {
        var attributes = Child(item, "Attributes");
        var row = attributes?.Elements().FirstOrDefault(x => x.Name.LocalName.Equals("Item", StringComparison.OrdinalIgnoreCase)
            && Child(x, "Name")?.Value.Equals(name, StringComparison.OrdinalIgnoreCase) == true);

        if (string.IsNullOrWhiteSpace(value))
        {
            row?.Remove();
            if (attributes is not null && !attributes.Elements().Any()) attributes.Remove();
            return;
        }

        if (attributes is null)
        {
            attributes = new XElement("Attributes");
            item.Add(attributes);
        }
        if (row is null)
        {
            row = new XElement("Item", new XElement("Name", name), new XElement("Value", value.Trim()));
            attributes.Add(row);
        }
        else
        {
            var valueElement = Child(row, "Value");
            if (valueElement is null) row.Add(new XElement("Value", value.Trim()));
            else valueElement.Value = value.Trim();
        }
    }

    static string Serialize(XDocument doc)
    {
        using var sw = new Utf8StringWriter();
        doc.Save(sw, SaveOptions.None);
        return sw.ToString();
    }


    sealed class Utf8StringWriter : StringWriter
    {
        public override Encoding Encoding => new UTF8Encoding(false);
    }
}

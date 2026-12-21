using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace VersuzMusicPlanner.Services;

public sealed class LastFmLookupResult
{
    public string Artist { get; init; } = "";
    public string Title { get; init; } = "";
    public string MusicBrainzId { get; init; } = "";
    public string Url { get; init; } = "";
    public string Tags { get; init; } = "";
    public long Listeners { get; init; }
    public long PlayCount { get; init; }
    public string Summary { get; init; } = "";
    public string LanguageHint { get; init; } = "";
    public string MatchStrategy { get; init; } = "";
}

public sealed class LastFmLookupService
{
    static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(20) };

    public async Task<LastFmLookupResult?> GetTrackInfoAsync(string artist, string title, string apiKey, CancellationToken token = default)
    {
        if (string.IsNullOrWhiteSpace(apiKey) || string.IsNullOrWhiteSpace(artist) || string.IsNullOrWhiteSpace(title)) return null;

        var cleanArtist = CleanArtist(artist);
        var cleanTitle = CleanTitle(title);
        var attempts = new List<(string Artist, string Title, string Strategy)>();
        void AddAttempt(string a, string t, string strategy)
        {
            if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(t)) return;
            if (attempts.Any(x => x.Artist.Equals(a, StringComparison.OrdinalIgnoreCase) && x.Title.Equals(t, StringComparison.OrdinalIgnoreCase))) return;
            attempts.Add((a.Trim(), t.Trim(), strategy));
        }

        AddAttempt(artist, title, "exact");
        AddAttempt(cleanArtist, cleanTitle, "opgeschoond");

        foreach (var attempt in attempts)
        {
            var direct = await GetInfoCoreAsync(attempt.Artist, attempt.Title, apiKey, token).ConfigureAwait(false);
            if (direct is not null) return WithStrategy(direct, attempt.Strategy);
        }

        // Last.fm is gevoelig voor bestandsnamen zoals "- Later bitches" of
        // toevoegingen als "(Official Video)". Als getInfo niets vindt, zoeken we
        // eerst een kandidaat en vragen we daarna de volledige trackinfo op.
        var candidate = await SearchBestAsync(cleanArtist, cleanTitle, apiKey, token).ConfigureAwait(false);
        if (candidate is not null)
        {
            var resolved = await GetInfoCoreAsync(candidate.Value.Artist, candidate.Value.Title, apiKey, token).ConfigureAwait(false);
            if (resolved is not null) return WithStrategy(resolved, "Last.fm zoekmatch");
        }
        return null;
    }

    static LastFmLookupResult WithStrategy(LastFmLookupResult source, string strategy) => new()
    {
        Artist = source.Artist,
        Title = source.Title,
        MusicBrainzId = source.MusicBrainzId,
        Url = source.Url,
        Tags = source.Tags,
        Listeners = source.Listeners,
        PlayCount = source.PlayCount,
        Summary = source.Summary,
        LanguageHint = source.LanguageHint,
        MatchStrategy = strategy
    };

    async Task<LastFmLookupResult?> GetInfoCoreAsync(string artist, string title, string apiKey, CancellationToken token)
    {
        var url = "https://ws.audioscrobbler.com/2.0/?method=track.getInfo&format=json&autocorrect=1" +
                  "&api_key=" + Uri.EscapeDataString(apiKey.Trim()) +
                  "&artist=" + Uri.EscapeDataString(artist.Trim()) +
                  "&track=" + Uri.EscapeDataString(title.Trim());
        using var response = await Client.GetAsync(url, token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token).ConfigureAwait(false));
        if (doc.RootElement.TryGetProperty("error", out var errorNode))
        {
            var code = errorNode.TryGetInt32(out var parsed) ? parsed : 0;
            var message = doc.RootElement.TryGetProperty("message", out var messageNode) ? messageNode.GetString() ?? "Onbekende Last.fm-fout" : "Onbekende Last.fm-fout";
            // Error 6 = track not found: caller mag dan de zoekfallback proberen.
            if (code == 6) return null;
            throw new InvalidOperationException($"Last.fm fout {code}: {message}");
        }
        if (!doc.RootElement.TryGetProperty("track", out var track)) return null;

        var tags = new List<string>();
        if (track.TryGetProperty("toptags", out var topTags) && topTags.TryGetProperty("tag", out var tagArray) && tagArray.ValueKind == JsonValueKind.Array)
        {
            foreach (var tag in tagArray.EnumerateArray().Take(12))
                if (tag.TryGetProperty("name", out var n) && !string.IsNullOrWhiteSpace(n.GetString())) tags.Add(n.GetString()!);
        }

        static long Long(JsonElement parent, string name)
        {
            if (!parent.TryGetProperty(name, out var value)) return 0;
            if (value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var numeric)) return numeric;
            if (value.ValueKind == JsonValueKind.String && long.TryParse(value.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)) return parsed;
            return 0;
        }
        static string Text(JsonElement parent, string name)
            => parent.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";

        var artistName = "";
        if (track.TryGetProperty("artist", out var artistNode)) artistName = Text(artistNode, "name");
        var summary = "";
        if (track.TryGetProperty("wiki", out var wiki)) summary = Text(wiki, "summary");
        var tagText = string.Join(", ", tags.Distinct(StringComparer.OrdinalIgnoreCase));

        return new LastFmLookupResult
        {
            Artist = artistName,
            Title = Text(track, "name"),
            MusicBrainzId = Text(track, "mbid"),
            Url = Text(track, "url"),
            Tags = tagText,
            Listeners = Long(track, "listeners"),
            PlayCount = Long(track, "playcount"),
            Summary = summary,
            LanguageHint = LanguageFromTags(tags)
        };
    }

    async Task<(string Artist, string Title)?> SearchBestAsync(string artist, string title, string apiKey, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(title)) return null;
        var url = "https://ws.audioscrobbler.com/2.0/?method=track.search&format=json&limit=10" +
                  "&api_key=" + Uri.EscapeDataString(apiKey.Trim()) +
                  "&track=" + Uri.EscapeDataString(title.Trim()) +
                  (string.IsNullOrWhiteSpace(artist) ? "" : "&artist=" + Uri.EscapeDataString(artist.Trim()));
        using var response = await Client.GetAsync(url, token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token).ConfigureAwait(false));
        if (doc.RootElement.TryGetProperty("error", out var errorNode))
        {
            var code = errorNode.TryGetInt32(out var parsed) ? parsed : 0;
            var message = doc.RootElement.TryGetProperty("message", out var messageNode) ? messageNode.GetString() ?? "Onbekende Last.fm-fout" : "Onbekende Last.fm-fout";
            throw new InvalidOperationException($"Last.fm fout {code}: {message}");
        }
        if (!doc.RootElement.TryGetProperty("results", out var results) ||
            !results.TryGetProperty("trackmatches", out var matches) ||
            !matches.TryGetProperty("track", out var tracks) || tracks.ValueKind != JsonValueKind.Array) return null;

        (string Artist, string Title, double Score)? best = null;
        foreach (var row in tracks.EnumerateArray())
        {
            var foundTitle = row.TryGetProperty("name", out var titleNode) ? titleNode.GetString() ?? "" : "";
            var foundArtist = row.TryGetProperty("artist", out var artistNode) ? artistNode.GetString() ?? "" : "";
            if (string.IsNullOrWhiteSpace(foundTitle) || string.IsNullOrWhiteSpace(foundArtist)) continue;
            var titleScore = Similarity(foundTitle, title);
            var artistScore = string.IsNullOrWhiteSpace(artist) ? 1.0 : Similarity(foundArtist, artist);
            var score = titleScore * 0.62 + artistScore * 0.38;
            if (score < 0.58) continue;
            if (best is null || score > best.Value.Score) best = (foundArtist, foundTitle, score);
        }
        return best is null ? null : (best.Value.Artist, best.Value.Title);
    }

    static readonly Regex WhitespaceRegex = new(@"\s+", RegexOptions.Compiled);
    static readonly Regex FeatSuffixRegex = new(@"\s+(?:feat\.?|ft\.?|featuring)\s+.*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    static readonly Regex VideoSuffixRegex = new(@"\s*[\[(](?:official\s*(?:music\s*)?video|official\s*audio|lyrics?|lyric\s*video|visuali[sz]er|radio\s*edit)[^\])]*[\])]\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    static readonly Regex WordTokenRegex = new(@"[\p{L}\p{N}]+", RegexOptions.Compiled);

    static string CleanArtist(string value)
    {
        var text = WhitespaceRegex.Replace(value ?? "", " ").Trim(' ', '-', '–', '—', '_');
        return FeatSuffixRegex.Replace(text, "").Trim();
    }

    static string CleanTitle(string value)
    {
        var text = WhitespaceRegex.Replace(value ?? "", " ").Trim(' ', '-', '–', '—', '_');
        text = VideoSuffixRegex.Replace(text, "");
        return text.Trim(' ', '-', '–', '—', '_');
    }

    static double Similarity(string left, string right)
    {
        static HashSet<string> Tokens(string input) => WordTokenRegex.Matches(input.ToLowerInvariant())
            .Select(x => x.Value).Where(x => x.Length > 1).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var a = Tokens(left); var b = Tokens(right);
        if (a.Count == 0 || b.Count == 0) return left.Equals(right, StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        var intersection = a.Count(x => b.Contains(x));
        var union = a.Union(b).Count();
        return union == 0 ? 0 : (double)intersection / union;
    }

    static string LanguageFromTags(IEnumerable<string> tags)
    {
        foreach (var raw in tags.Select(x => x.Trim().ToLowerInvariant()))
        {
            if (raw is "dutch" or "nederlands" or "nederlandstalig") return "Nederlands";
            if (raw is "english" or "engels") return "Engels";
            if (raw is "french" or "français" or "francais" or "frans") return "Frans";
            if (raw is "german" or "deutsch" or "duits") return "Duits";
            if (raw is "spanish" or "español" or "espanol" or "spaans") return "Spaans";
            if (raw is "italian" or "italiano" or "italiaans") return "Italiaans";
            if (raw is "portuguese" or "português" or "portugues" or "portugees") return "Portugees";
            if (raw is "instrumental" or "instrumentaal") return "Geen lyrics";
        }
        return "";
    }
}

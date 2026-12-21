using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace VersuzMusicPlanner.Services;

public sealed class MusicBrainzLookupResult
{
    public string RecordingId { get; set; } = "";
    public string Artist { get; set; } = "";
    public string Title { get; set; } = "";
    public string FirstReleaseDate { get; set; } = "";
    public string Isrc { get; set; } = "";
    public string ReleaseTitle { get; set; } = "";
    public string GenreTags { get; set; } = "";
    public int Score { get; set; }
    public string Display => $"{Artist} – {Title}" + (string.IsNullOrWhiteSpace(FirstReleaseDate) ? "" : $" ({FirstReleaseDate})") + $" • {Score}%";
}

public sealed class MusicBrainzLookupService
{
    readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(20) };
    DateTime _lastRequestUtc = DateTime.MinValue;
    readonly SemaphoreSlim _gate = new(1, 1);

    public async Task<List<MusicBrainzLookupResult>> SearchAsync(string artist, string title, string contact, CancellationToken token = default)
    {
        await _gate.WaitAsync(token);
        try
        {
            var wait = TimeSpan.FromSeconds(1.05) - (DateTime.UtcNow - _lastRequestUtc);
            if (wait > TimeSpan.Zero) await Task.Delay(wait, token);
            _lastRequestUtc = DateTime.UtcNow;

            _http.DefaultRequestHeaders.UserAgent.Clear();
            var safeContact = string.IsNullOrWhiteSpace(contact) ? "support@versuzradio.local" : contact.Trim();
            _http.DefaultRequestHeaders.UserAgent.ParseAdd($"VersuzMusicPlanner/{VersuzMusicPlanner.AppVersion1544.Current} ({safeContact})");
            var query = Uri.EscapeDataString($"recording:\"{title}\" AND artist:\"{artist}\"");
            var url = $"https://musicbrainz.org/ws/2/recording/?query={query}&fmt=json&limit=5&inc=artists+releases+release-groups+isrcs+genres+tags";
            using var response = await _http.GetAsync(url, token);
            response.EnsureSuccessStatusCode();
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token));
            var rows = new List<MusicBrainzLookupResult>();
            if (!doc.RootElement.TryGetProperty("recordings", out var recordings)) return rows;
            foreach (var r in recordings.EnumerateArray())
            {
                var item = new MusicBrainzLookupResult
                {
                    RecordingId = r.TryGetProperty("id", out var id) ? id.GetString() ?? "" : "",
                    Title = r.TryGetProperty("title", out var t) ? t.GetString() ?? "" : "",
                    FirstReleaseDate = r.TryGetProperty("first-release-date", out var d) ? d.GetString() ?? "" : "",
                    Score = r.TryGetProperty("score", out var sc) ? ReadInt(sc) : 0
                };
                if (r.TryGetProperty("artist-credit", out var credits))
                {
                    var names = new List<string>();
                    foreach (var c in credits.EnumerateArray()) if (c.TryGetProperty("name", out var n) && !string.IsNullOrWhiteSpace(n.GetString())) names.Add(n.GetString()!);
                    item.Artist = string.Join(" & ", names);
                }
                if (r.TryGetProperty("isrcs", out var isrcs) && isrcs.GetArrayLength() > 0) item.Isrc = isrcs[0].GetString() ?? "";
                if (r.TryGetProperty("releases", out var releases) && releases.ValueKind == JsonValueKind.Array && releases.GetArrayLength() > 0)
                {
                    var release = releases[0];
                    if (release.TryGetProperty("title", out var rt)) item.ReleaseTitle = rt.GetString() ?? "";
                }
                var genreNames = new List<string>();
                if (r.TryGetProperty("genres", out var genres) && genres.ValueKind == JsonValueKind.Array)
                    foreach (var g in genres.EnumerateArray()) if (g.TryGetProperty("name", out var n) && !string.IsNullOrWhiteSpace(n.GetString())) genreNames.Add(n.GetString()!);
                if (r.TryGetProperty("tags", out var tags) && tags.ValueKind == JsonValueKind.Array)
                    foreach (var g in tags.EnumerateArray()) if (g.TryGetProperty("name", out var n) && !string.IsNullOrWhiteSpace(n.GetString())) genreNames.Add(n.GetString()!);
                item.GenreTags = string.Join(", ", genreNames.Distinct(StringComparer.OrdinalIgnoreCase).Take(8));
                rows.Add(item);
            }
            return rows;
        }
        finally { _gate.Release(); }
    }
    public async Task<string> GetLyricsLanguageAsync(string recordingId, string contact, CancellationToken token = default)
    {
        if (string.IsNullOrWhiteSpace(recordingId)) return "";
        await _gate.WaitAsync(token);
        try
        {
            async Task WaitRateLimitAsync()
            {
                var wait = TimeSpan.FromSeconds(1.05) - (DateTime.UtcNow - _lastRequestUtc);
                if (wait > TimeSpan.Zero) await Task.Delay(wait, token);
                _lastRequestUtc = DateTime.UtcNow;
            }
            void SetUserAgent()
            {
                _http.DefaultRequestHeaders.UserAgent.Clear();
                var safeContact = string.IsNullOrWhiteSpace(contact) ? "support@versuzradio.local" : contact.Trim();
                _http.DefaultRequestHeaders.UserAgent.ParseAdd($"VersuzMusicPlanner/{VersuzMusicPlanner.AppVersion1544.Current} ({safeContact})");
            }

            SetUserAgent();
            await WaitRateLimitAsync();
            using var recordingResponse = await _http.GetAsync($"https://musicbrainz.org/ws/2/recording/{Uri.EscapeDataString(recordingId)}?inc=work-rels&fmt=json", token);
            recordingResponse.EnsureSuccessStatusCode();
            using var recordingDoc = JsonDocument.Parse(await recordingResponse.Content.ReadAsStringAsync(token));
            if (!recordingDoc.RootElement.TryGetProperty("relations", out var relations) || relations.ValueKind != JsonValueKind.Array) return "";

            var workIds = new List<string>();
            var directCodes = new List<string>();
            foreach (var relation in relations.EnumerateArray())
            {
                if (!relation.TryGetProperty("work", out var work) || work.ValueKind != JsonValueKind.Object) continue;
                if (work.TryGetProperty("id", out var idNode) && !string.IsNullOrWhiteSpace(idNode.GetString())) workIds.Add(idNode.GetString()!);
                if (work.TryGetProperty("language", out var languageNode) && languageNode.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(languageNode.GetString())) directCodes.Add(languageNode.GetString()!);
                if (work.TryGetProperty("languages", out var languagesNode) && languagesNode.ValueKind == JsonValueKind.Array)
                    foreach (var lang in languagesNode.EnumerateArray()) if (lang.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(lang.GetString())) directCodes.Add(lang.GetString()!);
            }

            var codes = new List<string>(directCodes);
            foreach (var workId in workIds.Distinct(StringComparer.OrdinalIgnoreCase).Take(3))
            {
                SetUserAgent();
                await WaitRateLimitAsync();
                using var workResponse = await _http.GetAsync($"https://musicbrainz.org/ws/2/work/{Uri.EscapeDataString(workId)}?fmt=json", token);
                if (!workResponse.IsSuccessStatusCode) continue;
                using var workDoc = JsonDocument.Parse(await workResponse.Content.ReadAsStringAsync(token));
                if (workDoc.RootElement.TryGetProperty("language", out var languageNode) && languageNode.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(languageNode.GetString()))
                    codes.Add(languageNode.GetString()!);
                if (workDoc.RootElement.TryGetProperty("languages", out var languagesNode) && languagesNode.ValueKind == JsonValueKind.Array)
                    foreach (var lang in languagesNode.EnumerateArray()) if (lang.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(lang.GetString())) codes.Add(lang.GetString()!);
            }

            return string.Join(", ", codes.Select(LanguageDisplayName).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase));
        }
        finally { _gate.Release(); }
    }

    static string LanguageDisplayName(string code) => code.Trim().ToLowerInvariant() switch
    {
        "nld" or "dut" => "Nederlands",
        "eng" => "Engels",
        "fra" or "fre" => "Frans",
        "deu" or "ger" => "Duits",
        "spa" => "Spaans",
        "ita" => "Italiaans",
        "por" => "Portugees",
        "jpn" => "Japans",
        "kor" => "Koreaans",
        "zho" or "chi" => "Chinees",
        "zxx" => "Geen lyrics",
        "mul" => "Meertalig",
        _ => code.Trim()
    };

    static int ReadInt(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var numeric)) return numeric;
        if (value.ValueKind == JsonValueKind.String && int.TryParse(value.GetString(), out var textNumber)) return textNumber;
        return 0;
    }

}

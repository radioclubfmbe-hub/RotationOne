using System.Net.Http;
using System.Threading;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using VersuzMusicPlanner.Models;

namespace VersuzMusicPlanner.Services;

public sealed class SpotifyLookupService
{
    readonly HttpClient _http = new();

    public async Task<List<SpotifyTrackInfo>> SearchAsync(string clientId, string clientSecret, string artist, string title, CancellationToken token = default)
    {
        var accessToken = await GetAccessTokenAsync(clientId, clientSecret, token);
        var queryText = string.Join(" ", new[] { artist, title }.Where(x => !string.IsNullOrWhiteSpace(x)));
        var strict = Uri.EscapeDataString($"track:{title} artist:{artist}");
        var broad = Uri.EscapeDataString(queryText);
        var result = await SearchTracksAsync(accessToken, strict, token);
        if (result.Count < 3 && !string.IsNullOrWhiteSpace(broad))
        {
            var extra = await SearchTracksAsync(accessToken, broad, token);
            foreach (var row in extra.Where(x => result.All(y => y.Id != x.Id))) result.Add(row);
        }
        await EnrichAsync(accessToken, result, token);
        return result.Take(20).ToList();
    }

    async Task<string> GetAccessTokenAsync(string clientId, string clientSecret, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret))
            throw new InvalidOperationException("Vul eerst Spotify Client ID en Client Secret in bij Settings.");
        var basic = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{clientId}:{clientSecret}"));
        using var tokenRequest = new HttpRequestMessage(HttpMethod.Post, "https://accounts.spotify.com/api/token");
        tokenRequest.Headers.Authorization = new AuthenticationHeaderValue("Basic", basic);
        tokenRequest.Content = new FormUrlEncodedContent(new Dictionary<string,string> { ["grant_type"] = "client_credentials" });
        using var tokenResponse = await _http.SendAsync(tokenRequest, token);
        if (!tokenResponse.IsSuccessStatusCode) throw new InvalidOperationException($"Spotify-login mislukt: {tokenResponse.StatusCode}");
        using var tokenDoc = JsonDocument.Parse(await tokenResponse.Content.ReadAsStringAsync(token));
        return tokenDoc.RootElement.GetProperty("access_token").GetString() ?? "";
    }

    async Task<List<SpotifyTrackInfo>> SearchTracksAsync(string accessToken, string query, CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"https://api.spotify.com/v1/search?q={query}&type=track&limit=20");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await _http.SendAsync(request, token);
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException($"Spotify-zoekopdracht mislukt: {response.StatusCode}");
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token));
        var result = new List<SpotifyTrackInfo>();
        if (!doc.RootElement.TryGetProperty("tracks", out var tracks) || !tracks.TryGetProperty("items", out var items)) return result;
        foreach (var item in items.EnumerateArray())
        {
            var artists = item.TryGetProperty("artists", out var a) ? string.Join(", ", a.EnumerateArray().Select(x => x.GetProperty("name").GetString())) : "";
            var album = item.TryGetProperty("album", out var al) ? al : default;
            var image = "";
            if (album.ValueKind == JsonValueKind.Object && album.TryGetProperty("images", out var images) && images.ValueKind == JsonValueKind.Array)
                image = images.EnumerateArray().FirstOrDefault().TryGetProperty("url", out var iu) ? iu.GetString() ?? "" : "";
            result.Add(new SpotifyTrackInfo
            {
                Id = item.GetProperty("id").GetString() ?? "", Title = item.GetProperty("name").GetString() ?? "", Artist = artists,
                Album = album.ValueKind == JsonValueKind.Object ? album.GetProperty("name").GetString() ?? "" : "",
                ReleaseDate = album.ValueKind == JsonValueKind.Object && album.TryGetProperty("release_date", out var rd) ? rd.GetString() ?? "" : "",
                Popularity = item.TryGetProperty("popularity", out var p) ? p.GetInt32() : 0,
                DurationMs = item.TryGetProperty("duration_ms", out var d) ? d.GetInt32() : 0,
                Explicit = item.TryGetProperty("explicit", out var ex) && ex.GetBoolean(),
                Isrc = item.TryGetProperty("external_ids", out var ids) && ids.TryGetProperty("isrc", out var isrc) ? isrc.GetString() ?? "" : "",
                ImageUrl = image,
                Url = item.TryGetProperty("external_urls", out var urls) && urls.TryGetProperty("spotify", out var u) ? u.GetString() ?? "" : ""
            });
        }
        return result;
    }

    async Task EnrichAsync(string accessToken, List<SpotifyTrackInfo> rows, CancellationToken token)
    {
        foreach (var row in rows.Take(20))
        {
            try
            {
                using var trackRequest = new HttpRequestMessage(HttpMethod.Get, $"https://api.spotify.com/v1/tracks/{row.Id}");
                trackRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
                using var trackResponse = await _http.SendAsync(trackRequest, token);
                if (trackResponse.IsSuccessStatusCode)
                {
                    using var trackDoc = JsonDocument.Parse(await trackResponse.Content.ReadAsStringAsync(token));
                    if (trackDoc.RootElement.TryGetProperty("artists", out var artists) && artists.ValueKind == JsonValueKind.Array)
                    {
                        var artistIds = artists.EnumerateArray().Select(x => x.TryGetProperty("id", out var id) ? id.GetString() : null).Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
                        var genres = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        foreach (var artistId in artistIds)
                        {
                            using var artistRequest = new HttpRequestMessage(HttpMethod.Get, $"https://api.spotify.com/v1/artists/{artistId}");
                            artistRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
                            using var artistResponse = await _http.SendAsync(artistRequest, token);
                            if (!artistResponse.IsSuccessStatusCode) continue;
                            using var artistDoc = JsonDocument.Parse(await artistResponse.Content.ReadAsStringAsync(token));
                            if (artistDoc.RootElement.TryGetProperty("genres", out var gs) && gs.ValueKind == JsonValueKind.Array)
                                foreach (var g in gs.EnumerateArray()) if (!string.IsNullOrWhiteSpace(g.GetString())) genres.Add(g.GetString()!);
                        }
                        row.Genres = string.Join(", ", genres.OrderBy(x => x));
                    }
                }
            }
            catch { /* metadata is optional */ }

            // Audio features are optional and may not be available for every Spotify app.
            try
            {
                using var featureRequest = new HttpRequestMessage(HttpMethod.Get, $"https://api.spotify.com/v1/audio-features/{row.Id}");
                featureRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
                using var featureResponse = await _http.SendAsync(featureRequest, token);
                if (!featureResponse.IsSuccessStatusCode) continue;
                using var featureDoc = JsonDocument.Parse(await featureResponse.Content.ReadAsStringAsync(token));
                var root = featureDoc.RootElement;
                row.Tempo = root.TryGetProperty("tempo", out var tempo) ? tempo.GetDouble() : null;
                row.Energy = root.TryGetProperty("energy", out var energy) ? energy.GetDouble() : null;
                row.Loudness = root.TryGetProperty("loudness", out var loudness) ? loudness.GetDouble() : null;
                row.SpotifyKey = root.TryGetProperty("key", out var key) ? key.GetInt32() : null;
                row.SpotifyMode = root.TryGetProperty("mode", out var mode) ? mode.GetInt32() : null;
                if (row.SpotifyKey is >= 0 and <= 11 && row.SpotifyMode is 0 or 1)
                {
                    row.MusicalKey = KeyName(row.SpotifyKey.Value, row.SpotifyMode.Value);
                    row.CamelotKey = Camelot(row.SpotifyKey.Value, row.SpotifyMode.Value);
                }
            }
            catch { /* no local fallback: leave fields empty */ }
        }
    }

    static string KeyName(int key, int mode)
    {
        string[] names = { "C", "C#/Db", "D", "D#/Eb", "E", "F", "F#/Gb", "G", "G#/Ab", "A", "A#/Bb", "B" };
        return $"{names[key]} {(mode == 1 ? "major" : "minor")}";
    }

    static string Camelot(int key, int mode)
    {
        string[] major = { "8B", "3B", "10B", "5B", "12B", "7B", "2B", "9B", "4B", "11B", "6B", "1B" };
        string[] minor = { "5A", "12A", "7A", "2A", "9A", "4A", "11A", "6A", "1A", "8A", "3A", "10A" };
        return mode == 1 ? major[key] : minor[key];
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace VersuzMusicPlanner.Services;

public sealed class DiscogsLookupResult
{
    public int Id { get; init; }
    public string Title { get; init; } = "";
    public string Artist { get; init; } = "";
    public int Year { get; init; }
    public string Label { get; init; } = "";
    public string Country { get; init; } = "";
    public string Genres { get; init; } = "";
    public string Styles { get; init; } = "";
    public string Format { get; init; } = "";
    public string ResourceUrl { get; init; } = "";
}

public sealed class DiscogsLookupService
{
    static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(20) };

    public async Task<DiscogsLookupResult?> SearchBestAsync(string artist, string title, string token, string contact, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(artist) || string.IsNullOrWhiteSpace(title)) return null;
        var url = "https://api.discogs.com/database/search?type=release&per_page=10" +
                  "&artist=" + Uri.EscapeDataString(artist.Trim()) +
                  "&track=" + Uri.EscapeDataString(title.Trim());
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Discogs", "token=" + token.Trim());
        request.Headers.UserAgent.ParseAdd($"VersuzMusicPlanner/{VersuzMusicPlanner.AppVersion1544.Current}" + (string.IsNullOrWhiteSpace(contact) ? "" : " (" + contact.Trim() + ")"));
        using var response = await Client.SendAsync(request, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
        if (!doc.RootElement.TryGetProperty("results", out var results) || results.ValueKind != JsonValueKind.Array) return null;

        foreach (var item in results.EnumerateArray())
        {
            var display = Text(item, "title");
            var parts = display.Split(new[] { " - " }, 2, StringSplitOptions.TrimEntries);
            var foundArtist = parts.Length > 1 ? parts[0] : artist;
            var foundTitle = parts.Length > 1 ? parts[1] : display;
            if (Similarity(foundArtist, artist) < 0.55 || Similarity(foundTitle, title) < 0.55) continue;
            return new DiscogsLookupResult
            {
                Id = Int(item, "id"),
                Artist = foundArtist,
                Title = foundTitle,
                Year = Int(item, "year"),
                Label = Join(item, "label"),
                Country = Text(item, "country"),
                Genres = Join(item, "genre"),
                Styles = Join(item, "style"),
                Format = Join(item, "format"),
                ResourceUrl = Text(item, "resource_url")
            };
        }
        return null;
    }

    static string Text(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var value)) return "";
        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString() ?? "",
            JsonValueKind.Number => value.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => ""
        };
    }
    static int Int(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var value)) return 0;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var numeric)) return numeric;
        if (value.ValueKind == JsonValueKind.String && int.TryParse(value.GetString(), out var textNumber)) return textNumber;
        return 0;
    }
    static string Join(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Array) return "";
        return string.Join(", ", value.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.String ? x.GetString() : x.ValueKind == JsonValueKind.Number ? x.GetRawText() : "").Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase));
    }
    static double Similarity(string a, string b)
    {
        static HashSet<string> Tokens(string s) => s.ToLowerInvariant().Split(new[] { ' ', '-', '_', '/', '&', '(', ')', '[', ']', '.' }, StringSplitOptions.RemoveEmptyEntries).ToHashSet();
        var x = Tokens(a); var y = Tokens(b); if (x.Count == 0 || y.Count == 0) return 0;
        return x.Intersect(y).Count() / (double)Math.Max(x.Count, y.Count);
    }
}

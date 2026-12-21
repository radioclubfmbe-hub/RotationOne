using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace VersuzMusicPlanner.Services;

/// <summary>
/// Centrale artiest-identiteit voor scheduling.
///
/// De service is bewust generiek: er staan geen namen van specifieke artiesten in.
/// Een artist credit zoals "Purple Disco Machine & The Magician", "Calvin Harris feat. Ellie Goulding"
/// of "A x B vs. C" wordt opgesplitst in afzonderlijke deelnemers. Daardoor gelden artiestregels
/// ook over samenwerkingen heen.
/// </summary>
public static class ArtistIdentityService
{
    // Sterke collaboration credits: deze zijn vrijwel altijd een echte samenwerking/artist credit.
    // We laten separators ook zonder perfecte spaties toe, omdat databasevelden vaak inconsistent zijn.
    static readonly Regex StrongCollaborationSeparator = new(
        @"\s*(?:\bfeat(?:uring)?\.?\b|\bft\.?\b|\bwith\b|\bw\s*/\s*|\bvs\.?\b|\bversus\b|\bpresents?\b|\bpres\.?\b|\bmeets?\b|\bb2b\b)\s*",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    // Veel radio-/dance-databases gebruiken &, x, ×, +, ;, | en "and" als artist-credit separator.
    // Een slash wordt alleen als separator gezien wanneer er spaties rond staan, zodat namen zoals AC/DC heel blijven.
    static readonly Regex GeneralCollaborationSeparator = new(
        @"\s+(?:&|＆|and|x|×)\s+|\s+(?:/|\+)\s+|\s*[;|]\s*",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    // Komma's zijn ambigu (bv. "Tyler, The Creator"). Daarom splitsen we komma's alleen wanneer
    // de credit daarnaast al duidelijke multi-artist syntax bevat.
    static readonly Regex CommaSeparator = new(@"\s*,\s*", RegexOptions.CultureInvariant | RegexOptions.Compiled);

    static readonly Regex MultiSpace = new(@"\s+", RegexOptions.CultureInvariant | RegexOptions.Compiled);

    // Artist credits worden tijdens een weekplanning miljoenen keren vergeleken. Regex-parsing
    // bij iedere vergelijking maakte vooral dag 2+ steeds duurder. De identiteit is puur afgeleid
    // van de credittekst en kan daarom veilig procesbreed worden gecachet.
    static readonly ConcurrentDictionary<string, string[]> ParticipantCache = new(StringComparer.Ordinal);
    static readonly string[] EmptyParticipants = Array.Empty<string>();

    public static IReadOnlyList<string> ParticipantKeys(string? artist)
    {
        if (string.IsNullOrWhiteSpace(artist)) return EmptyParticipants;
        var cacheKey = artist.Trim();
        if (cacheKey.Length == 0) return EmptyParticipants;
        return ParticipantCache.GetOrAdd(cacheKey, static value => ParseParticipantKeys(value));
    }

    static string[] ParseParticipantKeys(string artist)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var raw = NormalizeCreditWhitespace(artist);
        if (raw.Length == 0) return EmptyParticipants;

        // Ook de volledige artist credit als identiteit bewaren. Dat voorkomt dat twee exact gelijke
        // groepsnamen hun eigen identiteit verliezen door participant parsing.
        AddNormalized(result, raw);

        var hasStrongSeparator = StrongCollaborationSeparator.IsMatch(raw);
        var hasGeneralSeparator = GeneralCollaborationSeparator.IsMatch(raw);
        var hasExplicitMultiArtistSyntax = hasStrongSeparator || hasGeneralSeparator;

        var separated = StrongCollaborationSeparator.Replace(raw, "|");
        separated = GeneralCollaborationSeparator.Replace(separated, "|");
        if (hasExplicitMultiArtistSyntax)
            separated = CommaSeparator.Replace(separated, "|");

        foreach (var part in separated.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            AddNormalized(result, TrimCreditBrackets(part));

        return result.ToArray();
    }

    public static HashSet<string> Participants(string? artist)
        => new(ParticipantKeys(artist), StringComparer.OrdinalIgnoreCase);

    public static bool Overlaps(string? leftArtist, string? rightArtist)
    {
        var left = ParticipantKeys(leftArtist);
        if (left.Count == 0) return false;
        var right = ParticipantKeys(rightArtist);
        if (right.Count == 0) return false;

        // Artist credits hebben normaal 1-4 deelnemers; een kleine dubbele lus is sneller
        // dan voor iedere vergelijking opnieuw HashSets te alloceren.
        for (var i = 0; i < left.Count; i++)
            for (var j = 0; j < right.Count; j++)
                if (string.Equals(left[i], right[j], StringComparison.OrdinalIgnoreCase))
                    return true;
        return false;
    }

    public static string? FirstSharedParticipant(string? leftArtist, string? rightArtist)
    {
        var left = ParticipantKeys(leftArtist);
        var right = ParticipantKeys(rightArtist);
        for (var i = 0; i < left.Count; i++)
            for (var j = 0; j < right.Count; j++)
                if (string.Equals(left[i], right[j], StringComparison.OrdinalIgnoreCase))
                    return left[i];
        return null;
    }

    /// <summary>
    /// Normaliseert een artiestnaam voor scheduling-identiteit. Hoofdletters, leestekens,
    /// accenten/diakritische tekens en typografische apostrofs maken daardoor geen verschil.
    /// Bijvoorbeeld "Beyoncé" en "Beyonce" krijgen dezelfde sleutel.
    /// </summary>
    public static string NormalizeParticipant(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;

        var decomposed = value.Trim().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (var ch in decomposed)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(ch);
            if (category == UnicodeCategory.NonSpacingMark ||
                category == UnicodeCategory.SpacingCombiningMark ||
                category == UnicodeCategory.EnclosingMark)
                continue;

            if (char.IsLetterOrDigit(ch))
                sb.Append(char.ToLowerInvariant(ch));
        }
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    static string NormalizeCreditWhitespace(string value)
        => MultiSpace.Replace(value.Replace('\u00A0', ' ').Trim(), " ");

    static string TrimCreditBrackets(string value)
    {
        var v = value.Trim();
        while (v.Length >= 2)
        {
            var first = v[0];
            var last = v[^1];
            if ((first == '(' && last == ')') || (first == '[' && last == ']') || (first == '{' && last == '}'))
                v = v[1..^1].Trim();
            else
                break;
        }
        return v.Trim('(', ')', '[', ']', '{', '}', '-', '–', '—', ':');
    }

    static void AddNormalized(HashSet<string> result, string? value)
    {
        var normalized = NormalizeParticipant(value);
        if (normalized.Length > 0) result.Add(normalized);
    }
}

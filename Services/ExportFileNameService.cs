using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace VersuzMusicPlanner.Services;

/// <summary>
/// Maakt bestandsnamen voor Rotation One-export expliciet ASCII-veilig.
/// Dit voorkomt dat externe playoutsoftware een F-pad anders decodeert dan Windows/.NET
/// (bv. Luísa vs Luisa), terwijl artiest/titelmetadata hun accenten gewoon behouden.
/// </summary>
public static class ExportFileNameService
{
    public static string ToAsciiFileName(string fileName, string fallbackStem = "audio", int maxStemLength = 150)
    {
        var extension = Path.GetExtension(fileName ?? "");
        var stem = Path.GetFileNameWithoutExtension(fileName ?? "");
        var safeStem = ToAsciiFilePart(stem, fallbackStem, maxStemLength);
        var safeExtension = ToAsciiExtension(extension);
        return safeStem + safeExtension;
    }

    public static string ToAsciiFilePart(string? value, string fallback = "audio", int maxLength = 150)
    {
        var source = string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
        var normalized = source.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(normalized.Length + 8);

        foreach (var c in normalized)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(c);
            if (category is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark)
                continue;

            if (TryAppendSpecialLatin(sb, c)) continue;

            var mapped = c switch
            {
                '\u2018' or '\u2019' or '\u201A' or '\u201B' or '\u2032' or '\u00B4' or '`' => '\'',
                '\u201C' or '\u201D' or '\u201E' or '\u201F' or '\u2033' => '"',
                '\u2010' or '\u2011' or '\u2012' or '\u2013' or '\u2014' or '\u2212' => '-',
                '\u00A0' => ' ',
                _ => c
            };

            // Exporteerpad bewust 7-bit ASCII. Metadata blijft elders Unicode.
            if (mapped >= 32 && mapped <= 126) sb.Append(mapped);
            else if (!char.IsControl(mapped)) sb.Append('_');
        }

        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new string(sb.ToString().Select(c => invalid.Contains(c) ? '_' : c).ToArray());
        while (cleaned.Contains("__", StringComparison.Ordinal)) cleaned = cleaned.Replace("__", "_", StringComparison.Ordinal);
        while (cleaned.Contains("  ", StringComparison.Ordinal)) cleaned = cleaned.Replace("  ", " ", StringComparison.Ordinal);
        cleaned = cleaned.Trim().TrimEnd('.', ' ');

        if (cleaned.Length > maxLength) cleaned = cleaned[..maxLength].Trim().TrimEnd('.', ' ');
        if (string.IsNullOrWhiteSpace(cleaned)) cleaned = fallback;
        return cleaned;
    }

    public static bool IsAsciiFileName(string? fileName)
        => !string.IsNullOrWhiteSpace(fileName) && Path.GetFileName(fileName).All(c => c <= 127);

    public static string GetAsciiSiblingPath(string path)
    {
        var full = Path.GetFullPath(path);
        var folder = Path.GetDirectoryName(full) ?? ".";
        return Path.Combine(folder, ToAsciiFileName(Path.GetFileName(full)));
    }

    static string ToAsciiExtension(string? extension)
    {
        if (string.IsNullOrWhiteSpace(extension)) return "";
        var sb = new StringBuilder(extension.Length);
        foreach (var c in extension)
        {
            if (c == '.' || (c >= '0' && c <= '9') || (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z')) sb.Append(c);
        }
        return sb.Length == 0 ? "" : sb.ToString();
    }

    static bool TryAppendSpecialLatin(StringBuilder sb, char c)
    {
        var replacement = c switch
        {
            'Æ' => "AE", 'æ' => "ae",
            'Œ' => "OE", 'œ' => "oe",
            'Ø' => "O", 'ø' => "o",
            'Ł' => "L", 'ł' => "l",
            'Đ' => "D", 'đ' => "d",
            'Ð' => "D", 'ð' => "d",
            'Þ' => "Th", 'þ' => "th",
            'ß' => "ss",
            'Ħ' => "H", 'ħ' => "h",
            'ı' => "i",
            _ => null
        };
        if (replacement is null) return false;
        sb.Append(replacement);
        return true;
    }
}

using ClosedXML.Excel;
using VersuzMusicPlanner.Models;

namespace VersuzMusicPlanner.Services;

public static class RankingExcelImporter
{
    public static RankedList Import(string path)
    {
        using var workbook = new XLWorkbook(path);
        var candidates = workbook.Worksheets
            .Select(ws => new { Sheet = ws, Headers = ReadHeaders(ws), Score = ScoreSheet(ws) })
            .OrderByDescending(x => x.Score)
            .ToList();
        var selected = candidates.FirstOrDefault(x => x.Score > 0) ?? throw new InvalidDataException("Geen werkblad gevonden met kolommen voor artiest en titel.");
        var ws = selected.Sheet;
        var headers = selected.Headers;
        int artistCol = FindColumn(headers, "artiest", "artist");
        int titleCol = FindColumn(headers, "titel", "title");
        int orderCol = FindColumn(headers, "volgnummer", "uitzendvolgorde", "volgorde", "order");
        int keyCol = FindColumn(headers, "toppositie", "positie", "nummer", "rank", "key");
        int categoryCol = FindColumn(headers, "categorie", "category");
        int notesCol = FindColumn(headers, "opmerking", "notitie", "notes", "remark");
        if (artistCol <= 0 || titleCol <= 0) throw new InvalidDataException("Kolommen Artiest en Titel ontbreken.");
        if (orderCol <= 0) orderCol = keyCol;
        if (keyCol <= 0) keyCol = orderCol;

        var list = new RankedList
        {
            Name = Path.GetFileNameWithoutExtension(path),
            SourceFile = path,
            SheetName = ws.Name
        };
        var lastRow = ws.LastRowUsed()?.RowNumber() ?? 1;
        var fallbackOrder = 0;
        for (int row = 2; row <= lastRow; row++)
        {
            var artist = ws.Cell(row, artistCol).GetString().Trim();
            var title = ws.Cell(row, titleCol).GetString().Trim();
            if (string.IsNullOrWhiteSpace(artist) && string.IsNullOrWhiteSpace(title)) continue;
            fallbackOrder++;
            list.Entries.Add(new RankedListEntry
            {
                Order = ReadInt(ws.Cell(row, orderCol), fallbackOrder),
                Key = ReadInt(ws.Cell(row, keyCol), fallbackOrder),
                Artist = artist,
                Title = title,
                Category = categoryCol > 0 ? ws.Cell(row, categoryCol).GetString().Trim() : "",
                Notes = notesCol > 0 ? ws.Cell(row, notesCol).GetString().Trim() : ""
            });
        }
        return list;
    }

    static Dictionary<string, int> ReadHeaders(IXLWorksheet ws)
    {
        var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var lastCol = Math.Min(100, ws.Row(1).LastCellUsed()?.Address.ColumnNumber ?? 0);
        for (int col = 1; col <= lastCol; col++)
        {
            var text = Normalize(ws.Cell(1, col).GetString());
            if (!string.IsNullOrWhiteSpace(text) && !result.ContainsKey(text)) result[text] = col;
        }
        return result;
    }

    static int ScoreSheet(IXLWorksheet ws)
    {
        var h = ReadHeaders(ws);
        var score = 0;
        if (FindColumn(h, "artiest", "artist") > 0) score += 10;
        if (FindColumn(h, "titel", "title") > 0) score += 10;
        if (FindColumn(h, "volgnummer", "uitzendvolgorde", "volgorde") > 0) score += 6;
        if (FindColumn(h, "toppositie", "positie", "nummer", "rank") > 0) score += 5;
        score += Math.Min(5, (ws.LastRowUsed()?.RowNumber() ?? 1) / 100);
        return score;
    }

    static int FindColumn(Dictionary<string, int> headers, params string[] names)
    {
        foreach (var name in names)
        {
            var normalized = Normalize(name);
            var exact = headers.FirstOrDefault(x => x.Key == normalized);
            if (!exact.Equals(default(KeyValuePair<string, int>))) return exact.Value;
        }
        foreach (var name in names)
        {
            var normalized = Normalize(name);
            var partial = headers.FirstOrDefault(x => x.Key.Contains(normalized, StringComparison.OrdinalIgnoreCase));
            if (!partial.Equals(default(KeyValuePair<string, int>))) return partial.Value;
        }
        return -1;
    }

    static int ReadInt(IXLCell cell, int fallback)
    {
        if (cell.TryGetValue<int>(out var i)) return i;
        if (int.TryParse(cell.GetString(), out i)) return i;
        return fallback;
    }

    public static string Normalize(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var chars = value.ToLowerInvariant().Normalize(System.Text.NormalizationForm.FormD)
            .Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark)
            .Where(char.IsLetterOrDigit).ToArray();
        return new string(chars);
    }
}

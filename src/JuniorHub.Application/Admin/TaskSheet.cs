using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;

namespace JuniorHub.Application.Admin;

/// <summary>
/// Reads the rows of a task sheet (decision of 3 Dec 2026): an Excel workbook (.xlsx, its first sheet) or a CSV file
/// (comma, semicolon or tab), as Google Sheets and Excel save them. The first row holds the headers. Cells come back as
/// text; an Excel date comes back as its day number, which <see cref="TaskSheet.ParseDate"/> understands.
/// </summary>
public static class TaskSheet
{
    public const int MaxRows = 300;

    /// <returns>null when the file is not a CSV or .xlsx file this can read.</returns>
    public static List<string[]>? Read(Stream content, string? fileName)
    {
        using var buffer = new MemoryStream();
        content.CopyTo(buffer);
        var bytes = buffer.ToArray();
        // An .xlsx file is a zip ("PK"), whatever its name says.
        if (bytes is [0x50, 0x4B, ..]) return ReadXlsx(bytes);
        var name = fileName?.ToLowerInvariant() ?? "";
        if (name.EndsWith(".xls") || name.EndsWith(".numbers") || name.EndsWith(".ods")) return null;
        return ReadCsv(Encoding.UTF8.GetString(bytes));
    }

    public static List<string[]> ReadCsv(string text)
    {
        if (text.Length > 0 && text[0] == '﻿') text = text[1..];
        var firstLine = text.Split('\n', 2)[0];
        var delimiter = new[] { ',', ';', '\t' }.OrderByDescending(d => firstLine.Count(c => c == d)).First();

        var rows = new List<string[]>();
        var row = new List<string>();
        var cell = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                else if (c == '"') quoted = false;
                else cell.Append(c);
            }
            else if (c == '"') quoted = true;
            else if (c == delimiter) { row.Add(cell.ToString()); cell.Clear(); }
            else if (c is '\r' or '\n')
            {
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                row.Add(cell.ToString()); cell.Clear();
                rows.Add([.. row]); row.Clear();
            }
            else cell.Append(c);
        }
        if (cell.Length > 0 || row.Count > 0) { row.Add(cell.ToString()); rows.Add([.. row]); }
        return rows;
    }

    private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace RelNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace PackageRels = "http://schemas.openxmlformats.org/package/2006/relationships";

    private static List<string[]>? ReadXlsx(byte[] bytes)
    {
        try
        {
            using var zip = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read);
            XDocument? Load(string path) => zip.GetEntry(path) is { } entry ? XDocument.Load(entry.Open()) : null;

            var shared = Load("xl/sharedStrings.xml")?.Root?.Elements(Main + "si")
                .Select(si => string.Concat(si.Descendants(Main + "t").Select(t => t.Value))).ToList() ?? [];

            var sheetPath = "xl/worksheets/sheet1.xml";
            var firstSheet = Load("xl/workbook.xml")?.Root?.Element(Main + "sheets")?.Elements(Main + "sheet").FirstOrDefault();
            if (firstSheet?.Attribute(RelNs + "id")?.Value is { } relId
                && Load("xl/_rels/workbook.xml.rels")?.Root?.Elements(PackageRels + "Relationship")
                    .FirstOrDefault(r => r.Attribute("Id")?.Value == relId)?.Attribute("Target")?.Value is { } target)
                sheetPath = target.StartsWith('/') ? target.TrimStart('/') : "xl/" + target;

            var sheet = Load(sheetPath);
            if (sheet?.Root is null) return null;
            var rows = new List<string[]>();
            foreach (var row in sheet.Root.Descendants(Main + "row"))
            {
                var number = int.TryParse(row.Attribute("r")?.Value, out var r) ? r : rows.Count + 1;
                while (rows.Count < number - 1) rows.Add([]);
                var cells = new List<string>();
                foreach (var c in row.Elements(Main + "c"))
                {
                    var column = ColumnIndex(c.Attribute("r")?.Value) ?? cells.Count;
                    while (cells.Count < column) cells.Add("");
                    var value = c.Element(Main + "v")?.Value ?? "";
                    var text = c.Attribute("t")?.Value switch
                    {
                        "s" => int.TryParse(value, out var i) && i < shared.Count ? shared[i] : "",
                        "inlineStr" => string.Concat(c.Descendants(Main + "t").Select(t => t.Value)),
                        _ => value,
                    };
                    cells.Add(text);
                }
                rows.Add([.. cells]);
                if (rows.Count > MaxRows + 50) break;
            }
            return rows;
        }
        catch (Exception e) when (e is InvalidDataException or System.Xml.XmlException)
        {
            return null;
        }
    }

    private static int? ColumnIndex(string? reference)
    {
        if (string.IsNullOrEmpty(reference)) return null;
        var index = 0;
        foreach (var ch in reference.TakeWhile(char.IsLetter)) index = index * 26 + (char.ToUpperInvariant(ch) - 'A' + 1);
        return index == 0 ? null : index - 1;
    }

    private static readonly string[] DateFormats =
        ["yyyy-MM-dd", "yyyy/MM/dd", "yyyy-M-d", "yyyy/M/d", "d/M/yyyy", "dd/MM/yyyy", "d-M-yyyy", "dd-MM-yyyy", "d.M.yyyy", "yyyy-MM-ddTHH:mm:ss"];

    /// <summary>A day written as 2026-12-10 or 10/12/2026 (day first), or an Excel day number.</summary>
    public static DateOnly? ParseDate(string value)
    {
        value = value.Trim();
        if (DateTime.TryParseExact(value, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var exact))
            return DateOnly.FromDateTime(exact);
        if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var serial) && serial is > 30000 and < 80000)
            return DateOnly.FromDateTime(DateTime.FromOADate(Math.Floor(serial)));
        return null;
    }

    /// <summary>A header without case, spaces, dashes or underscores: "Story points" is "storypoints".</summary>
    public static string Key(string header) =>
        new(header.Trim().ToLowerInvariant().Where(ch => !char.IsWhiteSpace(ch) && ch is not '_' and not '-' and not '.' and not ':').ToArray());
}

using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;

namespace JuniorHub.Application.Common.Xlsx;

/// <summary>How a column's numbers are shown. Percent values are fractions (0.25 shows as 25.0%).</summary>
public enum XlsxFormat
{
    Text,
    Integer,
    Decimal,
    Percent,
    Date,
    DateTime,
}

/// <param name="Width">Characters; null sizes the column to its longest value.</param>
public sealed record XlsxColumn(string Header, XlsxFormat Format = XlsxFormat.Text, double? Width = null);

/// <summary>A cell with its own number format, for a column that mixes kinds of numbers.</summary>
public sealed record XlsxCell(object? Value, XlsxFormat Format);

/// <summary>One sheet: a bold, frozen header row and then the rows. A null cell is left empty.</summary>
public sealed class XlsxSheet(string name, IReadOnlyList<XlsxColumn> columns)
{
    public string Name { get; } = name;
    public IReadOnlyList<XlsxColumn> Columns { get; } = columns;
    public List<IReadOnlyList<object?>> Rows { get; } = [];

    public XlsxSheet Add(params object?[] cells)
    {
        Rows.Add(cells);
        return this;
    }
}

/// <summary>
/// A small, dependency-free .xlsx writer (SpreadsheetML in a zip): inline strings, a styles part with a bold header and
/// number formats, column widths, a frozen header row and right-to-left sheets for Arabic.
/// </summary>
public static class XlsxWriter
{
    public const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    private const string Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string Rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string PackageRel = "http://schemas.openxmlformats.org/package/2006/relationships";

    // Indexes into cellXfs in styles.xml.
    private const int StyleHeader = 1;

    private static int StyleOf(XlsxFormat format) => format switch
    {
        XlsxFormat.Integer => 2,
        XlsxFormat.Decimal => 3,
        XlsxFormat.Percent => 4,
        XlsxFormat.Date => 5,
        XlsxFormat.DateTime => 6,
        _ => 0,
    };

    private static readonly DateTime Epoch = new(1899, 12, 30, 0, 0, 0, DateTimeKind.Unspecified);

    public static byte[] Write(IReadOnlyList<XlsxSheet> sheets, bool rightToLeft = false)
    {
        if (sheets.Count == 0) throw new ArgumentException("A workbook needs at least one sheet.", nameof(sheets));
        var names = UniqueNames(sheets.Select(s => s.Name).ToList());

        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            Part(zip, "[Content_Types].xml", w =>
            {
                w.WriteStartElement("Types", "http://schemas.openxmlformats.org/package/2006/content-types");
                Default(w, "rels", "application/vnd.openxmlformats-package.relationships+xml");
                Default(w, "xml", "application/xml");
                Override(w, "/xl/workbook.xml", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml");
                Override(w, "/xl/styles.xml", "application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml");
                for (var i = 1; i <= sheets.Count; i++)
                    Override(w, $"/xl/worksheets/sheet{i}.xml", "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml");
                w.WriteEndElement();
            });

            Part(zip, "_rels/.rels", w =>
            {
                w.WriteStartElement("Relationships", PackageRel);
                Relationship(w, "rId1", $"{Rel}/officeDocument", "xl/workbook.xml");
                w.WriteEndElement();
            });

            Part(zip, "xl/workbook.xml", w =>
            {
                w.WriteStartElement("workbook", Main);
                w.WriteAttributeString("xmlns", "r", null, Rel);
                w.WriteStartElement("bookViews", Main);
                w.WriteStartElement("workbookView", Main);
                w.WriteEndElement();
                w.WriteEndElement();
                w.WriteStartElement("sheets", Main);
                for (var i = 0; i < sheets.Count; i++)
                {
                    w.WriteStartElement("sheet", Main);
                    w.WriteAttributeString("name", names[i]);
                    w.WriteAttributeString("sheetId", (i + 1).ToString(CultureInfo.InvariantCulture));
                    w.WriteAttributeString("id", Rel, $"rId{i + 1}");
                    w.WriteEndElement();
                }
                w.WriteEndElement();
                w.WriteEndElement();
            });

            Part(zip, "xl/_rels/workbook.xml.rels", w =>
            {
                w.WriteStartElement("Relationships", PackageRel);
                for (var i = 1; i <= sheets.Count; i++) Relationship(w, $"rId{i}", $"{Rel}/worksheet", $"worksheets/sheet{i}.xml");
                Relationship(w, $"rId{sheets.Count + 1}", $"{Rel}/styles", "styles.xml");
                w.WriteEndElement();
            });

            Part(zip, "xl/styles.xml", Styles);

            for (var i = 0; i < sheets.Count; i++)
            {
                var sheet = sheets[i];
                Part(zip, $"xl/worksheets/sheet{i + 1}.xml", w => Sheet(w, sheet, rightToLeft));
            }
        }
        return stream.ToArray();
    }

    /// <summary>"A" for 0, "Z" for 25, "AA" for 26.</summary>
    public static string ColumnName(int index)
    {
        var name = "";
        for (var n = index + 1; n > 0; n = (n - 1) / 26) name = (char)('A' + (n - 1) % 26) + name;
        return name;
    }

    private static void Sheet(XmlWriter w, XlsxSheet sheet, bool rightToLeft)
    {
        w.WriteStartElement("worksheet", Main);

        w.WriteStartElement("sheetViews", Main);
        w.WriteStartElement("sheetView", Main);
        if (rightToLeft) w.WriteAttributeString("rightToLeft", "1");
        w.WriteAttributeString("workbookViewId", "0");
        w.WriteStartElement("pane", Main);
        w.WriteAttributeString("ySplit", "1");
        w.WriteAttributeString("topLeftCell", "A2");
        w.WriteAttributeString("activePane", "bottomLeft");
        w.WriteAttributeString("state", "frozen");
        w.WriteEndElement();
        w.WriteStartElement("selection", Main);
        w.WriteAttributeString("pane", "bottomLeft");
        w.WriteAttributeString("activeCell", "A2");
        w.WriteAttributeString("sqref", "A2");
        w.WriteEndElement();
        w.WriteEndElement();
        w.WriteEndElement();

        w.WriteStartElement("sheetFormatPr", Main);
        w.WriteAttributeString("defaultRowHeight", "15");
        w.WriteEndElement();

        if (sheet.Columns.Count > 0)
        {
            w.WriteStartElement("cols", Main);
            for (var c = 0; c < sheet.Columns.Count; c++)
            {
                w.WriteStartElement("col", Main);
                w.WriteAttributeString("min", (c + 1).ToString(CultureInfo.InvariantCulture));
                w.WriteAttributeString("max", (c + 1).ToString(CultureInfo.InvariantCulture));
                w.WriteAttributeString("width", Width(sheet, c).ToString("0.##", CultureInfo.InvariantCulture));
                w.WriteAttributeString("customWidth", "1");
                w.WriteEndElement();
            }
            w.WriteEndElement();
        }

        w.WriteStartElement("sheetData", Main);
        Row(w, 1, sheet.Columns.Select(c => (object?)c.Header).ToList(), _ => StyleHeader, header: true);
        for (var r = 0; r < sheet.Rows.Count; r++)
            Row(w, r + 2, sheet.Rows[r], c => c < sheet.Columns.Count ? StyleOf(sheet.Columns[c].Format) : 0, header: false);
        w.WriteEndElement();

        w.WriteEndElement();
    }

    private static void Row(XmlWriter w, int number, IReadOnlyList<object?> cells, Func<int, int> style, bool header)
    {
        w.WriteStartElement("row", Main);
        w.WriteAttributeString("r", number.ToString(CultureInfo.InvariantCulture));
        for (var c = 0; c < cells.Count; c++)
        {
            var value = cells[c];
            var s = style(c);
            if (value is XlsxCell cell)
            {
                value = cell.Value;
                s = StyleOf(cell.Format);
            }
            if (value is null) continue;
            var reference = ColumnName(c) + number.ToString(CultureInfo.InvariantCulture);
            w.WriteStartElement("c", Main);
            w.WriteAttributeString("r", reference);

            string? numeric = value switch
            {
                int i => i.ToString(CultureInfo.InvariantCulture),
                long l => l.ToString(CultureInfo.InvariantCulture),
                short sh => sh.ToString(CultureInfo.InvariantCulture),
                decimal d => d.ToString(CultureInfo.InvariantCulture),
                double db when double.IsFinite(db) => db.ToString("R", CultureInfo.InvariantCulture),
                float f when float.IsFinite(f) => ((double)f).ToString("R", CultureInfo.InvariantCulture),
                DateOnly date => Serial(date.ToDateTime(TimeOnly.MinValue)),
                DateTime dt => Serial(dt),
                DateTimeOffset dto => Serial(dto.UtcDateTime),
                _ => null,
            };

            if (!header && value is bool b)
            {
                w.WriteAttributeString("t", "b");
                if (s != 0) w.WriteAttributeString("s", s.ToString(CultureInfo.InvariantCulture));
                w.WriteElementString("v", Main, b ? "1" : "0");
            }
            else if (!header && numeric is not null)
            {
                // A date in a column that is not a date column still shows as a date.
                if (value is DateOnly && s is not 5 and not 6) s = 5;
                if (value is DateTime or DateTimeOffset && s is not 5 and not 6) s = 6;
                if (s != 0) w.WriteAttributeString("s", s.ToString(CultureInfo.InvariantCulture));
                w.WriteElementString("v", Main, numeric);
            }
            else
            {
                w.WriteAttributeString("t", "inlineStr");
                if (header) w.WriteAttributeString("s", StyleHeader.ToString(CultureInfo.InvariantCulture));
                w.WriteStartElement("is", Main);
                w.WriteStartElement("t", Main);
                w.WriteAttributeString("xml", "space", null, "preserve");
                w.WriteString(Clean(Convert.ToString(value, CultureInfo.InvariantCulture) ?? ""));
                w.WriteEndElement();
                w.WriteEndElement();
            }
            w.WriteEndElement();
        }
        w.WriteEndElement();
    }

    private static string Serial(DateTime value) =>
        (value - Epoch).TotalDays.ToString("0.########", CultureInfo.InvariantCulture);

    private static double Width(XlsxSheet sheet, int column)
    {
        var spec = sheet.Columns[column];
        if (spec.Width is { } width) return width;
        var longest = spec.Header.Length + 2;
        foreach (var row in sheet.Rows)
        {
            if (column >= row.Count || row[column] is not { } value) continue;
            if (value is XlsxCell cell) value = cell.Value ?? "";
            var length = value switch
            {
                string s => s.Length,
                DateOnly => 10,
                DateTime or DateTimeOffset => 16,
                _ => spec.Format == XlsxFormat.Percent ? 7 : Convert.ToString(value, CultureInfo.InvariantCulture)?.Length ?? 0,
            };
            longest = Math.Max(longest, length + 2);
        }
        return Math.Clamp(longest, 8, 60);
    }

    /// <summary>Drops characters XML 1.0 cannot hold.</summary>
    private static string Clean(string text)
    {
        if (text.All(XmlConvert.IsXmlChar)) return text;
        var builder = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            if (XmlConvert.IsXmlChar(text[i])) builder.Append(text[i]);
            else if (i + 1 < text.Length && XmlConvert.IsXmlSurrogatePair(text[i + 1], text[i])) builder.Append(text[i]).Append(text[++i]);
        }
        return builder.ToString();
    }

    /// <summary>Sheet names: at most 31 characters, none of []:*?/\ and unique (case-insensitive).</summary>
    private static List<string> UniqueNames(IReadOnlyList<string> names)
    {
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<string>();
        foreach (var raw in names)
        {
            var name = new string((raw ?? "").Select(ch => "[]:*?/\\".Contains(ch) ? '-' : ch).ToArray()).Trim('\'', ' ');
            if (name.Length == 0) name = "Sheet";
            if (name.Length > 31) name = name[..31];
            var candidate = name;
            for (var n = 2; !used.Add(candidate); n++)
            {
                var suffix = $" ({n})";
                candidate = (name.Length + suffix.Length > 31 ? name[..(31 - suffix.Length)] : name) + suffix;
            }
            result.Add(candidate);
        }
        return result;
    }

    private static void Styles(XmlWriter w)
    {
        w.WriteStartElement("styleSheet", Main);

        w.WriteStartElement("numFmts", Main);
        w.WriteAttributeString("count", "4");
        NumFmt(w, 164, "yyyy-mm-dd");
        NumFmt(w, 165, "#,##0.0");
        NumFmt(w, 166, "0.0%");
        NumFmt(w, 167, "yyyy-mm-dd hh:mm");
        w.WriteEndElement();

        w.WriteStartElement("fonts", Main);
        w.WriteAttributeString("count", "2");
        Font(w, bold: false);
        Font(w, bold: true);
        w.WriteEndElement();

        w.WriteStartElement("fills", Main);
        w.WriteAttributeString("count", "3");
        PatternFill(w, "none", null);
        PatternFill(w, "gray125", null);
        PatternFill(w, "solid", "FFE8EEF7");
        w.WriteEndElement();

        w.WriteStartElement("borders", Main);
        w.WriteAttributeString("count", "1");
        w.WriteStartElement("border", Main);
        foreach (var side in new[] { "left", "right", "top", "bottom", "diagonal" })
        {
            w.WriteStartElement(side, Main);
            w.WriteEndElement();
        }
        w.WriteEndElement();
        w.WriteEndElement();

        w.WriteStartElement("cellStyleXfs", Main);
        w.WriteAttributeString("count", "1");
        Xf(w, 0, 0, 0, inCellXfs: false);
        w.WriteEndElement();

        w.WriteStartElement("cellXfs", Main);
        w.WriteAttributeString("count", "7");
        Xf(w, 0, 0, 0);    // 0 normal
        Xf(w, 0, 1, 2);    // 1 header: bold on a light fill
        Xf(w, 3, 0, 0);    // 2 integer #,##0
        Xf(w, 165, 0, 0);  // 3 decimal
        Xf(w, 166, 0, 0);  // 4 percent
        Xf(w, 164, 0, 0);  // 5 date
        Xf(w, 167, 0, 0);  // 6 date and time
        w.WriteEndElement();

        w.WriteStartElement("cellStyles", Main);
        w.WriteAttributeString("count", "1");
        w.WriteStartElement("cellStyle", Main);
        w.WriteAttributeString("name", "Normal");
        w.WriteAttributeString("xfId", "0");
        w.WriteAttributeString("builtinId", "0");
        w.WriteEndElement();
        w.WriteEndElement();

        w.WriteEndElement();
    }

    private static void NumFmt(XmlWriter w, int id, string code)
    {
        w.WriteStartElement("numFmt", Main);
        w.WriteAttributeString("numFmtId", id.ToString(CultureInfo.InvariantCulture));
        w.WriteAttributeString("formatCode", code);
        w.WriteEndElement();
    }

    private static void Font(XmlWriter w, bool bold)
    {
        w.WriteStartElement("font", Main);
        if (bold)
        {
            w.WriteStartElement("b", Main);
            w.WriteEndElement();
        }
        w.WriteStartElement("sz", Main);
        w.WriteAttributeString("val", "11");
        w.WriteEndElement();
        w.WriteStartElement("name", Main);
        w.WriteAttributeString("val", "Calibri");
        w.WriteEndElement();
        w.WriteStartElement("family", Main);
        w.WriteAttributeString("val", "2");
        w.WriteEndElement();
        w.WriteEndElement();
    }

    private static void PatternFill(XmlWriter w, string pattern, string? rgb)
    {
        w.WriteStartElement("fill", Main);
        w.WriteStartElement("patternFill", Main);
        w.WriteAttributeString("patternType", pattern);
        if (rgb is not null)
        {
            w.WriteStartElement("fgColor", Main);
            w.WriteAttributeString("rgb", rgb);
            w.WriteEndElement();
            w.WriteStartElement("bgColor", Main);
            w.WriteAttributeString("indexed", "64");
            w.WriteEndElement();
        }
        w.WriteEndElement();
        w.WriteEndElement();
    }

    private static void Xf(XmlWriter w, int numFmtId, int fontId, int fillId, bool inCellXfs = true)
    {
        w.WriteStartElement("xf", Main);
        w.WriteAttributeString("numFmtId", numFmtId.ToString(CultureInfo.InvariantCulture));
        w.WriteAttributeString("fontId", fontId.ToString(CultureInfo.InvariantCulture));
        w.WriteAttributeString("fillId", fillId.ToString(CultureInfo.InvariantCulture));
        w.WriteAttributeString("borderId", "0");
        if (inCellXfs)
        {
            w.WriteAttributeString("xfId", "0");
            if (numFmtId != 0) w.WriteAttributeString("applyNumberFormat", "1");
            if (fontId != 0) w.WriteAttributeString("applyFont", "1");
            if (fillId != 0) w.WriteAttributeString("applyFill", "1");
        }
        w.WriteEndElement();
    }

    private static void Default(XmlWriter w, string extension, string contentType)
    {
        w.WriteStartElement("Default", "http://schemas.openxmlformats.org/package/2006/content-types");
        w.WriteAttributeString("Extension", extension);
        w.WriteAttributeString("ContentType", contentType);
        w.WriteEndElement();
    }

    private static void Override(XmlWriter w, string part, string contentType)
    {
        w.WriteStartElement("Override", "http://schemas.openxmlformats.org/package/2006/content-types");
        w.WriteAttributeString("PartName", part);
        w.WriteAttributeString("ContentType", contentType);
        w.WriteEndElement();
    }

    private static void Relationship(XmlWriter w, string id, string type, string target)
    {
        w.WriteStartElement("Relationship", PackageRel);
        w.WriteAttributeString("Id", id);
        w.WriteAttributeString("Type", type);
        w.WriteAttributeString("Target", target);
        w.WriteEndElement();
    }

    private static void Part(ZipArchive zip, string path, Action<XmlWriter> write)
    {
        var entry = zip.CreateEntry(path, CompressionLevel.Optimal);
        using var stream = entry.Open();
        using var writer = XmlWriter.Create(stream, new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = false });
        writer.WriteStartDocument(standalone: true);
        write(writer);
        writer.WriteEndDocument();
    }
}

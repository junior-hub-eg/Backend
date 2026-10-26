using System.IO.Compression;
using System.Xml.Linq;
using JuniorHub.Application.Common.Xlsx;
using JuniorHub.Application.Reports;

namespace JuniorHub.Tests.Application;

public sealed class XlsxWriterTests
{
    private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

    internal static XDocument Part(ZipArchive zip, string path)
    {
        var entry = zip.GetEntry(path);
        Assert.NotNull(entry);
        using var stream = entry!.Open();
        return XDocument.Load(stream);
    }

    internal static IReadOnlyList<string> SheetNames(byte[] file)
    {
        using var zip = new ZipArchive(new MemoryStream(file));
        return Part(zip, "xl/workbook.xml").Descendants(Main + "sheet").Select(s => (string)s.Attribute("name")!).ToList();
    }

    [Fact]
    public void Writes_a_workbook_with_styles_a_frozen_header_and_typed_cells()
    {
        var sheet = new XlsxSheet("Summary",
        [
            new("Metric"), new("Count", XlsxFormat.Integer), new("Share", XlsxFormat.Percent), new("Day", XlsxFormat.Date),
        ]);
        sheet.Add("Lessons & <quizzes>", 42, 0.25m, new DateOnly(2026, 10, 26));
        sheet.Add(null, 7, null, null);
        var file = XlsxWriter.Write([sheet, new XlsxSheet("Summary", [new("Other")])]);

        using var zip = new ZipArchive(new MemoryStream(file));
        foreach (var part in new[] { "[Content_Types].xml", "_rels/.rels", "xl/workbook.xml", "xl/_rels/workbook.xml.rels", "xl/styles.xml",
                     "xl/worksheets/sheet1.xml", "xl/worksheets/sheet2.xml" })
            Assert.NotNull(zip.GetEntry(part));

        // Sheet names stay unique.
        Assert.Equal(["Summary", "Summary (2)"], SheetNames(file));

        var styles = Part(zip, "xl/styles.xml");
        Assert.Contains(styles.Descendants(Main + "font"), f => f.Element(Main + "b") is not null);
        Assert.Contains(styles.Descendants(Main + "numFmt"), f => (string)f.Attribute("formatCode")! == "yyyy-mm-dd");

        var xml = Part(zip, "xl/worksheets/sheet1.xml");
        var pane = xml.Descendants(Main + "pane").Single();
        Assert.Equal("frozen", (string)pane.Attribute("state")!);
        Assert.Null(xml.Descendants(Main + "sheetView").Single().Attribute("rightToLeft"));
        Assert.Equal(4, xml.Descendants(Main + "col").Count());

        var cells = xml.Descendants(Main + "c").ToDictionary(c => (string)c.Attribute("r")!);
        Assert.Equal("1", (string)cells["A1"].Attribute("s")!);
        Assert.Equal("Metric", cells["A1"].Descendants(Main + "t").Single().Value);
        Assert.Equal("Lessons & <quizzes>", cells["A2"].Descendants(Main + "t").Single().Value);
        Assert.Equal("42", cells["B2"].Element(Main + "v")!.Value);
        Assert.Equal("0.25", cells["C2"].Element(Main + "v")!.Value);
        Assert.Equal("46321", cells["D2"].Element(Main + "v")!.Value); // 2026-10-26 as an Excel serial date
        Assert.False(cells.ContainsKey("A3"));
        Assert.Equal("7", cells["B3"].Element(Main + "v")!.Value);
    }

    [Fact]
    public void Arabic_sheets_read_right_to_left()
    {
        var file = XlsxWriter.Write([new XlsxSheet("الملخص", [new("المؤشر")]).Add("الطلاب")], rightToLeft: true);
        using var zip = new ZipArchive(new MemoryStream(file));
        Assert.Equal("1", (string)Part(zip, "xl/worksheets/sheet1.xml").Descendants(Main + "sheetView").Single().Attribute("rightToLeft")!);
        Assert.Equal(["الملخص"], SheetNames(file));
    }

    [Fact]
    public void A_report_window_defaults_to_twelve_weeks_and_rejects_long_or_reversed_ranges()
    {
        var today = new DateOnly(2026, 10, 26);
        var window = ReportWindow.Parse(null, null, today).Value!;
        Assert.Equal(today, window.To);
        Assert.Equal(84, window.Days);
        Assert.Equal(12, window.Weeks().Count());
        Assert.Equal(window.From.AddDays(-1), window.PreviousTo);

        Assert.Equal("VALIDATION_FAILED", ReportWindow.Parse(today, today.AddDays(-1), today).Error!.Code);
        Assert.Equal("VALIDATION_FAILED", ReportWindow.Parse(today.AddDays(-367), today, today).Error!.Code);
        Assert.True(ReportWindow.Parse(today.AddDays(-366), today, today).IsSuccess);
    }
}

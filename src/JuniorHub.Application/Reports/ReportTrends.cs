using JuniorHub.Application.Common;
using JuniorHub.Application.Common.Xlsx;

namespace JuniorHub.Application.Reports;

// ---------- Contract ----------

/// <summary>One week of the trends, starting on <paramref name="Start"/> (yyyy-MM-dd).</summary>
public sealed record TrendPointDto(DateOnly Start, IReadOnlyDictionary<string, decimal> Values);

/// <summary>
/// The trends of a report: weekly <see cref="Series"/> from <see cref="From"/> to <see cref="To"/>, the totals of the window
/// (<see cref="Current"/>) and of the same-length window right before it (<see cref="Previous"/>).
/// </summary>
public sealed record TrendsDto(
    DateOnly From, DateOnly To, string Bucket, IReadOnlyList<TrendPointDto> Series,
    IReadOnlyDictionary<string, decimal> Current, IReadOnlyDictionary<string, decimal> Previous);

/// <summary>A file to download.</summary>
public sealed record ReportFile(byte[] Content, string FileName, string ContentType);

// ---------- Metrics ----------

/// <summary>Count: one per event. Distinct: different people. Sum: of the values. Average: of the values (0 when none).</summary>
public enum MetricKind
{
    Count,
    Distinct,
    Sum,
    Average,
}

public sealed record MetricDef(string Key, MetricKind Kind, string English, string Arabic, XlsxFormat Format = XlsxFormat.Integer);

/// <summary>Something that happened: a lesson passed, a task done, XP given... <paramref name="Who"/> is for distinct counts.</summary>
public sealed record MetricEvent(string Metric, DateTime AtUtc, Guid? Who = null, decimal Value = 1);

public static class ReportMetrics
{
    public static readonly IReadOnlyList<MetricDef> Admin =
    [
        new("activeStudents", MetricKind.Distinct, "Active students", "الطلاب النشطون"),
        new("newStudents", MetricKind.Count, "New students", "الطلاب الجدد"),
        new("lessonsPassed", MetricKind.Count, "Lessons passed", "الدروس المجتازة"),
        new("tasksDone", MetricKind.Count, "Tasks done", "المهام المنجزة"),
        new("submissions", MetricKind.Count, "Submissions", "التسليمات"),
        new("sessionsCompleted", MetricKind.Count, "Sessions completed", "الجلسات المكتملة"),
        new("xpAwarded", MetricKind.Sum, "XP awarded", "نقاط الخبرة الممنوحة"),
    ];

    public static readonly IReadOnlyList<MetricDef> Mentor =
    [
        new("tasksDone", MetricKind.Count, "Tasks done", "المهام المنجزة"),
        new("storyPoints", MetricKind.Sum, "Story points", "نقاط القصة"),
        new("activeMembers", MetricKind.Distinct, "Active members", "الأعضاء النشطون"),
        new("reviews", MetricKind.Count, "Reviews", "التقييمات"),
        new("sessionsCompleted", MetricKind.Count, "Sessions completed", "الجلسات المكتملة"),
        new("chatMessages", MetricKind.Count, "Chat messages", "رسائل المحادثة"),
    ];

    public static readonly IReadOnlyList<MetricDef> Teacher =
    [
        new("activeStudents", MetricKind.Distinct, "Active students", "الطلاب النشطون"),
        new("lessonsPassed", MetricKind.Count, "Lessons passed", "الدروس المجتازة"),
        new("assignmentsSubmitted", MetricKind.Count, "Assignments submitted", "الواجبات المسلّمة"),
        new("averageScore", MetricKind.Average, "Average score (%)", "متوسط الدرجة (%)", XlsxFormat.Decimal),
    ];

    /// <summary>The value of each metric over [fromUtc, toUtc).</summary>
    public static Dictionary<string, decimal> Aggregate(IReadOnlyList<MetricDef> defs, IReadOnlyList<MetricEvent> events, DateTime fromUtc, DateTime toUtc)
    {
        var inside = events.Where(e => e.AtUtc >= fromUtc && e.AtUtc < toUtc).ToLookup(e => e.Metric);
        var values = new Dictionary<string, decimal>();
        foreach (var def in defs)
        {
            var rows = inside[def.Key].ToList();
            values[def.Key] = def.Kind switch
            {
                MetricKind.Distinct => rows.Where(r => r.Who is not null).Select(r => r.Who).Distinct().Count(),
                MetricKind.Sum => rows.Sum(r => r.Value),
                MetricKind.Average => rows.Count == 0 ? 0 : Math.Round(rows.Average(r => r.Value), 1),
                _ => rows.Count,
            };
        }
        return values;
    }

    public static TrendsDto Build(IReadOnlyList<MetricDef> defs, ReportWindow window, IReadOnlyList<MetricEvent> events)
    {
        var series = window.Weeks()
            .Select(w => new TrendPointDto(w.Start, Aggregate(defs, events, ReportWindow.Utc(w.Start), ReportWindow.Utc(w.End.AddDays(1)))))
            .ToList();
        return new TrendsDto(window.From, window.To, "Week", series,
            Aggregate(defs, events, window.FromUtc, window.ToUtc),
            Aggregate(defs, events, window.PreviousFromUtc, window.FromUtc));
    }
}

// ---------- Window ----------

/// <summary>The days a report covers, both ends included.</summary>
public sealed record ReportWindow(DateOnly From, DateOnly To)
{
    public const int DefaultWeeks = 12;
    public const int MaxDays = 366;

    public int Days => To.DayNumber - From.DayNumber + 1;
    public DateOnly PreviousFrom => From.AddDays(-Days);
    public DateOnly PreviousTo => From.AddDays(-1);
    public DateTime FromUtc => Utc(From);
    public DateTime ToUtc => Utc(To.AddDays(1));
    public DateTime PreviousFromUtc => Utc(PreviousFrom);

    public static DateTime Utc(DateOnly day) => day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);

    /// <summary>Weeks from <see cref="From"/>, seven days each; the last one ends at <see cref="To"/>.</summary>
    public IEnumerable<(DateOnly Start, DateOnly End)> Weeks()
    {
        for (var start = From; start <= To; start = start.AddDays(7))
        {
            var end = start.AddDays(6);
            yield return (start, end > To ? To : end);
        }
    }

    /// <summary>The last 12 weeks up to today by default; from &lt;= to and at most 366 days apart.</summary>
    public static Result<ReportWindow> Parse(DateOnly? from, DateOnly? to, DateOnly today)
    {
        var end = to ?? (from is { } f && f > today ? f : today);
        var start = from ?? end.AddDays(-(DefaultWeeks * 7 - 1));
        var errors = new Dictionary<string, string[]>();
        if (start > end) errors["from"] = ["The start date must be on or before the end date."];
        else if (end.DayNumber - start.DayNumber > MaxDays) errors["to"] = [$"Pick at most {MaxDays} days."];
        return errors.Count > 0 ? Error.Validation(errors) : new ReportWindow(start, end);
    }
}

// ---------- Language ----------

public static class ReportLanguage
{
    /// <summary>en (default) or ar; anything else is VALIDATION_FAILED.</summary>
    public static Result<bool> IsArabic(string? lang) => (lang ?? "en").Trim().ToLowerInvariant() switch
    {
        "" or "en" => false,
        "ar" => true,
        _ => Error.Validation(new Dictionary<string, string[]> { ["lang"] = ["Use en or ar."] }),
    };

    public static string T(bool arabic, string english, string arabicText) => arabic ? arabicText : english;
}

/// <summary>The Summary and Trends sheets every export starts with.</summary>
public static class ReportSheets
{
    public static XlsxSheet Summary(bool ar, IReadOnlyList<MetricDef> defs, TrendsDto trends)
    {
        var t = (string en, string a) => ReportLanguage.T(ar, en, a);
        var sheet = new XlsxSheet(t("Summary", "الملخص"),
        [
            new(t("Metric", "المؤشر")),
            new(t($"Current ({trends.From:yyyy-MM-dd} – {trends.To:yyyy-MM-dd})", $"الفترة الحالية ({trends.From:yyyy-MM-dd} – {trends.To:yyyy-MM-dd})"), XlsxFormat.Decimal),
            new(t("Previous period", "الفترة السابقة"), XlsxFormat.Decimal),
            new(t("Change %", "نسبة التغيّر %"), XlsxFormat.Percent),
        ]);
        foreach (var def in defs)
        {
            var current = trends.Current[def.Key];
            var previous = trends.Previous[def.Key];
            sheet.Add(t(def.English, def.Arabic), current, previous, previous == 0 ? null : Math.Round((current - previous) / previous, 4));
        }
        return sheet;
    }

    public static XlsxSheet Trends(bool ar, IReadOnlyList<MetricDef> defs, TrendsDto trends)
    {
        var columns = new List<XlsxColumn> { new(ReportLanguage.T(ar, "Week starting", "بداية الأسبوع"), XlsxFormat.Date) };
        columns.AddRange(defs.Select(d => new XlsxColumn(ReportLanguage.T(ar, d.English, d.Arabic), d.Format)));
        var sheet = new XlsxSheet(ReportLanguage.T(ar, "Trends", "الاتجاهات"), columns);
        foreach (var point in trends.Series)
            sheet.Add([point.Start, .. defs.Select(d => (object?)point.Values[d.Key])]);
        return sheet;
    }

    public static ReportFile File(string prefix, DateOnly today, IReadOnlyList<XlsxSheet> sheets, bool ar) =>
        new(XlsxWriter.Write(sheets, rightToLeft: ar), $"{prefix}-{today:yyyy-MM-dd}.xlsx", XlsxWriter.ContentType);
}

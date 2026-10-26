using System.Globalization;
using System.Text;
using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Application.Reports;

/// <summary>
/// Writes the report email in English or Arabic. The email senders send plain text, so the body is plain text:
/// one line per number with the previous period's value and the change.
/// </summary>
public static class ReportEmailComposer
{
    private static readonly string[] EnglishMonths = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"];
    private static readonly string[] ArabicMonths =
        ["يناير", "فبراير", "مارس", "أبريل", "مايو", "يونيو", "يوليو", "أغسطس", "سبتمبر", "أكتوبر", "نوفمبر", "ديسمبر"];

    private static readonly Dictionary<string, (string En, string Ar)> Labels = new()
    {
        // Admin
        ["activeStudents"] = ("Active students", "الطلاب النشطون"),
        ["newStudents"] = ("New students", "الطلاب الجدد"),
        ["lessonsPassed"] = ("Lessons passed", "الدروس المجتازة"),
        ["squadTasksDone"] = ("Squad tasks done", "مهام الفرق المنجزة"),
        ["submissions"] = ("Project submissions", "تسليمات المشاريع"),
        ["mentorSessionsCompleted"] = ("Mentor sessions completed", "جلسات الإرشاد المكتملة"),
        ["pendingRequests"] = ("Pending requests", "الطلبات المعلقة"),
        ["certificatesIssued"] = ("Certificates issued", "الشهادات الصادرة"),
        // Mentor
        ["tasksDone"] = ("Tasks done in your squads", "المهام المنجزة في فرقك"),
        ["storyPoints"] = ("Story points done", "نقاط القصص المنجزة"),
        ["activeMembers"] = ("Active squad members", "أعضاء الفرق النشطون"),
        ["reviewsWaiting"] = ("Reviews waiting", "مراجعات في الانتظار"),
        ["upcomingSessions"] = ("Upcoming sessions (next 7 days)", "الجلسات القادمة (خلال 7 أيام)"),
        ["inactiveStudents"] = ("Students without activity for 7+ days", "طلاب بلا نشاط منذ 7 أيام أو أكثر"),
        // Teacher
        ["classActiveStudents"] = ("Active students in your classes", "الطلاب النشطون في فصولك"),
        ["classLessonsPassed"] = ("Lessons passed", "الدروس المجتازة"),
        ["assignmentsSubmitted"] = ("Assignments submitted", "الواجبات المسلّمة"),
        ["waitingForGrade"] = ("Waiting for a grade", "في انتظار التقييم"),
        ["averageScore"] = ("Average score", "متوسط الدرجات"),
    };

    public static string Label(string key, string language) =>
        Labels.TryGetValue(key, out var label) ? language == "ar" ? label.Ar : label.En : key;

    /// <summary>"Junior Hub · Weekly report · 19–26 Oct 2026".</summary>
    public static string Subject(ReportFrequency frequency, ReportPeriod period, string language)
    {
        var range = FormatRange(period.FromUtc, period.ToUtc, language);
        return language == "ar"
            ? $"جونيور هب · {(frequency == ReportFrequency.Weekly ? "التقرير الأسبوعي" : "التقرير الشهري")} · {range}"
            : $"Junior Hub · {(frequency == ReportFrequency.Weekly ? "Weekly" : "Monthly")} report · {range}";
    }

    public static EmailMessage Compose(
        ReportRecipient recipient, ReportFrequency frequency, string language, ReportPeriod period, IReadOnlyList<ReportMetric> metrics, string reportUrl)
    {
        var ar = language == "ar";
        var range = FormatRange(period.FromUtc, period.ToUtc, language);
        var previousRange = FormatRange(period.PreviousFromUtc, period.FromUtc, language);
        var body = new StringBuilder();

        if (ar)
        {
            body.AppendLine($"مرحبًا {recipient.FullName}،").AppendLine();
            body.AppendLine(frequency == ReportFrequency.Weekly
                ? $"هذا ملخص أسبوعك في جونيور هب ({range})، مقارنةً بالأسبوع السابق ({previousRange})."
                : $"هذا ملخص شهرك في جونيور هب ({range})، مقارنةً بالشهر السابق ({previousRange}).");
        }
        else
        {
            body.AppendLine($"Hello {recipient.FullName},").AppendLine();
            body.AppendLine(frequency == ReportFrequency.Weekly
                ? $"Here is your weekly Junior Hub summary for {range}, compared with the week before ({previousRange})."
                : $"Here is your monthly Junior Hub summary for {range}, compared with the month before ({previousRange}).");
        }
        body.AppendLine();

        foreach (var metric in metrics)
            body.AppendLine(Line(metric, language));

        body.AppendLine();
        body.AppendLine(ar ? $"افتح التقرير الكامل: {reportUrl}" : $"Open the full report: {reportUrl}");
        body.AppendLine();
        body.AppendLine(ar
            ? "وصلتك هذه الرسالة لأن التقارير المجدولة مفعّلة في حسابك. يمكنك تغييرها أو إيقافها من إعدادات جونيور هب."
            : "You get this email because scheduled reports are on for your account. You can change or stop them in your Junior Hub settings.");
        body.AppendLine();
        body.Append(ar ? "فريق جونيور هب" : "The Junior Hub team");

        return new EmailMessage(recipient.Email, Subject(frequency, period, language), body.ToString());
    }

    /// <summary>"- Active students: 42 (previous 38, +10.5%)".</summary>
    public static string Line(ReportMetric metric, string language)
    {
        var ar = language == "ar";
        var value = Format(metric.Current, metric.IsPercent);
        var line = $"- {Label(metric.Key, language)}: {value}";
        if (metric.Previous is null)
            return line + (ar ? " (الآن)" : " (now)");
        return line + (ar
            ? $" (السابق {Format(metric.Previous, metric.IsPercent)}، {Change(metric.Current, metric.Previous, language)})"
            : $" (previous {Format(metric.Previous, metric.IsPercent)}, {Change(metric.Current, metric.Previous, language)})");
    }

    /// <summary>The change from the previous period in percent: "+10.5%", "-20%", "no change" or "new".</summary>
    public static string Change(decimal? current, decimal? previous, string language)
    {
        var ar = language == "ar";
        if (current is null || previous is null) return "—";
        if (current == previous) return ar ? "بدون تغيير" : "no change";
        if (previous == 0) return ar ? "جديد" : "new";
        var percent = Math.Round((current.Value - previous.Value) / Math.Abs(previous.Value) * 100, 1);
        return (percent > 0 ? "+" : "") + percent.ToString("0.#", CultureInfo.InvariantCulture) + "%";
    }

    private static string Format(decimal? value, bool percent) => value is null
        ? "—"
        : value.Value.ToString("0.#", CultureInfo.InvariantCulture) + (percent ? "%" : "");

    /// <summary>"19–26 Oct 2026", "28 Sep – 26 Oct 2026" or "29 Dec 2025 – 5 Jan 2026", in Cairo days.</summary>
    public static string FormatRange(DateTime fromUtc, DateTime toUtc, string language)
    {
        var months = language == "ar" ? ArabicMonths : EnglishMonths;
        var (from, _) = SchoolCalendar.FromUtc(fromUtc);
        var (to, _) = SchoolCalendar.FromUtc(toUtc);
        if (from.Year != to.Year)
            return $"{from.Day} {months[from.Month - 1]} {from.Year} – {to.Day} {months[to.Month - 1]} {to.Year}";
        if (from.Month != to.Month)
            return $"{from.Day} {months[from.Month - 1]} – {to.Day} {months[to.Month - 1]} {to.Year}";
        return $"{from.Day}–{to.Day} {months[to.Month - 1]} {to.Year}";
    }
}

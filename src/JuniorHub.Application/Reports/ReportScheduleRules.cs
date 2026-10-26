using JuniorHub.Application.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Application.Reports;

/// <summary>The time a report covers: [FromUtc, ToUtc), compared with [PreviousFromUtc, FromUtc).</summary>
public sealed record ReportPeriod(DateTime PreviousFromUtc, DateTime FromUtc, DateTime ToUtc);

/// <summary>
/// When scheduled reports go out (26 Oct 2026): at 08:00 Cairo time on the chosen day of the week (weekly) or of the
/// month (monthly). A report is due once the latest such time has passed and nothing was sent since; a schedule saved
/// after that time waits for the next one, so turning it on never sends at once.
/// </summary>
public static class ReportScheduleRules
{
    public static readonly TimeOnly SendTime = new(8, 0);

    /// <summary>The latest scheduled time at or before <paramref name="nowUtc"/>.</summary>
    public static DateTime LatestOccurrenceUtc(ReportFrequency frequency, int dayOfWeek, int dayOfMonth, DateTime nowUtc)
    {
        var (today, _) = SchoolCalendar.FromUtc(nowUtc);
        DateOnly day;
        if (frequency == ReportFrequency.Weekly)
        {
            day = today.AddDays(-(((int)today.DayOfWeek - dayOfWeek + 7) % 7));
            if (SchoolCalendar.ToUtc(day, SendTime) > nowUtc) day = day.AddDays(-7);
        }
        else
        {
            day = new DateOnly(today.Year, today.Month, dayOfMonth);
            if (SchoolCalendar.ToUtc(day, SendTime) > nowUtc) day = day.AddMonths(-1);
        }
        return SchoolCalendar.ToUtc(day, SendTime);
    }

    /// <summary>The first scheduled time after <paramref name="nowUtc"/>.</summary>
    public static DateTime NextOccurrenceUtc(ReportFrequency frequency, int dayOfWeek, int dayOfMonth, DateTime nowUtc)
    {
        var (latestDay, _) = SchoolCalendar.FromUtc(LatestOccurrenceUtc(frequency, dayOfWeek, dayOfMonth, nowUtc));
        var next = frequency == ReportFrequency.Weekly ? latestDay.AddDays(7) : latestDay.AddMonths(1);
        return SchoolCalendar.ToUtc(next, SendTime);
    }

    /// <summary>
    /// Whether the report should go out now: enabled, and the latest scheduled time is after the last email
    /// (or, before the first one, after the schedule was last saved).
    /// </summary>
    public static bool IsDue(bool enabled, ReportFrequency frequency, int dayOfWeek, int dayOfMonth, DateTime? lastSentUtc, DateTime updatedUtc,
        DateTime nowUtc)
    {
        if (!enabled) return false;
        var latest = LatestOccurrenceUtc(frequency, dayOfWeek, dayOfMonth, nowUtc);
        return latest > (lastSentUtc ?? updatedUtc);
    }

    /// <summary>When the next scheduled email goes out: null when off; a time already passed means it is on its way.</summary>
    public static DateTime? NextSendUtc(bool enabled, ReportFrequency frequency, int dayOfWeek, int dayOfMonth, DateTime? lastSentUtc,
        DateTime updatedUtc, DateTime nowUtc)
    {
        if (!enabled) return null;
        return IsDue(enabled, frequency, dayOfWeek, dayOfMonth, lastSentUtc, updatedUtc, nowUtc)
            ? LatestOccurrenceUtc(frequency, dayOfWeek, dayOfMonth, nowUtc)
            : NextOccurrenceUtc(frequency, dayOfWeek, dayOfMonth, nowUtc);
    }

    /// <summary>The week or month that ends at <paramref name="endUtc"/>, and the one before it.</summary>
    public static ReportPeriod PeriodEnding(ReportFrequency frequency, DateTime endUtc) => frequency == ReportFrequency.Weekly
        ? new ReportPeriod(endUtc.AddDays(-14), endUtc.AddDays(-7), endUtc)
        : new ReportPeriod(endUtc.AddMonths(-2), endUtc.AddMonths(-1), endUtc);
}

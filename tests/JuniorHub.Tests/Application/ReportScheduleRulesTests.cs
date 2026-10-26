using JuniorHub.Application.Common;
using JuniorHub.Application.Reports;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Tests.Application;

/// <summary>When scheduled reports go out: 08:00 Cairo time on the chosen day, once per week or month (26 Oct 2026).</summary>
public sealed class ReportScheduleRulesTests
{
    private static DateTime Utc(int y, int m, int d, int h, int min = 0) => new(y, m, d, h, min, 0, DateTimeKind.Utc);

    [Fact]
    public void Weekly_reports_go_out_at_8_Cairo_time_on_the_chosen_day()
    {
        // Winter: Cairo is UTC+2, so Sunday 4 Jan 2026 08:00 Cairo is 06:00 UTC.
        var wednesday = Utc(2026, 1, 7, 10);
        Assert.Equal(Utc(2026, 1, 4, 6), ReportScheduleRules.LatestOccurrenceUtc(ReportFrequency.Weekly, 0, 1, wednesday));
        Assert.Equal(Utc(2026, 1, 11, 6), ReportScheduleRules.NextOccurrenceUtc(ReportFrequency.Weekly, 0, 1, wednesday));
        // Wednesday itself (3) is today: the latest is today 08:00 once it has passed.
        Assert.Equal(Utc(2026, 1, 7, 6), ReportScheduleRules.LatestOccurrenceUtc(ReportFrequency.Weekly, 3, 1, wednesday));

        // A minute before 08:00 Cairo on the day, the latest is still last week's.
        Assert.Equal(Utc(2026, 1, 4, 6), ReportScheduleRules.LatestOccurrenceUtc(ReportFrequency.Weekly, 0, 1, Utc(2026, 1, 11, 5, 59)));
        Assert.Equal(Utc(2026, 1, 11, 6), ReportScheduleRules.LatestOccurrenceUtc(ReportFrequency.Weekly, 0, 1, Utc(2026, 1, 11, 6)));
    }

    [Fact]
    public void The_send_time_is_8_in_Cairo_in_summer_too()
    {
        var latest = ReportScheduleRules.LatestOccurrenceUtc(ReportFrequency.Weekly, 4, 1, Utc(2026, 7, 20, 12));
        var (day, time) = SchoolCalendar.FromUtc(latest);
        Assert.Equal(DayOfWeek.Thursday, day.DayOfWeek);
        Assert.Equal(new TimeOnly(8, 0), time);
        Assert.Equal(new DateOnly(2026, 7, 16), day);
    }

    [Fact]
    public void Monthly_reports_go_out_on_the_chosen_day_of_the_month()
    {
        Assert.Equal(Utc(2026, 1, 15, 6), ReportScheduleRules.LatestOccurrenceUtc(ReportFrequency.Monthly, 0, 15, Utc(2026, 1, 20, 0)));
        Assert.Equal(Utc(2026, 1, 15, 6), ReportScheduleRules.LatestOccurrenceUtc(ReportFrequency.Monthly, 0, 15, Utc(2026, 2, 10, 0)));
        Assert.Equal(Utc(2026, 2, 15, 6), ReportScheduleRules.NextOccurrenceUtc(ReportFrequency.Monthly, 0, 15, Utc(2026, 2, 10, 0)));
        // Across the new year.
        Assert.Equal(Utc(2025, 12, 28, 6), ReportScheduleRules.LatestOccurrenceUtc(ReportFrequency.Monthly, 0, 28, Utc(2026, 1, 5, 0)));
    }

    [Fact]
    public void A_report_is_sent_once_per_period()
    {
        var saved = Utc(2026, 1, 1, 0);
        var sunday = Utc(2026, 1, 4, 6, 10);
        Assert.True(ReportScheduleRules.IsDue(true, ReportFrequency.Weekly, 0, 1, null, saved, sunday));

        // Sent at 08:10 Cairo: not again that week, also not the next rounds.
        Assert.False(ReportScheduleRules.IsDue(true, ReportFrequency.Weekly, 0, 1, sunday, saved, sunday.AddMinutes(15)));
        Assert.False(ReportScheduleRules.IsDue(true, ReportFrequency.Weekly, 0, 1, sunday, saved, Utc(2026, 1, 10, 23)));
        // The next Sunday it is due again.
        Assert.True(ReportScheduleRules.IsDue(true, ReportFrequency.Weekly, 0, 1, sunday, saved, Utc(2026, 1, 11, 6, 5)));

        // Monthly: once the month's day passed.
        var monthly = Utc(2026, 1, 1, 6);
        Assert.False(ReportScheduleRules.IsDue(true, ReportFrequency.Monthly, 0, 1, monthly, saved, Utc(2026, 1, 31, 23)));
        Assert.True(ReportScheduleRules.IsDue(true, ReportFrequency.Monthly, 0, 1, monthly, saved, Utc(2026, 2, 1, 6, 1)));
    }

    [Fact]
    public void Turning_reports_on_waits_for_the_next_scheduled_time_and_off_never_sends()
    {
        // Saved on Wednesday: last Sunday does not count.
        var wednesday = Utc(2026, 1, 7, 10);
        Assert.False(ReportScheduleRules.IsDue(true, ReportFrequency.Weekly, 0, 1, null, wednesday, wednesday.AddHours(1)));
        Assert.Equal(Utc(2026, 1, 11, 6), ReportScheduleRules.NextSendUtc(true, ReportFrequency.Weekly, 0, 1, null, wednesday, wednesday));
        Assert.True(ReportScheduleRules.IsDue(true, ReportFrequency.Weekly, 0, 1, null, wednesday, Utc(2026, 1, 11, 6)));

        Assert.False(ReportScheduleRules.IsDue(false, ReportFrequency.Weekly, 0, 1, null, Utc(2025, 1, 1, 0), wednesday));
        Assert.Null(ReportScheduleRules.NextSendUtc(false, ReportFrequency.Weekly, 0, 1, null, wednesday, wednesday));
    }

    [Fact]
    public void The_report_covers_the_last_week_or_month_and_the_one_before()
    {
        var end = Utc(2026, 1, 11, 6);
        var weekly = ReportScheduleRules.PeriodEnding(ReportFrequency.Weekly, end);
        Assert.Equal((Utc(2025, 12, 28, 6), Utc(2026, 1, 4, 6), end), (weekly.PreviousFromUtc, weekly.FromUtc, weekly.ToUtc));
        var monthly = ReportScheduleRules.PeriodEnding(ReportFrequency.Monthly, end);
        Assert.Equal((Utc(2025, 11, 11, 6), Utc(2025, 12, 11, 6), end), (monthly.PreviousFromUtc, monthly.FromUtc, monthly.ToUtc));
    }

    [Fact]
    public void The_email_names_the_period_and_shows_the_change()
    {
        var period = ReportScheduleRules.PeriodEnding(ReportFrequency.Weekly, Utc(2026, 10, 26, 5));
        Assert.Equal("Junior Hub · Weekly report · 19–26 Oct 2026", ReportEmailComposer.Subject(ReportFrequency.Weekly, period, "en"));
        Assert.Equal("جونيور هب · التقرير الأسبوعي · 19–26 أكتوبر 2026", ReportEmailComposer.Subject(ReportFrequency.Weekly, period, "ar"));
        Assert.Equal("28 Sep – 26 Oct 2026", ReportEmailComposer.FormatRange(Utc(2026, 9, 28, 5), Utc(2026, 10, 26, 5), "en"));

        Assert.Equal("+10.5%", ReportEmailComposer.Change(42, 38, "en"));
        Assert.Equal("-50%", ReportEmailComposer.Change(5, 10, "en"));
        Assert.Equal("new", ReportEmailComposer.Change(3, 0, "en"));
        Assert.Equal("no change", ReportEmailComposer.Change(0, 0, "en"));
        Assert.Equal("- Active students: 42 (previous 38, +10.5%)", ReportEmailComposer.Line(new ReportMetric("activeStudents", 42, 38), "en"));
        Assert.Equal("- Reviews waiting: 2 (now)", ReportEmailComposer.Line(new ReportMetric("reviewsWaiting", 2, null), "en"));
        Assert.Equal("- Average score: 78.5% (previous 70%, +12.1%)", ReportEmailComposer.Line(new ReportMetric("averageScore", 78.5m, 70, true), "en"));
        Assert.Equal("- الطلاب النشطون: 42 (السابق 38، +10.5%)", ReportEmailComposer.Line(new ReportMetric("activeStudents", 42, 38), "ar"));
    }
}

namespace JuniorHub.Application.Common;

/// <summary>Dates as students see them. The streak counts days in Cairo time (FR-HUB-02).</summary>
public static class SchoolCalendar
{
    // "Africa/Cairo" on Linux and macOS; Windows servers without ICU only know "Egypt Standard Time".
    private static readonly TimeZoneInfo Cairo =
        TimeZoneInfo.TryFindSystemTimeZoneById("Africa/Cairo", out var iana) ? iana
        : TimeZoneInfo.FindSystemTimeZoneById("Egypt Standard Time");

    public static DateOnly Today(TimeProvider clock) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), Cairo).DateTime);

    /// <summary>A school day and time (Cairo) as UTC.</summary>
    public static DateTime ToUtc(DateOnly day, TimeOnly time) =>
        TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(time, DateTimeKind.Unspecified), Cairo);

    /// <summary>A UTC time as the school day and time (Cairo).</summary>
    public static (DateOnly Day, TimeOnly Time) FromUtc(DateTime utc)
    {
        var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Cairo);
        return (DateOnly.FromDateTime(local), TimeOnly.FromDateTime(local));
    }
}

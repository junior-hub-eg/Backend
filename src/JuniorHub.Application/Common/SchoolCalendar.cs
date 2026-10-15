namespace JuniorHub.Application.Common;

/// <summary>Dates as students see them. The streak counts days in Cairo time (FR-HUB-02).</summary>
public static class SchoolCalendar
{
    private static readonly TimeZoneInfo Cairo = TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo");

    public static DateOnly Today(TimeProvider clock) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), Cairo).DateTime);
}

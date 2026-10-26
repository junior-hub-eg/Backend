using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Platform;

namespace JuniorHub.Application.Reports;

/// <summary>GET/PUT me/report-schedule. Frequency is "Weekly" or "Monthly", language "en" or "ar".</summary>
public sealed record ReportScheduleDto(
    bool Enabled, string Frequency, int DayOfWeek, int DayOfMonth, string Language, string Email, DateTime? LastSentUtc, DateTime? NextSendUtc);

public sealed record UpdateReportScheduleRequest(bool? Enabled, string? Frequency, int? DayOfWeek, int? DayOfMonth, string? Language);

/// <summary>Who gets the report.</summary>
public sealed record ReportRecipient(Guid Id, string Email, string FullName, UserRole Role, bool IsActive);

/// <summary>
/// One number of the report. <paramref name="Previous"/> is null for numbers that are a snapshot of now (for example
/// requests waiting), which have nothing to compare with; <paramref name="Current"/> is null when there is no value
/// (an average of nothing).
/// </summary>
public sealed record ReportMetric(string Key, decimal? Current, decimal? Previous, bool IsPercent = false);

public interface IReportScheduleRepository
{
    Task<ReportSchedule?> GetAsync(Guid userId, CancellationToken cancellationToken);
    void Add(ReportSchedule schedule);
    Task<IReadOnlyList<ReportSchedule>> GetEnabledAsync(CancellationToken cancellationToken);
    Task<ReportRecipient?> GetRecipientAsync(Guid userId, CancellationToken cancellationToken);
}

/// <summary>The numbers of a user's report for a period, by role.</summary>
public interface IReportSummaryReader
{
    Task<IReadOnlyList<ReportMetric>> GetAsync(ReportRecipient recipient, ReportPeriod period, DateTime nowUtc, CancellationToken cancellationToken);
}

/// <summary>Scheduled report emails: the switch for the background sender and the dashboard links in the email.</summary>
public sealed class ReportEmailOptions
{
    public const string SectionName = "ReportEmails";

    /// <summary>Whether the background service sends the scheduled reports (the "send now" button always works).</summary>
    public bool Enabled { get; init; } = true;

    public string AdminReportUrl { get; init; } = "https://junior-hub-admin.vercel.app/admin/reports";
    public string MentorReportUrl { get; init; } = "https://junor-hub-front.vercel.app/mentor/reports";
    public string TeacherReportUrl { get; init; } = "https://junor-hub-front.vercel.app/teacher/progress";
}

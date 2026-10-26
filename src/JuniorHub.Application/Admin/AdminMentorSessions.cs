using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Application.MentorArea;
using JuniorHub.Application.Platform;
using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Mentorship;

namespace JuniorHub.Application.Admin;

/*
 * The admin's view of the mentors' sessions, availability and feedback (26 Oct 2026): the session list across mentors,
 * the Mentor Details profile numbers, the feedback list, and cancelling a session.
 */

public interface IAdminMentorSessionsRepository
{
    /// <summary>Booked rows matching the filters; a group session comes back as one row per student.</summary>
    /// <param name="status">Upcoming, Completed, Cancelled or NoShow; null for all.</param>
    Task<IReadOnlyList<AdminSessionRow>> GetSessionRowsAsync(
        Guid? mentorId, MentorSessionStatus? status, DateTime? fromUtc, DateTime? toUtc, DateTime nowUtc, CancellationToken cancellationToken);

    Task<AdminMentorProfileDto?> GetProfileAsync(Guid mentorId, DateTime nowUtc, CancellationToken cancellationToken);

    Task<AdminMentorFeedbackPageDto?> GetFeedbackAsync(Guid mentorId, int page, int pageSize, CancellationToken cancellationToken);

    Task<MentorSession?> FindSessionAsync(Guid sessionId, CancellationToken cancellationToken);
}

public sealed record AdminSessionRow(
    Guid Id, Guid MentorId, string MentorName, string MentorPhotoUrl, string? MentorMeetingLink, Guid StudentId, string StudentName, string? StudentPhotoUrl,
    MentorSessionType Type, DateTime StartsUtc, DateTime? CancelledUtc, bool IsNoShow, string? Topic, string? MeetingLink, string? SquadName);

public sealed record AdminSessionStudentDto(Guid Id, string FullName, string? PhotoUrl);

/// <param name="Title">The mentor's topic, or empty when none was written (the page shows the type).</param>
/// <param name="Students">One for a 1:1 session, every booked student for a group session.</param>
/// <param name="SquadName">The squad of the (first) student, when the mentor monitors it.</param>
/// <param name="MeetingLink">The session's own link, else the mentor's default one.</param>
public sealed record AdminSessionDto(
    Guid Id, Guid MentorId, string MentorName, string MentorPhotoUrl, string Type, string Title, DateTime StartsUtc, DateTime EndsUtc, string Status,
    string? MeetingLink, IReadOnlyList<AdminSessionStudentDto> Students, string? SquadName);

public sealed record AdminSessionsPageDto(IReadOnlyList<AdminSessionDto> Items, int Total, int Page, int PageSize);

/// <param name="DayOfWeek">0 (Sunday) to 6 (Saturday).</param>
/// <param name="StartTime">"HH:mm" school time; a session lasts 45 minutes.</param>
public sealed record AdminAvailabilitySlotDto(int DayOfWeek, string StartTime, string EndTime);

/// <param name="RatingBreakdown">How many reviews gave 5, 4, 3, 2 and 1 stars, in that order.</param>
/// <param name="FeedbackRatePercent">Completed sessions the student reviewed, 0-100; null with no completed session.</param>
/// <param name="AverageReplyHours">How long the mentor takes to answer a student's direct message (last 90 days); null when unknown.</param>
/// <param name="LoadPercent">Current students out of the maximum, 0-100+.</param>
/// <param name="WeeklyAvailableHours">The weekly slots in hours.</param>
/// <param name="MentoringHours">Sum of the completed sessions' durations.</param>
public sealed record AdminMentorProfileDto(
    Guid Id,
    string FullName,
    string Bio,
    string? Email,
    string? Phone,
    DateTime? JoinedUtc,
    IReadOnlyList<string> Languages,
    IReadOnlyList<string> Skills,
    string? MeetingLink,
    int MaxStudents,
    int MaxSquads,
    int CurrentStudents,
    int CurrentSquads,
    int LoadPercent,
    IReadOnlyList<AdminAvailabilitySlotDto> Availability,
    double WeeklyAvailableHours,
    IReadOnlyList<TimeOffDto> TimeOff,
    decimal AverageRating,
    int RatingsCount,
    IReadOnlyList<int> RatingBreakdown,
    int? FeedbackRatePercent,
    double? AverageReplyHours,
    int SessionsCompleted,
    int SessionsUpcoming,
    int SessionsNoShow,
    int SessionsCancelled,
    double MentoringHours);

public sealed record AdminFeedbackDto(
    Guid Id, Guid StudentId, string StudentName, string? StudentPhotoUrl, int Rating, string Comment, DateTime CreatedUtc, Guid SessionId, DateTime? SessionStartsUtc,
    string? SessionTopic);

public sealed record AdminMentorFeedbackPageDto(IReadOnlyList<AdminFeedbackDto> Items, int Total, int Page, int PageSize, decimal AverageRating);

public sealed record CancelSessionByAdminRequest(string? Reason);

public static class AdminMentorSessionsErrors
{
    public const int ReasonMaxLength = 300;

    public static readonly Error SessionNotFound = new("SESSION_NOT_FOUND", "We could not find this session.", ErrorType.NotFound);
    public static readonly Error ReasonTooLong = new("TEXT_TOO_LONG", $"Keep the reason under {ReasonMaxLength} characters.", ErrorType.Validation);
    public static readonly Error InvalidRange = new("INVALID_DATES", "The end of the range comes after its start.", ErrorType.Validation);
}

public sealed class GetAdminSessionsHandler(IAdminMentorSessionsRepository repo, TimeProvider clock)
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;

    public async Task<Result<AdminSessionsPageDto>> HandleAsync(
        Guid? mentorId, MentorSessionStatus? status, DateTime? fromUtc, DateTime? toUtc, int? page, int? pageSize, CancellationToken cancellationToken)
    {
        if (fromUtc is { } f && toUtc is { } t && t < f) return AdminMentorSessionsErrors.InvalidRange;
        var size = Math.Clamp(pageSize ?? DefaultPageSize, 1, MaxPageSize);
        var number = Math.Max(1, page ?? 1);
        var now = clock.GetUtcNow().UtcDateTime;
        var rows = await repo.GetSessionRowsAsync(mentorId, status, fromUtc, toUtc, now, cancellationToken);

        // A group session is one booking per student at the same time: one session with every student.
        var sessions = rows
            .GroupBy(r => r.Type == MentorSessionType.Group ? $"{r.MentorId}|g|{r.StartsUtc:O}|{r.CancelledUtc is null}" : r.Id.ToString())
            .Select(g =>
            {
                var first = g.OrderBy(r => r.Id).First();
                var status = first.CancelledUtc is not null ? MentorSessionStatus.Cancelled
                    : now < first.StartsUtc ? MentorSessionStatus.Upcoming
                    : g.All(r => r.IsNoShow) ? MentorSessionStatus.NoShow
                    : MentorSessionStatus.Completed;
                return new AdminSessionDto(first.Id, first.MentorId, first.MentorName, first.MentorPhotoUrl, first.Type.ToString(),
                    g.Select(r => r.Topic).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x)) ?? "",
                    first.StartsUtc, first.StartsUtc.AddMinutes(MentorSession.DurationMinutes), status.ToString(),
                    g.Select(r => r.MeetingLink).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x)) ?? first.MentorMeetingLink,
                    g.Select(r => new AdminSessionStudentDto(r.StudentId, r.StudentName, r.StudentPhotoUrl)).ToList(),
                    g.Select(r => r.SquadName).FirstOrDefault(x => x is not null));
            })
            // Upcoming first (soonest first), then the past ones (latest first).
            .OrderBy(s => s.StartsUtc >= now ? 0 : 1)
            .ThenBy(s => s.StartsUtc >= now ? s.StartsUtc.Ticks : -s.StartsUtc.Ticks)
            .ToList();
        return new AdminSessionsPageDto(sessions.Skip((number - 1) * size).Take(size).ToList(), sessions.Count, number, size);
    }
}

public sealed class GetAdminMentorProfileHandler(IAdminMentorSessionsRepository repo, TimeProvider clock)
{
    public async Task<Result<AdminMentorProfileDto>> HandleAsync(Guid mentorId, CancellationToken cancellationToken) =>
        await repo.GetProfileAsync(mentorId, clock.GetUtcNow().UtcDateTime, cancellationToken) is { } profile ? profile : AdminErrors.MentorNotFound;
}

public sealed class GetAdminMentorFeedbackHandler(IAdminMentorSessionsRepository repo)
{
    public const int DefaultPageSize = 10;

    public async Task<Result<AdminMentorFeedbackPageDto>> HandleAsync(Guid mentorId, int? page, int? pageSize, CancellationToken cancellationToken) =>
        await repo.GetFeedbackAsync(mentorId, Math.Max(1, page ?? 1), Math.Clamp(pageSize ?? DefaultPageSize, 1, 50), cancellationToken) is { } feedback
            ? feedback
            : AdminErrors.MentorNotFound;
}

/// <summary>The admin cancels a mentor's session; the student and the mentor are told, with the reason.</summary>
public sealed class CancelSessionByAdminHandler(IAdminMentorSessionsRepository repo, IUnitOfWork unitOfWork, NotificationService notifications, TimeProvider clock)
{
    public async Task<Result<bool>> HandleAsync(Guid mentorId, Guid sessionId, CancelSessionByAdminRequest? request, CancellationToken cancellationToken)
    {
        var reason = string.IsNullOrWhiteSpace(request?.Reason) ? null : request.Reason.Trim();
        if (reason?.Length > AdminMentorSessionsErrors.ReasonMaxLength) return AdminMentorSessionsErrors.ReasonTooLong;
        if (await repo.FindSessionAsync(sessionId, cancellationToken) is not { } session || session.MentorId != mentorId)
            return AdminMentorSessionsErrors.SessionNotFound;
        try
        {
            session.Cancel(clock.GetUtcNow().UtcDateTime);
        }
        catch (DomainException ex)
        {
            return new Error(ex.Code, ex.Message, ErrorType.Conflict);
        }
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var (day, time) = SchoolCalendar.FromUtc(session.StartsUtc);
        var at = $"{day:yyyy-MM-dd} {time:HH:mm}";
        var whyAr = reason is null ? "" : $" السبب: {reason}";
        var whyEn = reason is null ? "" : $" Reason: {reason}";
        await notifications.SendAsync(session.StudentId, NotificationType.SessionCancelled, "/learner/mentors", at,
            $"الإدارة ألغت جلستك مع المنتور يوم {at}.{whyAr}", $"The admin cancelled your mentor session of {at}.{whyEn}", cancellationToken);
        await notifications.SendAsync(session.MentorId, NotificationType.SessionCancelled, "/mentor/calendar", at,
            $"الإدارة ألغت جلسة {at}.{whyAr}", $"The admin cancelled your session of {at}.{whyEn}", cancellationToken);
        return true;
    }
}

using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Domain.Activity;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Mentorship;

namespace JuniorHub.Application.Mentorship;

// ─── Repository additions ────────────────────────────────────────────────────

/// <summary>Monitor dashboard data access methods added in the mentor-dashboard feature (24 Oct 2026).</summary>
public interface IMonitorDashboardRepository
{
    /// <summary>All sessions for a mentor, optionally filtered by status, newest first.</summary>
    Task<IReadOnlyList<MentorSession>> GetMonitorSessionsAsync(Guid mentorId, MentorSessionStatus? status, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>One of the mentor's own sessions, tracked, or null.</summary>
    Task<MentorSession?> GetMonitorSessionAsync(Guid sessionId, Guid mentorId, CancellationToken cancellationToken);

    /// <summary>The tracked Mentor row for a mentor account.</summary>
    Task<Mentor?> GetMentorTrackedAsync(Guid mentorId, CancellationToken cancellationToken);

    /// <summary>Activity events for the mentor's students in the last <paramref name="days"/> days, newest first.</summary>
    Task<IReadOnlyList<ActivityEvent>> GetMentorStudentActivityAsync(Guid mentorId, int days, CancellationToken cancellationToken);

    /// <summary>Sessions for this mentor starting in [fromUtc, toUtc], not cancelled.</summary>
    Task<IReadOnlyList<MentorSession>> GetUpcomingSessionsAsync(Guid mentorId, DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken);

    Task<int> CountUnreadMessagesForMentorAsync(Guid mentorId, CancellationToken cancellationToken);
    Task<int> CountUnreadMessagesForStudentAsync(Guid studentId, CancellationToken cancellationToken);

    Task<IReadOnlyList<MonitorStudentDto>> GetMonitorStudentsAsync(Guid mentorId, CancellationToken cancellationToken);
    Task<MonitorStudentDto?> GetMonitorStudentDetailAsync(Guid mentorId, Guid studentId, CancellationToken cancellationToken);

    Task<IReadOnlyList<SessionFeedback>> GetMentorFeedbackAsync(Guid mentorId, CancellationToken cancellationToken);
    void AddSessionFeedback(SessionFeedback feedback);

    Task<IReadOnlyList<DirectMessage>> GetConversationsForUserAsync(Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<DirectMessage>> GetMessagesBetweenAsync(Guid userA, Guid userB, CancellationToken cancellationToken);
    void AddDirectMessage(DirectMessage message);
    Task MarkMessagesReadAsync(Guid recipientId, Guid senderId, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>The full names of these students, by student id (missing ids are left out).</summary>
    Task<IReadOnlyDictionary<Guid, string>> GetStudentNamesAsync(IReadOnlyCollection<Guid> studentIds, CancellationToken cancellationToken);

    Task<IReadOnlyList<MentorSlot>> GetMentorSlotsAsync(Guid mentorId, CancellationToken cancellationToken);
    Task SetMentorSlotsAsync(Guid mentorId, IReadOnlyList<MentorSlot> slots, CancellationToken cancellationToken);
}

// ─── DTOs ────────────────────────────────────────────────────────────────────

public sealed record MonitorHomeDto(
    int TotalStudents,
    int UpcomingSessionsToday,
    int UpcomingSessionsWeek,
    int PendingReviews,
    decimal OverallRating,
    int UnreadMessages,
    IReadOnlyList<MonitorSessionSummaryDto> NextSessions,
    IReadOnlyList<MonitorActivityDto> RecentActivity);

public sealed record MonitorSessionSummaryDto(
    Guid Id,
    Guid StudentId,
    string StudentName,
    string Type,
    DateTime StartsUtc,
    int DurationMinutes,
    string? Topic,
    string? MeetingLink);

public sealed record MonitorActivityDto(
    Guid StudentId,
    string StudentName,
    string EventType,
    DateTime OccurredUtc,
    string? Detail);

public sealed record MonitorSessionDto(
    Guid Id,
    Guid StudentId,
    string StudentName,
    string Type,
    string Status,
    DateTime StartsUtc,
    int DurationMinutes,
    string? Topic,
    string? Agenda,
    string? MeetingLink,
    string? MentorNotes,
    string? FollowUpPoints,
    string? LearningGoals);

public sealed record UpdateSessionDetailsRequest(
    string? Topic,
    string? Agenda,
    string? MeetingLink,
    string? MentorNotes,
    string? FollowUpPoints,
    string? LearningGoals);

public sealed record UpdateMentorProfileRequest(
    string? MeetingLink,
    MentoringLevel? MentoringLevel,
    string? Bio,
    string? Skills,
    string? Languages);

public sealed record MonitorStudentRecentDto(string Title, string When, bool Done);

public sealed record MonitorStudentDto(
    Guid Id,
    string Name,
    string Initials,
    string Track,
    string ProgressTitle,
    int Progress,
    int CompletedLessons,
    int PendingTasks,
    IReadOnlyList<MonitorStudentRecentDto> Recent,
    IReadOnlyList<string> NextSteps,
    IReadOnlyList<string> Badges);

public sealed record FeedbackItemDto(
    Guid Id,
    Guid SessionId,
    string Student,
    string Initials,
    string Track,
    int Rating,
    string Comment,
    DateTime CreatedUtc);

public sealed record MonitorFeedbackDto(
    decimal OverallRating,
    int TotalReviews,
    IReadOnlyList<FeedbackItemDto> Items);

public sealed record SubmitSessionFeedbackRequest(
    int Rating,
    string? Comment);

public sealed record ConversationSummaryDto(
    Guid Id,
    Guid PartnerId,
    string PartnerName,
    string Initials,
    string Track,
    string Preview,
    string Time,
    int Unread);

public sealed record DirectMessageDto(
    Guid Id,
    Guid SenderId,
    Guid RecipientId,
    string From,
    string Text,
    DateTime CreatedUtc,
    string Time);

public sealed record SendMessageRequest(string Text);

public sealed record AvailabilitySlotDto(DayOfWeek DayOfWeek, string StartTime);

public sealed record SlotItemDto(string Time, bool Booked);

public sealed record AvailabilityDayDto(string Key, string Label, string Short, IReadOnlyList<SlotItemDto> Slots);

public sealed record MentorAvailabilityDto(int DurationMinutes, int BookingWindowWeeks, IReadOnlyList<AvailabilityDayDto> Days);

public sealed record UpdateAvailabilityRequest(int BookingWindowWeeks, IReadOnlyList<AvailabilitySlotDto> Slots);

// ─── Handlers ────────────────────────────────────────────────────────────────

/// <summary>Mentor dashboard home: today's / week's sessions, student count, rating, pending reviews, recent activity, unread messages.</summary>
public sealed class GetMonitorHomeHandler(
    ICurrentMentor currentMentor,
    IMentorshipRepository mentorship,
    IMonitorDashboardRepository monitorRepo,
    TimeProvider clock)
{
    private const int RecentActivityDays = 7;
    private const int NextSessionsLimit = 5;

    public async Task<Result<MonitorHomeDto>> HandleAsync(CancellationToken cancellationToken)
    {
        var mentorId = currentMentor.Id;
        var mentor = await monitorRepo.GetMentorTrackedAsync(mentorId, cancellationToken);
        if (mentor is null) return MentorshipErrors.MentorNotFound;

        var nowUtc = clock.GetUtcNow().UtcDateTime;
        var todayEnd = nowUtc.Date.AddDays(1).AddTicks(-1);
        var weekEnd = nowUtc.Date.AddDays(7).AddTicks(-1);

        var todaySessions = await monitorRepo.GetUpcomingSessionsAsync(mentorId, nowUtc, todayEnd, cancellationToken);
        var weekSessions = await monitorRepo.GetUpcomingSessionsAsync(mentorId, nowUtc, weekEnd, cancellationToken);
        var studentCount = await mentorship.CountCurrentStudentsAsync(mentorId, cancellationToken);
        var activity = await monitorRepo.GetMentorStudentActivityAsync(mentorId, RecentActivityDays, cancellationToken);
        var unread = await monitorRepo.CountUnreadMessagesForMentorAsync(mentorId, cancellationToken);

        var next = weekSessions.OrderBy(s => s.StartsUtc).Take(NextSessionsLimit).ToList();
        var recent = activity.Take(20).ToList();
        var names = await monitorRepo.GetStudentNamesAsync(next.Select(s => s.StudentId).Concat(recent.Select(e => e.StudentId)).ToList(), cancellationToken);

        var nextSessions = next
            .Select(s => new MonitorSessionSummaryDto(
                s.Id,
                s.StudentId,
                StudentNames.Of(names, s.StudentId),
                s.Type.ToString(),
                s.StartsUtc,
                MentorSession.DurationMinutes,
                s.Topic,
                s.MeetingLink ?? mentor.MeetingLink))
            .ToList();

        var recentActivity = recent
            .Select(e => new MonitorActivityDto(
                e.StudentId,
                StudentNames.Of(names, e.StudentId),
                e.Type.ToString(),
                e.CreatedUtc,
                e.Text))
            .ToList();

        return new MonitorHomeDto(
            studentCount,
            todaySessions.Count,
            weekSessions.Count,
            0,
            mentor.Rating,
            unread,
            nextSessions,
            recentActivity);
    }
}

/// <summary>The monitor's sessions filtered by status.</summary>
public sealed class GetMonitorSessionsHandler(
    ICurrentMentor currentMentor,
    IMonitorDashboardRepository monitorRepo,
    TimeProvider clock)
{
    public async Task<Result<IReadOnlyList<MonitorSessionDto>>> HandleAsync(string? statusParam, CancellationToken cancellationToken)
    {
        MentorSessionStatus? filter = null;
        if (!string.IsNullOrWhiteSpace(statusParam))
        {
            if (!Enum.TryParse<MentorSessionStatus>(statusParam, ignoreCase: true, out var parsed))
                return new Error("INVALID_STATUS", $"Status must be one of: {string.Join(", ", Enum.GetNames<MentorSessionStatus>())}.", ErrorType.Validation);
            filter = parsed;
        }

        var nowUtc = clock.GetUtcNow().UtcDateTime;
        var sessions = await monitorRepo.GetMonitorSessionsAsync(currentMentor.Id, filter, nowUtc, cancellationToken);
        var names = await monitorRepo.GetStudentNamesAsync(sessions.Select(s => s.StudentId).ToList(), cancellationToken);
        return sessions.Select(s => ToDto(s, StudentNames.Of(names, s.StudentId), nowUtc)).ToList();
    }

    internal static async Task<MonitorSessionDto> ToDtoAsync(MentorSession s, IMonitorDashboardRepository repo, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var names = await repo.GetStudentNamesAsync([s.StudentId], cancellationToken);
        return ToDto(s, StudentNames.Of(names, s.StudentId), nowUtc);
    }

    internal static MonitorSessionDto ToDto(MentorSession s, string studentName, DateTime nowUtc) => new(
        s.Id,
        s.StudentId,
        studentName,
        s.Type.ToString(),
        s.GetStatus(nowUtc).ToString(),
        s.StartsUtc,
        MentorSession.DurationMinutes,
        s.Topic,
        s.Agenda,
        s.MeetingLink,
        s.MentorNotes,
        s.FollowUpPoints,
        s.LearningGoals);
}

/// <summary>Detail of one of the monitor's sessions.</summary>
public sealed class GetMonitorSessionHandler(
    ICurrentMentor currentMentor,
    IMonitorDashboardRepository monitorRepo,
    TimeProvider clock)
{
    public async Task<Result<MonitorSessionDto>> HandleAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        var session = await monitorRepo.GetMonitorSessionAsync(sessionId, currentMentor.Id, cancellationToken);
        if (session is null) return MentorshipErrors.SessionNotFound;
        return await GetMonitorSessionsHandler.ToDtoAsync(session, monitorRepo, clock.GetUtcNow().UtcDateTime, cancellationToken);
    }
}

/// <summary>Updates session details: agenda, notes, links. Also supports marking no-show.</summary>
public sealed class UpdateMonitorSessionHandler(
    ICurrentMentor currentMentor,
    IMonitorDashboardRepository monitorRepo,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<Result<MonitorSessionDto>> HandleAsync(Guid sessionId, UpdateSessionDetailsRequest request, bool? noShow, CancellationToken cancellationToken)
    {
        var session = await monitorRepo.GetMonitorSessionAsync(sessionId, currentMentor.Id, cancellationToken);
        if (session is null) return MentorshipErrors.SessionNotFound;

        var nowUtc = clock.GetUtcNow().UtcDateTime;
        session.UpdateDetails(request.Topic, request.Agenda, request.MeetingLink, request.MentorNotes, request.FollowUpPoints, request.LearningGoals);
        // null: details only; true: the student did not come; false: undo that, the session is completed.
        if (noShow == true) session.MarkNoShow(nowUtc);
        else if (noShow == false) session.ClearNoShow();

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await GetMonitorSessionsHandler.ToDtoAsync(session, monitorRepo, nowUtc, cancellationToken);
    }
}

/// <summary>Updates the mentor's own profile fields available on /monitor/me (PUT).</summary>
public sealed class UpdateMonitorProfileHandler(
    ICurrentMentor currentMentor,
    IMentorshipRepository mentorship,
    IMonitorDashboardRepository monitorRepo,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<MentorProfileDto>> HandleAsync(UpdateMentorProfileRequest request, CancellationToken cancellationToken)
    {
        var mentor = await monitorRepo.GetMentorTrackedAsync(currentMentor.Id, cancellationToken);
        if (mentor is null) return MentorshipErrors.MentorNotFound;

        if (request.MeetingLink is not null) mentor.MeetingLink = request.MeetingLink.Trim();
        if (request.MentoringLevel is not null) mentor.MentoringLevel = request.MentoringLevel;
        if (request.Bio is not null) mentor.Bio = request.Bio.Trim();
        if (request.Skills is not null) mentor.Skills = request.Skills.Trim();
        if (request.Languages is not null) mentor.Languages = request.Languages.Trim();

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await OwnProfile.ForAsync(mentor, mentorship, cancellationToken);
    }
}

/// <summary>GET /monitor/me: the mentor's own profile, with the fields only they see (meeting link, level, booking window).</summary>
public sealed class GetMonitorProfileHandler(ICurrentMentor currentMentor, IMentorshipRepository mentorship, IMonitorDashboardRepository monitorRepo)
{
    public async Task<Result<MentorProfileDto>> HandleAsync(CancellationToken cancellationToken)
    {
        var mentor = await monitorRepo.GetMentorTrackedAsync(currentMentor.Id, cancellationToken);
        if (mentor is null) return MentorshipErrors.MentorNotFound;
        return await OwnProfile.ForAsync(mentor, mentorship, cancellationToken);
    }
}

internal static class OwnProfile
{
    public static async Task<MentorProfileDto> ForAsync(Domain.Mentorship.Mentor mentor, IMentorshipRepository mentorship, CancellationToken cancellationToken)
    {
        var saved = await mentorship.GetMentorAsync(mentor.Id, cancellationToken);
        var trackCode = mentor.Track?.Code ?? saved?.TrackCode ?? "";
        var info = new MentorInfo(mentor.Id, mentor.FullName, mentor.Title, mentor.TrackId, trackCode,
            mentor.PhotoUrl, mentor.YearsOfExperience, mentor.Rating, mentor.Languages, mentor.Availability, mentor.Bio, mentor.Skills, saved?.OtherTracks);
        return new MentorProfileDto(MentorDto.From(info, false), await mentorship.CountCurrentStudentsAsync(mentor.Id, cancellationToken),
            mentor.MeetingLink, mentor.MentoringLevel, mentor.BookingWindowWeeks, info.AllTracks.Select(t => t.Code).ToList());
    }
}

/// <summary>List mentees assigned to the mentor.</summary>
public sealed class GetMonitorStudentsHandler(
    ICurrentMentor currentMentor,
    IMonitorDashboardRepository monitorRepo)
{
    public async Task<Result<IReadOnlyList<MonitorStudentDto>>> HandleAsync(CancellationToken cancellationToken) =>
        (await monitorRepo.GetMonitorStudentsAsync(currentMentor.Id, cancellationToken)).ToList();
}

/// <summary>Detail of a mentee assigned to the mentor.</summary>
public sealed class GetMonitorStudentHandler(
    ICurrentMentor currentMentor,
    IMonitorDashboardRepository monitorRepo)
{
    public async Task<Result<MonitorStudentDto>> HandleAsync(Guid studentId, CancellationToken cancellationToken)
    {
        var detail = await monitorRepo.GetMonitorStudentDetailAsync(currentMentor.Id, studentId, cancellationToken);
        if (detail is null) return new Error("STUDENT_NOT_FOUND", "Student not found or not assigned to you.", ErrorType.NotFound);
        return detail;
    }
}

/// <summary>Mentor views feedback received from completed sessions.</summary>
public sealed class GetMonitorFeedbackHandler(
    ICurrentMentor currentMentor,
    IMonitorDashboardRepository monitorRepo)
{
    public async Task<Result<MonitorFeedbackDto>> HandleAsync(CancellationToken cancellationToken)
    {
        var mentor = await monitorRepo.GetMentorTrackedAsync(currentMentor.Id, cancellationToken);
        if (mentor is null) return MentorshipErrors.MentorNotFound;

        var items = await monitorRepo.GetMentorFeedbackAsync(mentor.Id, cancellationToken);
        var names = await monitorRepo.GetStudentNamesAsync(items.Select(f => f.StudentId).ToList(), cancellationToken);
        var dtos = items.Select(f => new FeedbackItemDto(
            f.Id,
            f.SessionId,
            StudentNames.Of(names, f.StudentId),
            StudentNames.Initials(StudentNames.Of(names, f.StudentId)),
            mentor.Track?.Name ?? "Mentorship",
            f.Rating,
            f.Comment,
            f.CreatedUtc)).ToList();

        var avg = dtos.Count > 0 ? (decimal)Math.Round(dtos.Average(x => (double)x.Rating), 1) : mentor.Rating;
        return new MonitorFeedbackDto(avg, dtos.Count, dtos);
    }
}

/// <summary>Student submits feedback on a completed session.</summary>
public sealed class SubmitSessionFeedbackHandler(
    ICurrentStudent currentStudent,
    IMonitorDashboardRepository monitorRepo,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<Result<FeedbackItemDto>> HandleAsync(Guid sessionId, SubmitSessionFeedbackRequest request, CancellationToken cancellationToken)
    {
        if (request.Rating is < 1 or > 5)
            return new Error("INVALID_RATING", "Rating must be between 1 and 5.", ErrorType.Validation);

        var session = await monitorRepo.GetMonitorSessionAsync(sessionId, Guid.Empty, cancellationToken);
        if (session is null || session.StudentId != currentStudent.Id)
            return MentorshipErrors.SessionNotFound;

        var now = clock.GetUtcNow().UtcDateTime;
        var feedback = new SessionFeedback(sessionId, currentStudent.Id, session.MentorId, request.Rating, request.Comment, now);
        monitorRepo.AddSessionFeedback(feedback);

        // Update mentor's overall rating
        var mentor = await monitorRepo.GetMentorTrackedAsync(session.MentorId, cancellationToken);
        if (mentor is not null)
        {
            var existing = await monitorRepo.GetMentorFeedbackAsync(mentor.Id, cancellationToken);
            var ratings = existing.Select(x => x.Rating).Append(request.Rating).ToList();
            mentor.Rating = (decimal)Math.Round(ratings.Average(), 1);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new FeedbackItemDto(feedback.Id, session.Id, "Student", "ST", "Mentorship", feedback.Rating, feedback.Comment, feedback.CreatedUtc);
    }
}

/// <summary>Mentor gets conversation summaries.</summary>
public sealed class GetMonitorConversationsHandler(
    ICurrentMentor currentMentor,
    IMonitorDashboardRepository monitorRepo)
{
    public async Task<Result<IReadOnlyList<ConversationSummaryDto>>> HandleAsync(CancellationToken cancellationToken)
    {
        var messages = await monitorRepo.GetConversationsForUserAsync(currentMentor.Id, cancellationToken);
        var mentor = await monitorRepo.GetMentorTrackedAsync(currentMentor.Id, cancellationToken);
        var names = await monitorRepo.GetStudentNamesAsync(
            messages.Select(m => m.SenderId == currentMentor.Id ? m.RecipientId : m.SenderId).Distinct().ToList(), cancellationToken);
        var grouped = messages
            .GroupBy(m => m.SenderId == currentMentor.Id ? m.RecipientId : m.SenderId)
            .OrderByDescending(g => g.Max(m => m.CreatedUtc))
            .Select(g =>
            {
                var latest = g.OrderByDescending(m => m.CreatedUtc).First();
                var unread = g.Count(m => m.RecipientId == currentMentor.Id && m.ReadUtc == null);
                var name = StudentNames.Of(names, g.Key);
                return new ConversationSummaryDto(
                    latest.Id,
                    g.Key,
                    name,
                    StudentNames.Initials(name),
                    mentor?.Track?.Name ?? "General",
                    latest.Text,
                    latest.CreatedUtc.ToString("HH:mm"),
                    unread);
            })
            .ToList();

        return grouped;
    }
}

/// <summary>Mentor views message thread with student.</summary>
public sealed class GetMonitorMessagesHandler(
    ICurrentMentor currentMentor,
    IMonitorDashboardRepository monitorRepo)
{
    public async Task<Result<IReadOnlyList<DirectMessageDto>>> HandleAsync(Guid studentId, CancellationToken cancellationToken)
    {
        var messages = await monitorRepo.GetMessagesBetweenAsync(currentMentor.Id, studentId, cancellationToken);
        return messages.Select(m => new DirectMessageDto(
            m.Id,
            m.SenderId,
            m.RecipientId,
            m.SenderId == currentMentor.Id ? "mentor" : "student",
            m.Text,
            m.CreatedUtc,
            m.CreatedUtc.ToString("HH:mm"))).ToList();
    }
}

/// <summary>Mentor sends a message to a student: any student, in their squads or not (26 Oct 2026).</summary>
public sealed class SendMonitorMessageHandler(
    ICurrentMentor currentMentor,
    IMonitorDashboardRepository monitorRepo,
    IUnitOfWork unitOfWork,
    TimeProvider clock,
    DirectMessageDelivery delivery)
{
    public async Task<Result<DirectMessageDto>> HandleAsync(Guid studentId, SendMessageRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Text))
            return new Error("EMPTY_MESSAGE", "Message text cannot be empty.", ErrorType.Validation);
        if (!(await monitorRepo.GetStudentNamesAsync([studentId], cancellationToken)).ContainsKey(studentId))
            return MentorshipErrors.StudentNotFound;

        var now = clock.GetUtcNow().UtcDateTime;
        var msg = new DirectMessage(currentMentor.Id, studentId, "Mentor", request.Text.Trim(), now);
        monitorRepo.AddDirectMessage(msg);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var mentor = await monitorRepo.GetMentorTrackedAsync(currentMentor.Id, cancellationToken);
        await delivery.DeliverAsync(msg, "mentor", mentor?.FullName, "/learner/mentorship?chat=1", cancellationToken);
        return new DirectMessageDto(msg.Id, msg.SenderId, msg.RecipientId, "mentor", msg.Text, msg.CreatedUtc, msg.CreatedUtc.ToString("HH:mm"));
    }
}

/// <summary>
/// Pushes a new private message live to both people and tells the recipient with a notification, at most once every
/// 30 minutes per sender so a busy conversation does not flood them.
/// </summary>
public sealed class DirectMessageDelivery(
    Platform.NotificationService notifications,
    Platform.INotificationRepository notificationRows,
    Interns.ILiveUpdates? live = null)
{
    public async Task DeliverAsync(DirectMessage message, string senderRole, string? senderName, string link, CancellationToken cancellationToken)
    {
        if (live is not null)
            await live.DirectMessageAsync(
                new Interns.DirectMessageEvent(message.Id, message.SenderId, message.RecipientId, senderRole, message.Text, message.CreatedUtc), cancellationToken);

        var name = string.IsNullOrWhiteSpace(senderName) ? (senderRole == "mentor" ? "Your mentor" : "A student") : senderName;
        var last = await notificationRows.GetLatestAsync(message.RecipientId, NotificationType.DirectMessage, cancellationToken);
        if (last is not null && last.Link == link && message.CreatedUtc - last.CreatedUtc < TimeSpan.FromMinutes(30)) return;
        await notifications.SendAsync(message.RecipientId, NotificationType.DirectMessage, link, name,
            $"رسالة جديدة من {name}.", $"New message from {name}.", cancellationToken);
    }
}

/// <summary>Mentor marks messages from student as read.</summary>
public sealed class MarkMonitorMessagesReadHandler(
    ICurrentMentor currentMentor,
    IMonitorDashboardRepository monitorRepo,
    TimeProvider clock)
{
    public async Task HandleAsync(Guid studentId, CancellationToken cancellationToken) =>
        await monitorRepo.MarkMessagesReadAsync(currentMentor.Id, studentId, clock.GetUtcNow().UtcDateTime, cancellationToken);
}

/// <summary>Student gets conversation summaries with mentors.</summary>
public sealed class GetStudentConversationsHandler(
    ICurrentStudent currentStudent,
    IMonitorDashboardRepository monitorRepo)
{
    public async Task<Result<IReadOnlyList<ConversationSummaryDto>>> HandleAsync(CancellationToken cancellationToken)
    {
        var messages = await monitorRepo.GetConversationsForUserAsync(currentStudent.Id, cancellationToken);
        var grouped = messages
            .GroupBy(m => m.SenderId == currentStudent.Id ? m.RecipientId : m.SenderId)
            .Select(g =>
            {
                var latest = g.OrderByDescending(m => m.CreatedUtc).First();
                var unread = g.Count(m => m.RecipientId == currentStudent.Id && m.ReadUtc == null);
                return new ConversationSummaryDto(
                    latest.Id,
                    g.Key,
                    "Mentor",
                    "ME",
                    "Mentorship",
                    latest.Text,
                    latest.CreatedUtc.ToString("HH:mm"),
                    unread);
            })
            .ToList();

        return grouped;
    }
}

/// <summary>Student views message thread with mentor.</summary>
public sealed class GetStudentMessagesHandler(
    ICurrentStudent currentStudent,
    IMonitorDashboardRepository monitorRepo)
{
    public async Task<Result<IReadOnlyList<DirectMessageDto>>> HandleAsync(Guid mentorId, CancellationToken cancellationToken)
    {
        var messages = await monitorRepo.GetMessagesBetweenAsync(currentStudent.Id, mentorId, cancellationToken);
        return messages.Select(m => new DirectMessageDto(
            m.Id,
            m.SenderId,
            m.RecipientId,
            m.SenderId == currentStudent.Id ? "student" : "mentor",
            m.Text,
            m.CreatedUtc,
            m.CreatedUtc.ToString("HH:mm"))).ToList();
    }
}

/// <summary>Student sends a message to their mentor: only a current mentor they chose (26 Oct 2026).</summary>
public sealed class SendStudentMessageHandler(
    ICurrentStudent currentStudent,
    IMonitorDashboardRepository monitorRepo,
    IMentorshipRepository mentorship,
    IUnitOfWork unitOfWork,
    TimeProvider clock,
    DirectMessageDelivery delivery,
    Teachers.TeacherNotifier teacherNotifier)
{
    public async Task<Result<DirectMessageDto>> HandleAsync(Guid mentorId, SendMessageRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Text))
            return new Error("EMPTY_MESSAGE", "Message text cannot be empty.", ErrorType.Validation);
        // The student's mentor, or a school teacher of their class (teacher design, 26 Oct 2026).
        var teacher = await teacherNotifier.TeachesAsync(mentorId, currentStudent.Id, cancellationToken);
        if (!teacher && !(await MyMentor.CurrentIdsAsync(mentorship, currentStudent.Id, cancellationToken)).Contains(mentorId))
            return MentorshipErrors.NotYourMentor;

        var now = clock.GetUtcNow().UtcDateTime;
        var msg = new DirectMessage(currentStudent.Id, mentorId, "Student", request.Text.Trim(), now);
        monitorRepo.AddDirectMessage(msg);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        var name = (await monitorRepo.GetStudentNamesAsync([currentStudent.Id], cancellationToken)).GetValueOrDefault(currentStudent.Id);
        if (teacher) await teacherNotifier.MessageAsync(mentorId, currentStudent.Id, name ?? "", cancellationToken);
        else await delivery.DeliverAsync(msg, "student", name, $"/mentor/students/{currentStudent.Id}?chat=1", cancellationToken);
        return new DirectMessageDto(msg.Id, msg.SenderId, msg.RecipientId, "student", msg.Text, msg.CreatedUtc, msg.CreatedUtc.ToString("HH:mm"));
    }
}

/// <summary>Student marks messages from mentor as read.</summary>
public sealed class MarkStudentMessagesReadHandler(
    ICurrentStudent currentStudent,
    IMonitorDashboardRepository monitorRepo,
    TimeProvider clock)
{
    public async Task HandleAsync(Guid mentorId, CancellationToken cancellationToken) =>
        await monitorRepo.MarkMessagesReadAsync(currentStudent.Id, mentorId, clock.GetUtcNow().UtcDateTime, cancellationToken);
}

/// <summary>Mentor gets weekly availability slots and booking window.</summary>
public sealed class GetMonitorAvailabilityHandler(
    ICurrentMentor currentMentor,
    IMonitorDashboardRepository monitorRepo,
    TimeProvider clock)
{
    private static readonly (string Key, string Label, string Short, DayOfWeek Day)[] WeekDays =
    [
        ("mon", "Monday", "Mon", DayOfWeek.Monday),
        ("tue", "Tuesday", "Tue", DayOfWeek.Tuesday),
        ("wed", "Wednesday", "Wed", DayOfWeek.Wednesday),
        ("thu", "Thursday", "Thu", DayOfWeek.Thursday),
        ("fri", "Friday", "Fri", DayOfWeek.Friday),
        ("sat", "Saturday", "Sat", DayOfWeek.Saturday),
        ("sun", "Sunday", "Sun", DayOfWeek.Sunday),
    ];

    public async Task<Result<MentorAvailabilityDto>> HandleAsync(CancellationToken cancellationToken)
    {
        var mentor = await monitorRepo.GetMentorTrackedAsync(currentMentor.Id, cancellationToken);
        if (mentor is null) return MentorshipErrors.MentorNotFound;

        var slots = await monitorRepo.GetMentorSlotsAsync(currentMentor.Id, cancellationToken);
        var nowUtc = clock.GetUtcNow().UtcDateTime;
        var upcoming = await monitorRepo.GetUpcomingSessionsAsync(currentMentor.Id, nowUtc, nowUtc.AddDays(7), cancellationToken);

        var days = WeekDays.Select(d =>
        {
            var daySlots = slots.Where(s => s.DayOfWeek == d.Day).OrderBy(s => s.StartTime).Select(s =>
            {
                var isBooked = upcoming.Any(u => u.StartsUtc.DayOfWeek == d.Day);
                return new SlotItemDto(s.StartTime, isBooked);
            }).ToList();

            return new AvailabilityDayDto(d.Key, d.Label, d.Short, daySlots);
        }).ToList();

        return new MentorAvailabilityDto(MentorSession.DurationMinutes, mentor.BookingWindowWeeks, days);
    }
}

/// <summary>Mentor saves weekly availability slots and booking window.</summary>
public sealed class UpdateMonitorAvailabilityHandler(
    ICurrentMentor currentMentor,
    IMonitorDashboardRepository monitorRepo,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<MentorAvailabilityDto>> HandleAsync(UpdateAvailabilityRequest request, CancellationToken cancellationToken)
    {
        var mentor = await monitorRepo.GetMentorTrackedAsync(currentMentor.Id, cancellationToken);
        if (mentor is null) return MentorshipErrors.MentorNotFound;

        mentor.BookingWindowWeeks = request.BookingWindowWeeks is 1 or 2 or 4 ? request.BookingWindowWeeks : 2;

        var newSlots = request.Slots.Select(s => new MentorSlot(mentor.Id, s.DayOfWeek, s.StartTime)).ToList();
        await monitorRepo.SetMentorSlotsAsync(mentor.Id, newSlots, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var days = new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday }
            .Select(d => new AvailabilityDayDto(d.ToString().ToLowerInvariant()[..3], d.ToString(), d.ToString()[..3],
                newSlots.Where(s => s.DayOfWeek == d).OrderBy(s => s.StartTime).Select(s => new SlotItemDto(s.StartTime, false)).ToList()))
            .ToList();

        return new MentorAvailabilityDto(MentorSession.DurationMinutes, mentor.BookingWindowWeeks, days);
    }
}

/// <summary>Student names for the mentor's screens.</summary>
internal static class StudentNames
{
    public static string Of(IReadOnlyDictionary<Guid, string> names, Guid studentId) =>
        names.TryGetValue(studentId, out var name) && !string.IsNullOrWhiteSpace(name) ? name : "Student";

    /// <summary>Up to two letters: the first letter of the first two words ("Sara Hassan" → "SH").</summary>
    public static string Initials(string name) =>
        string.Concat(name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(w => char.ToUpperInvariant(w[0])));
}

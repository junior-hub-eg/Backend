using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Mentorship;

namespace JuniorHub.Application.MentorArea;

/*
 * The mentor area, phase 2 (design M5–M9, 26 Oct 2026): My students and the student page, the calendar with
 * availability and time off, the mentor's announcements, reports and the profile and settings page.
 */

public interface IMentorAreaRepository2
{
    /// <summary>The mentor's current mentees with their track, sessions and last activity.</summary>
    Task<IReadOnlyList<MenteeRowDto>> GetMenteeRowsAsync(Guid mentorId, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>Whether the student is in one of the mentor's squads (now or before) or is their mentee.</summary>
    Task<bool> IsMyStudentAsync(Guid mentorId, Guid studentId, CancellationToken cancellationToken);

    Task<StudentProfileSnapshot?> GetStudentAsync(Guid studentId, CancellationToken cancellationToken);
    Task<IReadOnlyList<TrackModuleProgressDto>> GetTrackProgressAsync(Guid studentId, Guid trackId, CancellationToken cancellationToken);
    Task<IReadOnlyList<StudentSquadHistoryDto>> GetSquadHistoryAsync(Guid studentId, CancellationToken cancellationToken);
    Task<IReadOnlyList<StudentReviewHistoryDto>> GetStudentReviewHistoryAsync(Guid studentId, CancellationToken cancellationToken);
    Task<IReadOnlyList<MentorStudentNote>> GetNotesAsync(Guid mentorId, Guid studentId, CancellationToken cancellationToken);
    Task<IReadOnlyList<StudentSessionDto>> GetSessionsWithAsync(Guid mentorId, Guid studentId, DateTime nowUtc, CancellationToken cancellationToken);

    Task<MentorSession?> GetSessionAsync(Guid sessionId, CancellationToken cancellationToken);
    /// <summary>Every student's booking of a group session (the mentor's group sessions at that time), tracked.</summary>
    Task<IReadOnlyList<MentorSession>> GetGroupSessionsAsync(Guid mentorId, DateTime startsUtc, CancellationToken cancellationToken);
    Task<IReadOnlyList<MentorSlot>> GetSlotsAsync(Guid mentorId, CancellationToken cancellationToken);
    Task<IReadOnlyList<MentorTimeOff>> GetTimeOffAsync(Guid mentorId, CancellationToken cancellationToken);
    Task<MentorTimeOff?> FindTimeOffAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<CalendarSessionDto>> GetCalendarSessionsAsync(Guid mentorId, DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken);

    Task<MentorAnnouncement?> FindAnnouncementAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<MentorAnnouncement>> GetAnnouncementsAsync(Guid mentorId, CancellationToken cancellationToken);
    Task<IReadOnlyList<MentorAnnouncement>> GetDueAnnouncementsAsync(DateTime nowUtc, CancellationToken cancellationToken);
    /// <summary>Recipients and how many read the notification, per announcement.</summary>
    Task<IReadOnlyDictionary<Guid, (int Recipients, int Read)>> GetReadCountsAsync(IReadOnlyCollection<Guid> announcementIds, CancellationToken cancellationToken);
    Task<IReadOnlyList<Guid>> GetMenteeIdsAsync(Guid mentorId, CancellationToken cancellationToken);
    Task<IReadOnlyDictionary<Guid, string>> GetSquadNamesAsync(IReadOnlyCollection<Guid> squadIds, CancellationToken cancellationToken);

    Task<int> CountExportsAsync(Guid mentorId, Guid? squadId, Guid? studentId, CancellationToken cancellationToken);

    Task<MentorNotificationSettings?> GetNotificationSettingsAsync(Guid mentorId, CancellationToken cancellationToken);
    Task<Mentor?> FindMentorAsync(Guid mentorId, CancellationToken cancellationToken);
    Task<DateTime?> GetPasswordChangedAsync(Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<PendingTrackRequestDto>> GetTrackRequestsAsync(Guid mentorId, CancellationToken cancellationToken);
}

/// <summary>Which notification types an email setting covers; null when the type has no setting.</summary>
public static class MentorEmailCategories
{
    public static Func<MentorNotificationSettings, bool>? For(NotificationType type) => type switch
    {
        NotificationType.StudentAssigned or NotificationType.MentorAssigned => s => s.NewSquad,
        NotificationType.ProjectSubmitted or NotificationType.ProjectReviewDue => s => s.Submission,
        NotificationType.SquadMarkedLate => s => s.Warning,
        NotificationType.SquadChatMessage or NotificationType.DirectMessage => s => s.ChatMessage,
        NotificationType.MentorReportAnswered or NotificationType.SprintDateChangeApproved or NotificationType.SprintDateChangeRejected => s => s.AdminReply,
        _ => null,
    };
}

// ---------- My students (M5) ----------

/// <param name="LastReview">The overall score of the student's latest submitted review by this mentor.</param>
/// <param name="Warning">Inactive or Overdue, from the squad's rules.</param>
public sealed record SquadStudentRowDto(
    Guid StudentId, string FullName, string? PhotoUrl, Guid SquadId, string SquadName, string Role, string Level, int TasksDone,
    DateTime? LastActiveUtc, decimal? LastReview, string? Warning, int IdleDays, int OverdueTasks);

public sealed record MenteeRowDto(
    Guid StudentId, string FullName, string? PhotoUrl, string TrackCode, string TrackName, string Level, int SessionsDone, DateTime? NextSessionUtc,
    DateTime? LastActiveUtc);

public sealed record MyStudentsDto(IReadOnlyList<SquadStudentRowDto> SquadStudents, IReadOnlyList<MenteeRowDto> Mentees);

public sealed record StudentProfileSnapshot(
    Guid Id, string FullName, string? PhotoUrl, int TotalXp, Guid? ActiveTrackId, string? TrackCode, string? TrackName, TrackLevel? Level, DateTime? LastSeenUtc);

public sealed record TrackModuleProgressDto(string Title, int Lessons, int Done, int Percent);

/// <param name="Status">Current or Completed (the member left when the project was approved).</param>
public sealed record StudentSquadHistoryDto(Guid SquadId, string SquadName, string ProjectTitle, string Role, DateTime JoinedUtc, DateTime? LeftUtc, string Status, Guid? MonitorId);

public sealed record StudentReviewHistoryDto(
    Guid SquadId, string SquadName, int Round, Guid MentorId, decimal? Overall, string? Strengths, string? ToImprove, bool Shared, DateTime? SubmittedUtc,
    DateTime UpdatedUtc);

/// <param name="Status">Upcoming, Completed, NoShow or Cancelled.</param>
public sealed record StudentSessionDto(Guid Id, string Type, DateTime StartsUtc, int DurationMinutes, string Status, string? Topic);

public sealed record StudentNoteDto(Guid Id, string Text, bool Shared, DateTime CreatedUtc);

/// <param name="CurrentSquad">The squad the student is in now, when it is one of the mentor's.</param>
public sealed record StudentPageDto(
    Guid Id, string FullName, string? PhotoUrl, int TotalXp, string? TrackCode, string? TrackName, string? Level, bool IsMentee,
    CurrentSquadDto? CurrentSquad, IReadOnlyList<TrackModuleProgressDto> TrackProgress, IReadOnlyList<StudentReviewHistoryDto> Reviews,
    IReadOnlyList<StudentSquadHistoryDto> Squads, IReadOnlyList<StudentNoteDto> Notes, IReadOnlyList<StudentSessionDto> Sessions, DateTime? LastActiveUtc);

public sealed record CurrentSquadDto(
    Guid SquadId, string SquadName, string ProjectTitle, string Role, int TasksDone, int Points, bool Submitted, DateTime? LastActiveUtc, string? Warning);

public sealed record AddStudentNoteRequest(string? Text, bool? Share);

// ---------- Calendar (M6) ----------

/// <param name="Kind">SprintStarts, SprintEnds or ReviewDue.</param>
public sealed record CalendarMarkDto(string Kind, DateTime AtUtc, Guid SquadId, string SquadName, string? SprintName);

/// <param name="Students">The booked students; a group session has several.</param>
/// <param name="Overlaps">Another session of the mentor starts before this one ends.</param>
public sealed record CalendarSessionDto(
    Guid Id, string Type, DateTime StartsUtc, int DurationMinutes, string? Topic, IReadOnlyList<CalendarStudentDto> Students, string? SquadName, Guid? SquadId,
    bool Overlaps);

public sealed record CalendarStudentDto(Guid Id, string FullName, string? PhotoUrl);

public sealed record TimeOffDto(Guid Id, DateOnly StartDate, DateOnly EndDate, string? Reason);

public sealed record CalendarDto(IReadOnlyList<CalendarMarkDto> Marks, IReadOnlyList<CalendarSessionDto> Sessions, IReadOnlyList<TimeOffDto> TimeOff);

public sealed record MoveSessionRequest(DateTime? StartsUtc);

public sealed record AddTimeOffRequest(DateOnly? StartDate, DateOnly? EndDate, string? Reason);

// ---------- Announcements (M7) ----------

public sealed record AnnouncementAudienceDto(Guid SquadId, string SquadName, int Students);

/// <param name="Status">Draft, Scheduled or Sent.</param>
/// <param name="ReadPercent">Of the recipients, how many opened the notification (sent ones).</param>
public sealed record MentorAnnouncementDto(
    Guid Id, string Title, string Body, string? Link, string Language, IReadOnlyList<Guid> SquadIds, IReadOnlyList<string> SquadNames, bool IncludeMentees,
    string Status, DateTime? SendAtUtc, DateTime? SentUtc, int Recipients, int? ReadPercent, DateTime UpdatedUtc);

public sealed record MentorAnnouncementsPageDto(IReadOnlyList<AnnouncementAudienceDto> Squads, int Mentees, IReadOnlyList<MentorAnnouncementDto> Announcements);

/// <param name="Mode">Now, Schedule or Draft.</param>
public sealed record SaveMentorAnnouncementRequest(
    Guid? Id, string? Title, string? Body, string? Link, string? Language, IReadOnlyList<Guid>? SquadIds, bool? IncludeMentees, string? Mode, DateTime? SendAtUtc);

// ---------- Reports (M8) ----------

public sealed record ReportSprintDto(string Name, DateOnly StartDate, DateOnly EndDate, int Percent);

public sealed record MemberWorkloadDto(Guid StudentId, string FullName, string? PhotoUrl, int Tasks, int Points);

public sealed record DelayRowDto(string? SprintName, string Reason, string? Note, DateTime CreatedUtc);

/// <param name="State">The squad's state (Working, WaitingForReview, ...).</param>
public sealed record ReviewResultDto(string State, int? FirstRound, string? FirstDecision, decimal? FirstAverage, int StudentReviewsDone, int Students, int Exports);

public sealed record SquadReportDto(
    Guid SquadId, string SquadName, decimal Progress, int TasksDone, int TasksTotal, int PointsDone, int PointsTotal, int Delays,
    IReadOnlyList<ReportSprintDto> Sprints, IReadOnlyList<MemberWorkloadDto> Members, IReadOnlyList<DelayRowDto> DelayRows, ReviewResultDto Review);

public sealed record StudentSprintDto(string SquadName, string SprintName, int Tasks, int Points);

public sealed record StudentReportDto(
    Guid StudentId, string FullName, string? PhotoUrl, int TasksDone, int Points, decimal? AverageScore, int Sessions, int Delays,
    IReadOnlyList<StudentSprintDto> Sprints, IReadOnlyList<StudentReviewHistoryDto> Reviews, int Exports);

public sealed record RecordExportRequest(Guid? SquadId, Guid? StudentId, string? Language);

// ---------- Profile & settings (M9) ----------

public sealed record MentorStatsDto(int SquadsCompleted, double? AverageReviewDays, decimal? AverageStudentScore);

public sealed record MentorCapacityDto(int MaxStudents, int MaxSquads, int SquadsNow, int StudentsNow);

public sealed record NotificationSettingsDto(bool NewSquad, bool Submission, bool Warning, bool ChatMessage, bool AdminReply);

public sealed record PendingTrackRequestDto(Guid Id, string TrackCode, string TrackName, string Status, DateTime CreatedUtc);

public sealed record MentorSettingsDto(
    MentorStatsDto Stats, MentorCapacityDto Capacity, NotificationSettingsDto Notifications, DateTime? PasswordChangedUtc,
    IReadOnlyList<PendingTrackRequestDto> TrackRequests);

public sealed record SetCapacityRequest(int? MaxStudents, int? MaxSquads);

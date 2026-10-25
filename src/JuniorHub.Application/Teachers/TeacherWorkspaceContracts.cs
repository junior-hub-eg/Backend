using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Teaching;

namespace JuniorHub.Application.Teachers;

/// <summary>
/// Data of the teacher pages added with the teacher design of 26 Oct 2026: class channels, the calendar, settings and
/// what the teacher sends students (reminders, hints, notes to parents, certificates).
/// </summary>
public interface ITeacherWorkspaceRepository
{
    /// <summary>The newest messages of these classes' channels, newest first.</summary>
    Task<IReadOnlyList<ClassChannelMessage>> GetChannelMessagesAsync(IReadOnlyCollection<Guid> classIds, int take, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, string>> GetUserNamesAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken);

    /// <summary>The teacher's events overlapping [fromUtc, toUtc).</summary>
    Task<IReadOnlyList<TeacherEvent>> GetEventsAsync(Guid teacherId, DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken);

    /// <summary>Events of these classes, or 1-on-1s with the student, overlapping [fromUtc, toUtc).</summary>
    Task<IReadOnlyList<TeacherEvent>> GetStudentEventsAsync(
        IReadOnlyCollection<Guid> classIds, Guid studentId, DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken);

    Task<TeacherEvent?> FindEventAsync(Guid eventId, CancellationToken cancellationToken);
    Task<TeacherSettings?> FindSettingsAsync(Guid teacherId, CancellationToken cancellationToken);
    Task<bool> SlugTakenAsync(string slug, Guid teacherId, CancellationToken cancellationToken);
    Task<TeacherSettings?> FindSettingsBySlugAsync(string slug, CancellationToken cancellationToken);
    Task<IReadOnlyList<StudentNudge>> GetNudgesAsync(Guid teacherId, DateTime sinceUtc, CancellationToken cancellationToken);

    /// <summary>The first parent or guardian of each student, by student id.</summary>
    Task<IReadOnlyDictionary<Guid, string>> GetParentNamesAsync(IReadOnlyCollection<Guid> studentIds, CancellationToken cancellationToken);

    Task<IReadOnlyList<GrammarProgress>> GetGrammarProgressAsync(IReadOnlyCollection<Guid> studentIds, CancellationToken cancellationToken);

    /// <summary>The approved teachers of a school who teach this grade.</summary>
    Task<IReadOnlyList<Guid>> GetTeacherIdsAsync(Guid schoolId, int grade, CancellationToken cancellationToken);
    Task<bool> IsTeacherAsync(Guid userId, CancellationToken cancellationToken);

    void Add(object entity);
    void Remove(object entity);
}

// ---------- Messages ----------

public sealed record TeacherMessagesStatsDto(int UnreadDirect, int OpenQuestions, int EventsToday, DateTime? NextEventUtc, string? NextEventTitle, int? AverageReplyMinutes);

public sealed record ChannelSummaryDto(Guid ClassId, string Name, int Grade, int Students, string? LastText, string? LastSender, DateTime? LastUtc, int Messages);

/// <param name="LastUtc">Null when there are no messages yet: the teacher can start one.</param>
public sealed record DirectSummaryDto(
    Guid StudentId, string FullName, string? PhotoUrl, Gender? Gender, Guid ClassId, string ClassName, decimal? Mastery,
    ClassStudentStatus Status, string? LastText, DateTime? LastUtc, int Unread);

public sealed record TeacherMessagesDto(TeacherMessagesStatsDto Stats, IReadOnlyList<ChannelSummaryDto> Channels, IReadOnlyList<DirectSummaryDto> Direct);

public sealed record ThreadMessageDto(Guid Id, Guid SenderId, string SenderName, string SenderRole, bool Mine, string Text, DateTime CreatedUtc, bool Broadcast);

/// <param name="Score">Out of <paramref name="MaxPoints"/>; null until graded.</param>
public sealed record TeacherDeliverableDto(Guid AssignmentId, string Title, AssignmentStatus Status, decimal? Score, int MaxPoints, DateTime DueUtc);

public sealed record CompetencyDto(string Title, decimal Percent);

public sealed record StudentThreadDto(
    Guid StudentId, string FullName, string? PhotoUrl, Gender? Gender, Guid ClassId, string ClassName, string Email,
    decimal? Mastery, ClassStudentStatus Status, decimal Attendance, IReadOnlyList<CompetencyDto> Competencies,
    IReadOnlyList<TeacherDeliverableDto> Deliverables, IReadOnlyList<ThreadMessageDto> Messages);

public sealed record ChannelThreadDto(Guid ClassId, string Name, int Students, IReadOnlyList<ThreadMessageDto> Messages);

public sealed record PostMessageRequest(string? Text);

/// <param name="ClassId">One class; null sends to every class of the teacher.</param>
public sealed record BroadcastRequest(Guid? ClassId, string? Text);

public sealed record BroadcastResultDto(int Classes, int Students);

// ---------- Calendar ----------

/// <param name="Source">"Event" (editable), "Due" (an assignment's due date) or "Plan" (a lesson of the weekly plan).</param>
public sealed record CalendarItemDto(
    Guid Id, string Source, string Kind, string Title, string? Notes, string? Location, Guid? ClassId, string? ClassName,
    Guid? StudentId, string? StudentName, DateTime StartUtc, DateTime EndUtc);

/// <param name="Hours">Scheduled hours of the kind in the range.</param>
public sealed record CalendarChannelDto(string Kind, int Count, decimal Hours);

public sealed record TeacherCalendarDto(DateOnly From, DateOnly To, IReadOnlyList<CalendarItemDto> Items, IReadOnlyList<CalendarChannelDto> Channels, string BookingSlug);

public sealed record SaveEventRequest(
    string? Kind, string? Title, string? Notes, string? Location, Guid? ClassId, Guid? StudentId, DateTime? StartUtc, DateTime? EndUtc);

// ---------- Progress ----------

public sealed record ProgressColumnDto(string Key, string Title);

public sealed record ProgressRowDto(
    Guid StudentId, string FullName, string? PhotoUrl, Gender? Gender, Guid ClassId, string ClassName,
    IReadOnlyList<decimal?> Scores, decimal? Mastery, ClassStudentStatus Status, int TimeSpentMinutes);

public sealed record ProgressStatsDto(decimal? Mastery, int Ready, int Total, int NeedsFocus, decimal WeeklyHoursPerStudent);

/// <param name="Weak">Columns under 70%, weakest first, for the action plan.</param>
public sealed record SpotlightDto(
    Guid StudentId, string FullName, string? PhotoUrl, Gender? Gender, string ClassName, decimal? Mastery,
    IReadOnlyList<CompetencyDto> Strong, IReadOnlyList<CompetencyDto> Weak, int TimeSpentMinutes);

/// <param name="Basis">"Grammar" (grammar topics, for Arabic teachers) or "Subjects" (graded assignments per subject).</param>
public sealed record TeacherProgressDto(
    string Basis, IReadOnlyList<ProgressColumnDto> Columns, IReadOnlyList<ProgressRowDto> Rows, ProgressStatsDto Stats,
    IReadOnlyList<CompetencyDto> SkillGaps, SpotlightDto? Top, SpotlightDto? NeedsHelp);

// ---------- Nudges ----------

/// <param name="Kind">Reminder, Hint, Parent or Certificate.</param>
public sealed record NudgeRequest(string? Kind, Guid? AssignmentId, string? Text);

/// <param name="Parent">The parent's name when Kind is Parent and the student has one on file.</param>
public sealed record NudgeResultDto(Guid Id, string Kind, string StudentName, string? Parent, DateTime CreatedUtc);

// ---------- Settings ----------

public sealed record TeacherSettingsDto(
    string FullName, string Email, string School, IReadOnlyList<SchoolSubject> Subjects, IReadOnlyList<int> Grades,
    string BookingSlug, string? OfficeLocation, bool NotifyMessages, bool NotifySubmissions, bool NotifyQuestions, bool WeeklyDigest);

public sealed record UpdateTeacherSettingsRequest(
    string? BookingSlug, string? OfficeLocation, bool? NotifyMessages, bool? NotifySubmissions, bool? NotifyQuestions, bool? WeeklyDigest);

// ---------- Student side ----------

public sealed record StudentCalendarItemDto(Guid Id, string Kind, string Title, string? Notes, string? Location, string ClassName, DateTime StartUtc, DateTime EndUtc);

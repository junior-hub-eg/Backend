using JuniorHub.Domain.Enums;

namespace JuniorHub.Application.Teachers;

// ---------- Classes ----------

public enum JoinedVia
{
    /// <summary>In the class from their school record (school, grade, class name).</summary>
    School,

    /// <summary>Joined with the class code.</summary>
    Code,
}

/// <summary>NeedsAssistance under 60, OnTrack from 60, TopQuartile from 85 (average score, or attendance before any grade).</summary>
public enum ClassStudentStatus
{
    TopQuartile,
    OnTrack,
    NeedsAssistance,
}

/// <param name="ActiveRate">Students active in the last 7 days, 0 to 100.</param>
/// <param name="AverageScore">Average graded score in the class's assignments, 0 to 100; null before any grade.</param>
/// <param name="CurrentPlan">This week's planned lesson, if any.</param>
public sealed record TeacherClassDto(
    Guid Id,
    int Grade,
    string Name,
    int Students,
    decimal ActiveRate,
    decimal? AverageScore,
    string JoinCode,
    bool AutoAccept,
    int PendingRequests,
    int OpenAssignments,
    string? CurrentPlan);

/// <param name="Attendance">Days with activity out of the last 14, 0 to 100.</param>
/// <param name="Mastery">Average graded score in this class's assignments, 0 to 100; null before any grade.</param>
public sealed record ClassStudentDto(
    Guid Id,
    string FullName,
    string Email,
    string? PhotoUrl,
    Gender? Gender,
    JoinedVia JoinedVia,
    decimal Attendance,
    decimal? Mastery,
    ClassStudentStatus Status,
    DateTime? LastActiveUtc);

public sealed record JoinRequestDto(Guid StudentId, string FullName, string? PhotoUrl, Gender? Gender, DateTime RequestedUtc);

public sealed record PlanItemDto(Guid Id, Guid ClassId, SchoolSubject Subject, DateOnly WeekStart, string Title, string? Notes);

public sealed record TeacherClassDetailDto(
    Guid Id,
    int Grade,
    string Name,
    string JoinCode,
    bool AutoAccept,
    IReadOnlyList<SchoolSubject> Subjects,
    IReadOnlyList<ClassStudentDto> Students,
    IReadOnlyList<JoinRequestDto> Requests,
    IReadOnlyList<PlanItemDto> Plan,
    IReadOnlyList<AssignmentDto> Assignments);

public sealed record UpdateClassRequest(bool? AutoAccept);

/// <param name="Grade">One of the teacher's grades; the first when null.</param>
/// <param name="Name">For example "9E": up to 10 letters, digits, spaces or dashes; unique in the grade at the school.</param>
public sealed record AddClassRequest(int? Grade, string? Name, bool? AutoAccept);

/// <summary>A student account's email, to add them to the class at once.</summary>
public sealed record AddClassStudentRequest(string? Email);

/// <summary>Who gets the class's invite link by email.</summary>
public sealed record SendClassInviteRequest(string? Email);

/// <param name="Link">The link the student opens to join (the website's /join/{code}).</param>
/// <param name="HasAccount">The email belongs to a student account: they also got a notification.</param>
public sealed record ClassInviteSentDto(string Link, string Email, bool HasAccount);

public sealed record AddPlanItemRequest(DateOnly? WeekStart, SchoolSubject? Subject, string? Title, string? Notes);

// ---------- Assignments ----------

/// <param name="Enrolled">Students in the class.</param>
/// <param name="AveragePercent">Average graded score, 0 to 100; null before any grade.</param>
public sealed record AssignmentDto(
    Guid Id,
    Guid ClassId,
    string ClassName,
    SchoolSubject Subject,
    string Title,
    string? Instructions,
    DateTime OpenUtc,
    DateTime DueUtc,
    int MaxPoints,
    int Enrolled,
    int Submitted,
    int Graded,
    decimal? AveragePercent);

/// <summary>NotStarted before the due date, Missing after it; Late when submitted after the due date.</summary>
public enum AssignmentStatus
{
    NotStarted,
    Submitted,
    Late,
    Graded,
    Missing,
}

public sealed record AssignmentStudentDto(
    Guid StudentId,
    string FullName,
    string? PhotoUrl,
    Gender? Gender,
    AssignmentStatus Status,
    string? Answer,
    DateTime? SubmittedUtc,
    decimal? Score,
    string? Feedback);

public sealed record AssignmentDetailDto(
    Guid Id,
    Guid ClassId,
    string ClassName,
    SchoolSubject Subject,
    string Title,
    string? Instructions,
    DateTime OpenUtc,
    DateTime DueUtc,
    int MaxPoints,
    int Submitted,
    int Graded,
    decimal? AveragePercent,
    IReadOnlyList<AssignmentStudentDto> Students);

/// <param name="OpenUtc">When students see it; now when empty.</param>
public sealed record CreateAssignmentRequest(
    Guid? ClassId, SchoolSubject? Subject, string? Title, string? Instructions, DateTime? OpenUtc, DateTime? DueUtc, int? MaxPoints);

public sealed record UpdateAssignmentRequest(DateTime? DueUtc);

public sealed record GradeRequest(decimal? Score, string? Feedback);

/// <summary>An assignment as the student sees it.</summary>
public sealed record StudentAssignmentDto(
    Guid Id,
    Guid ClassId,
    string ClassName,
    SchoolSubject Subject,
    string Title,
    string? Instructions,
    DateTime OpenUtc,
    DateTime DueUtc,
    int MaxPoints,
    AssignmentStatus Status,
    string? Answer,
    DateTime? SubmittedUtc,
    decimal? Score,
    string? Feedback);

public sealed record SubmitAssignmentRequest(string? Answer);

// ---------- Student classes ----------

public sealed record StudentClassDto(Guid Id, int Grade, string Name, string SchoolName, ClassMembershipStatus Status);

public sealed record JoinClassRequest(string? Code);

// ---------- Questions ----------

public sealed record ClassQuestionDto(
    Guid Id, Guid ClassId, string ClassName, Guid StudentId, string StudentName, string Text, DateTime CreatedUtc, string? Answer, DateTime? AnsweredUtc);

public sealed record AskQuestionRequest(Guid? ClassId, string? Text);

public sealed record AnswerQuestionRequest(string? Answer);

// ---------- Dashboard ----------

public sealed record TeacherDashboardDto(
    TeacherSummaryDto Teacher,
    IReadOnlyList<DashboardClassDto> Classes,
    TeacherStatsDto Stats,
    IReadOnlyList<TeacherAlertDto> Alerts,
    IReadOnlyList<ClassQuestionDto> Questions,
    IReadOnlyList<ClassProgressDto> ClassProgress,
    IReadOnlyList<HardAssignmentDto> Hardest,
    IReadOnlyList<ScheduleItemDto> Schedule);

public sealed record TeacherSummaryDto(string FirstName, string FullName, IReadOnlyList<SchoolSubject> Subjects);

public sealed record DashboardClassDto(Guid Id, string Name, int Students);

/// <param name="WeeklyActive">Students active in the last 7 days.</param>
/// <param name="DueThisWeek">Assignments due in the next 7 days.</param>
/// <param name="AverageScore">Average graded score, 0 to 100; null before any grade.</param>
/// <param name="PlannedLessons">Lessons in the weekly plans.</param>
/// <param name="NeedsFocus">Students with a missed deadline, a low score or 7 days without activity.</param>
public sealed record TeacherStatsDto(
    int TotalEnrolled, int WeeklyActive, int DueThisWeek, decimal? AverageScore, int PlannedLessons, int NeedsFocus);

public enum TeacherAlertKind
{
    MissedDeadline,
    LowScore,
    Inactive,
    JoinRequest,
}

/// <param name="Detail">The assignment title, the score, or the last active date, depending on the kind.</param>
public sealed record TeacherAlertDto(
    TeacherAlertKind Kind, Guid StudentId, string FullName, string? PhotoUrl, Gender? Gender, Guid ClassId, string ClassName,
    string? Detail, DateTime? AtUtc, Guid? AssignmentId);

/// <param name="Percent">Submissions out of what was due so far; attendance when nothing is due yet. 0 to 100.</param>
public sealed record ClassProgressDto(
    Guid ClassId, int Grade, string Name, int Students, int OnTrack, decimal Percent, string? NextAssignment, DateTime? NextDueUtc, string? CurrentPlan);

public sealed record HardAssignmentDto(Guid AssignmentId, string Title, string ClassName, decimal AveragePercent, int Graded, int Submitted);

public enum ScheduleKind
{
    Due,
    Plan,
}

public sealed record ScheduleItemDto(DateTime DateUtc, ScheduleKind Kind, string Title, string ClassName, Guid ClassId);

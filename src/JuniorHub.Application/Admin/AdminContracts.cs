using JuniorHub.Domain.Enums;

namespace JuniorHub.Application.Admin;

// ---------- Dashboard ----------

/// <param name="ActiveStudents">Students with activity in the chosen period (7 days by default).</param>
/// <param name="ActiveStudentsLastWeek">Students with activity in the same number of days before that.</param>
/// <param name="ActiveStudentsChangePercent">Change against the period before; null when it had nobody.</param>
/// <param name="PendingReviews">Squad projects submitted and waiting for the monitor's review.</param>
/// <param name="AverageSquadSize">Current members per squad that has members.</param>
public sealed record AdminOverviewDto(
    int TotalStudents,
    int ActiveStudents,
    int ActiveStudentsLastWeek,
    decimal? ActiveStudentsChangePercent,
    int PendingReviews,
    int TotalSquads,
    int SquadsWithoutMonitor,
    decimal AverageSquadSize,
    IReadOnlyList<AdminActivityDayDto> Activity,
    AdminLevelsDto Levels,
    int PendingApprovals = 0);

/// <summary>One day of the chosen period, oldest first.</summary>
public sealed record AdminActivityDayDto(DateOnly Date, int LessonsPassed, int TasksDone);

/// <summary>Active student tracks by level.</summary>
public sealed record AdminLevelsDto(int Beginner, int Intermediate, int Advanced);

// ---------- Students ----------

/// <summary>Pending: the account is not activated or confirmed yet. Inactive: no activity or login for 30 days.</summary>
public enum AdminStudentStatus
{
    Active,
    Inactive,
    Pending,
}

public sealed record AdminPersonDto(Guid Id, string FullName, string? PhotoUrl);

/// <param name="TrackCode">The track in focus.</param>
/// <param name="Level">The student's level in their active track (from the AI interview); null without a track.</param>
/// <param name="JoinedUtc">When the account was created.</param>
public sealed record AdminStudentDto(
    Guid Id, string FullName, string? PhotoUrl, Gender? Gender, string? TrackCode, string? TrackName, string? SquadName, AdminStudentStatus Status, int TotalXp,
    string? Email = null, int? Grade = null, string? SchoolName = null, TrackLevel? Level = null, DateTime? JoinedUtc = null, Guid? SquadId = null);

public sealed record AdminStudentDetailDto(
    Guid Id,
    string FullName,
    string Email,
    string? PhotoUrl,
    Gender? Gender,
    string? SchoolName,
    int? Grade,
    string? ClassName,
    AdminStudentStatus Status,
    int TotalXp,
    int StreakDays,
    DateOnly? LastActiveDate,
    DateTime? LastLoginUtc,
    string? SquadName,
    IReadOnlyList<AdminStudentTrackDto> Tracks,
    Guid? SquadId = null,
    IReadOnlyList<AdminStudentActivityDto>? RecentActivity = null);

/// <summary>One of the student's last events (lesson passed, task done, squad joined...).</summary>
public sealed record AdminStudentActivityDto(ActivityType Type, string Text, DateTime CreatedUtc);

/// <summary>A track the student is learning now, with their mentor in it.</summary>
/// <param name="Progress">Lessons of the track the student passed, 0 to 100.</param>
public sealed record AdminStudentTrackDto(
    Guid TrackId, string TrackCode, string TrackName, TrackLevel Level, AdminPersonDto? Mentor, int LessonsDone = 0, int LessonsTotal = 0, decimal Progress = 0);

public sealed record ChangeStudentSquadRequest(string? SquadName);
public sealed record ChangeStudentMentorRequest(Guid? MentorId);

// ---------- Squads ----------

/// <summary>Waiting: seats still empty, so the project is not revealed yet.</summary>
public enum AdminSquadStatus
{
    Waiting,
    Active,
    InReview,
    Completed,
}

/// <param name="Progress">Done tasks of the active sprint, 0 to 100.</param>
/// <param name="Capacity">Seats of the project; the current members for squads formed before seats.</param>
/// <param name="ProjectId">The catalog project, or null for squads formed before the catalog (27 Oct 2026).</param>
public sealed record AdminSquadDto(
    Guid Id, string Name, string ProjectTitle, TrackLevel Level, AdminSquadStatus Status, AdminPersonDto? Monitor, decimal Progress, int Students, int Capacity,
    Guid? ProjectId = null, string? ProjectLogoUrl = null);
public sealed record AdminSquadDetailDto(
    AdminSquadDto Squad,
    AdminSquadSprintDto? Sprint,
    IReadOnlyList<AdminSquadStudentDto> Students);

public sealed record AdminSquadSprintDto(
    Guid Id,
    string Name,
    DateOnly StartDate,
    DateOnly EndDate,
    SprintStatus Status,
    int TasksDone,
    int TasksTotal,
    decimal Progress);

public sealed record AdminSquadStudentDto(
    Guid Id,
    string FullName,
    string Email,
    string? PhotoUrl,
    Gender? Gender,
    int? Grade,
    string? ClassName,
    int TotalXp,
    int StreakDays,
    DateOnly? LastActiveDate,
    DateTime? LastLoginUtc,
    string Role,
    DateTime JoinedUtc,
    DateTime? LeftUtc,
    int TasksDone,
    int TasksTotal,
    decimal Progress,
    IReadOnlyList<AdminStudentTrackDto> Tracks);
/// <param name="ProjectId">A catalog project (27 Oct 2026): its title, description, level and team replace the fields given.</param>
public sealed record CreateAdminSquadRequest(
    string? Name,
    string? ProjectTitle,
    string? ProjectDescription,
    TrackLevel Level,
    string? Seats,
    Guid? MonitorId,
    Guid? ProjectId = null);

/// <param name="ProjectId">A catalog project (27 Oct 2026): its title, description, level and team replace the fields given.</param>
public sealed record UpdateAdminSquadRequest(
    string? Name,
    string? ProjectTitle,
    string? ProjectDescription,
    TrackLevel Level,
    string? Seats,
    Guid? MonitorId,
    Guid? ProjectId = null);

public sealed record AddStudentToSquadRequest(
    Guid StudentId,
    SquadRole Role);

public sealed record AdminAvailableSquadStudentDto(
    Guid Id,
    string FullName,
    string Email,
    string? PhotoUrl,
    Gender? Gender,
    int? Grade,
    string? ClassName,
    int TotalXp,
    string? TrackCode,
    string? TrackName);

public sealed record SetSquadMonitorRequest(Guid? MentorId);

// ---------- Mentors ----------

public sealed record AdminMentorsPageDto(AdminMentorStatsDto Stats, IReadOnlyList<AdminMentorDto> Mentors);

/// <param name="UpcomingSessions">Booked sessions from now on, all mentors.</param>
public sealed record AdminMentorStatsDto(int TotalMentors, int ActiveMentors, int UpcomingSessions, decimal AverageRating);

/// <param name="Students">Students the mentor guides now.</param>
/// <param name="SquadNames">Squads the mentor monitors, not completed.</param>
public sealed record AdminMentorDto(
    Guid Id,
    string FullName,
    string Title,
    string PhotoUrl,
    string? Email,
    string TrackCode,
    string TrackName,
    int Students,
    int MonitoredSquads,
    IReadOnlyList<string> SquadNames,
    decimal Rating,
    int YearsOfExperience,
    bool IsActive);

/// <param name="PhotoUrl">One of the site's mentor pictures (/images/avatars/mentors/...); a default one when empty.</param>
public sealed record CreateMentorRequest(string? FullName, string? Email, string? Password, string? Title, string? TrackCode, string? PhotoUrl = null);
public sealed record AdminMentorStudentDto(
    Guid Id,
    string FullName,
    string Email,
    string? PhotoUrl,
    Gender? Gender,
    int? Grade,
    string? ClassName,
    int TotalXp,
    int StreakDays,
    DateOnly? LastActiveDate,
    DateTime? LastLoginUtc,
    DateTime AssignedUtc);

public sealed record AdminAvailableMentorStudentDto(
    Guid Id,
    string FullName,
    string Email,
    string? PhotoUrl,
    Gender? Gender,
    int? Grade,
    string? ClassName,
    int TotalXp,
    int StreakDays,
    DateOnly? LastActiveDate,
    DateTime? LastLoginUtc);

public sealed record AssignStudentToMentorRequest(Guid StudentId);

public sealed record UpdateMentorRequest(bool? IsActive);

// ---------- Tracks ----------

public sealed record AdminTracksPageDto(AdminTrackStatsDto Stats, IReadOnlyList<AdminTrackDto> Tracks);

/// <param name="AverageCompletion">Average of the track progress of the tracks that have students.</param>
/// <param name="TopTrack">The track with the most students; null when no one learns a track.</param>
public sealed record CreateAdminTrackRequest(
    string? Code,
    string? Name,
    string? ShortDescription,
    string? DiscoveryProfile,
    string? IconKey,
    int SortOrder,
    bool HasLessons);

public sealed record UpdateAdminTrackRequest(
    string? Name,
    string? ShortDescription,
    string? DiscoveryProfile,
    string? IconKey,
    int SortOrder,
    bool HasLessons);
public sealed record AdminTrackStatsDto(int TotalTracks, int ActiveSprints, decimal AverageCompletion, string? TopTrack);

/// <param name="Students">Students learning the track now.</param>
/// <param name="Squads">Squads with a current member in the track's role.</param>
/// <param name="Progress">Average share of the track's lessons its students have passed, 0 to 100.</param>
public sealed record AdminTrackDto(Guid Id, string Code, string Name, int Students, int Squads, decimal Progress);

// ---------- Admins ----------

/// <param name="IsOwner">The admin from the server settings, who adds the other admins.</param>
/// <param name="CustomRoleId">The admin's role in the Roles &amp; Permissions matrix; null = System Admin (full access).</param>
public sealed record AdminAccountDto(Guid Id, string FullName, string Email, bool IsOwner, DateTime CreatedUtc, DateTime? LastLoginUtc, Guid? CustomRoleId = null);

public sealed record CreateAdminRequest(string? FullName, string? Email, string? Password);

// ---------- Approvals (sign-ups of mentors and teachers, 23 Oct 2026) ----------

/// <summary>
/// A mentor (monitor) or teacher who signed up and confirmed the email, waiting for the admin. The mentor fields are set
/// for a mentor, the teacher fields for a teacher.
/// </summary>
public sealed record AdminApprovalDto(
    Guid Id,
    UserRole Role,
    string FullName,
    string Email,
    string? Phone,
    DateTime CreatedUtc,
    string? TrackCode,
    string? TrackName,
    string? Title,
    int? YearsOfExperience,
    Guid? SchoolId,
    string? SchoolName,
    IReadOnlyList<SchoolSubject> Subjects,
    IReadOnlyList<int> Grades);

/// <param name="Reason">Optional; sent to the person by email.</param>
public sealed record RejectSignupRequest(string? Reason);

// ---------- Reports & Analytics (23 Oct 2026) ----------

public enum ReportPeriod
{
    Week,
    Month,
    Year,
}

/// <param name="CompletionRate">Lessons completed out of lessons started in the period, 0 to 100.</param>
/// <param name="ActiveEngagement">Students with activity in the period out of all students, 0 to 100.</param>
/// <param name="AverageScore">Average of level exams, track quizzes and job simulations in the period, 0 to 100.</param>
/// <param name="CertificatesIssued">Simulation certificates issued in the period.</param>
public sealed record AdminReportStatsDto(decimal CompletionRate, decimal ActiveEngagement, decimal AverageScore, int CertificatesIssued);

/// <summary>One of 7 equal parts of the period, oldest first.</summary>
public sealed record AdminReportPointDto(DateTime From, DateTime To, int LessonsPassed, int TasksDone);

public sealed record AdminReportDto(ReportPeriod Period, DateTime From, DateTime To, AdminReportStatsDto Stats, IReadOnlyList<AdminReportPointDto> Performance, AdminLevelsDto Levels);

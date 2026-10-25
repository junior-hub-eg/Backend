using JuniorHub.Application.Common;

namespace JuniorHub.Application.Admin;

/// <summary>The whole system in numbers for the admin (review notes of 25 Oct 2026).</summary>
public interface ISystemReportReader
{
    Task<SystemReportDto> GetAsync(DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>The newest student events on the whole platform, newest first.</summary>
    Task<IReadOnlyList<PlatformActivityDto>> GetRecentActivityAsync(int limit, CancellationToken cancellationToken);
}

/// <summary>One thing a student did (lesson passed, task done, squad joined...), for the admin's live feed.</summary>
public sealed record PlatformActivityDto(
    Guid StudentId, string StudentName, string? PhotoUrl, JuniorHub.Domain.Enums.ActivityType Type, string Text, string? TrackName, DateTime CreatedUtc);

/// <summary>A count for one value, for example a role or a status.</summary>
public sealed record CountDto(string Key, int Count);

/// <param name="NewLast30Days">Accounts created in the last 30 days.</param>
/// <param name="ActiveLast7Days">Accounts that signed in during the last 7 days.</param>
public sealed record UsersReportDto(int Total, IReadOnlyList<CountDto> ByRole, IReadOnlyList<CountDto> ByStatus, int NewLast30Days, int ActiveLast7Days);

/// <param name="ActiveLast7Days">Students with any activity in the last 7 days.</param>
public sealed record StudentsReportDto(
    int Total, int Independent, int InSchools, int WithoutTrack, int ActiveLast7Days, int ActiveLast30Days, decimal AverageXp, int LongestStreak,
    IReadOnlyList<CountDto> ByTrack, IReadOnlyList<CountDto> ByLevel, IReadOnlyList<CountDto> ByGender);

public sealed record LearningReportDto(
    int Tracks, int Lessons, int LessonsCompleted, int LessonsCompletedLast30Days, int LevelExams, int TrackQuizzes, int BadgesEarned, long XpAwarded);

public sealed record MentorshipReportDto(
    int Mentors, int ActiveMentors, decimal AverageRating, int StudentsWithMentor, int StudentsWithoutMentor, int PendingChangeRequests,
    int SessionsUpcoming, int SessionsCompleted, int SessionsNoShow, int SessionsCancelled, int Feedbacks, int Messages);

public sealed record SquadsReportDto(
    int Total, IReadOnlyList<CountDto> ByStatus, int CurrentMembers, decimal AverageSize, int WithoutMonitor, int UseCases, int TasksTotal, int TasksDone);

public sealed record TeachingReportDto(
    int Schools, int Teachers, int Classes, int Assignments, int Submissions, int Graded, int WaitingForGrade, int Questions, int QuestionsOpen);

public sealed record RecruitmentReportDto(int Jobs, int Applications, IReadOnlyList<CountDto> ApplicationsByStatus, int Certificates);

public sealed record PlatformReportDto(int Notifications, int UnreadNotifications, int Announcements, int PendingApprovals, int AssistantConversations);

public sealed record SystemReportDto(
    DateTime GeneratedUtc,
    UsersReportDto Users,
    StudentsReportDto Students,
    LearningReportDto Learning,
    MentorshipReportDto Mentorship,
    SquadsReportDto Squads,
    TeachingReportDto Teaching,
    RecruitmentReportDto Recruitment,
    PlatformReportDto Platform);

/// <summary>GET /admin/activity: the platform's live feed (1 to 50 events, 10 by default).</summary>
public sealed class GetPlatformActivityHandler(ISystemReportReader reader)
{
    public async Task<Result<IReadOnlyList<PlatformActivityDto>>> HandleAsync(int? limit, CancellationToken cancellationToken) =>
        (await reader.GetRecentActivityAsync(Math.Clamp(limit ?? 10, 1, 50), cancellationToken)).ToList();
}

public sealed class GetSystemReportHandler(ISystemReportReader reader, TimeProvider clock)
{
    public async Task<Result<SystemReportDto>> HandleAsync(CancellationToken cancellationToken) =>
        await reader.GetAsync(clock.GetUtcNow().UtcDateTime, cancellationToken);
}

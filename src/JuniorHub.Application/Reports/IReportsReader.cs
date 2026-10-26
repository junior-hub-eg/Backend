namespace JuniorHub.Application.Reports;

/// <summary>A current member of a monitored squad, for the monitor's Members sheet. Tasks and points are of the report window.</summary>
public sealed record MonitorMemberRow(
    Guid StudentId, string FullName, string SquadName, string Role, int TasksDone, int StoryPoints, int TotalXp, DateOnly? LastActiveDate,
    decimal? AverageReviewScore, int ReviewsSubmitted);

public sealed record MonitorSprintRow(
    string SquadName, string SprintName, DateOnly StartDate, DateOnly EndDate, string Status, int TasksDone, int TasksTotal, int PointsDone, int PointsTotal);

/// <summary>Reads the events behind the report trends and the rows of the Excel exports.</summary>
public interface IReportsReader
{
    Task<Guid?> FindTrackIdAsync(string code, CancellationToken cancellationToken);

    /// <summary>
    /// The admin's events over [fromUtc, toUtc): activeStudents, newStudents, lessonsPassed, tasksDone, submissions,
    /// sessionsCompleted and xpAwarded; only the students of the track when <paramref name="trackId"/> is set.
    /// </summary>
    Task<IReadOnlyList<MetricEvent>> GetAdminEventsAsync(DateTime fromUtc, DateTime toUtc, Guid? trackId, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>Whether the squad exists and who monitors it.</summary>
    Task<(bool Exists, Guid? MonitorId)> GetSquadMonitorAsync(Guid squadId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> GetMonitoredSquadIdsAsync(Guid mentorId, CancellationToken cancellationToken);

    /// <summary>
    /// The monitor's events in the squads: tasksDone, storyPoints, activeMembers, reviews, sessionsCompleted and chatMessages.
    /// <paramref name="allSessions"/>: every completed session of the mentor, otherwise only those with the squads' members.
    /// </summary>
    Task<IReadOnlyList<MetricEvent>> GetMentorEventsAsync(
        Guid mentorId, IReadOnlyCollection<Guid> squadIds, bool allSessions, DateTime fromUtc, DateTime toUtc, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>activeStudents (any activity) and lessonsPassed of the students.</summary>
    Task<IReadOnlyList<MetricEvent>> GetLearningEventsAsync(IReadOnlyCollection<Guid> studentIds, DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken);

    Task<IReadOnlyList<MonitorMemberRow>> GetMonitorMembersAsync(IReadOnlyCollection<Guid> squadIds, DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken);

    Task<IReadOnlyList<MonitorSprintRow>> GetMonitorSprintsAsync(IReadOnlyCollection<Guid> squadIds, DateOnly from, DateOnly to, CancellationToken cancellationToken);
}

namespace JuniorHub.Application.Interns;

/// <summary>
/// FR-INT-05: tells open pages about a change within 2 seconds, without a reload. Best effort: the change is
/// already saved, so a failed push never fails the request.
/// </summary>
public interface ILiveUpdates
{
    /// <summary>"TaskUpdated" to every member of the squad.</summary>
    Task TaskUpdatedAsync(Guid squadId, TaskUpdatedEvent update, CancellationToken cancellationToken);

    /// <summary>"LeaderboardUpdated" to every student of the school; pages then reload GET /interns/leaderboard.</summary>
    Task LeaderboardUpdatedAsync(Guid schoolId, LeaderboardUpdatedEvent update, CancellationToken cancellationToken);
}

public sealed record TaskUpdatedEvent(Guid TaskId, string Status, Guid? AssigneeStudentId, SprintProgressDto Sprint);

public sealed record LeaderboardUpdatedEvent(Guid SquadId, decimal ProgressPercent);

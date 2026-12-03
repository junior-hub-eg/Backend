using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;

namespace JuniorHub.Application.Interns;

/*
 * Phase F (decision of 2 Dec 2026): the project clock. A ring split into the project's sprints that fills as each sprint
 * completes, for the student, the monitor and the admin. A segment opens that sprint: what each member did (tasks, late
 * and returned, evidence, commits and Figma, XP) and the reviews. When the project ends the whole history stays viewable.
 */

/// <param name="Status">InProgress, InReview or Completed.</param>
/// <param name="Progress">Tasks done of all the project's tasks, in percent.</param>
public sealed record ProjectClockDto(
    Guid SquadId, string SquadName, string ProjectTitle, string Status, DateTime? CompletedUtc, int Progress, IReadOnlyList<ClockSprintDto> Sprints);

/// <param name="Status">Planned, Active or Closed.</param>
/// <param name="Progress">Tasks done of the sprint's tasks, in percent: how full its segment is.</param>
public sealed record ClockSprintDto(
    Guid Id, string Name, DateOnly StartDate, DateOnly EndDate, string Status, int Progress, int TasksDone, int TasksTotal, int PointsDone, int PointsTotal);

public sealed record SprintReportDto(
    Guid SquadId, string SquadName, Guid SprintId, string Name, DateOnly StartDate, DateOnly EndDate, string Status, int Progress,
    int TasksDone, int TasksTotal, int PointsDone, int PointsTotal, int Delays, IReadOnlyList<MemberSprintDto> Members,
    IReadOnlyList<SprintReviewDto> Reviews);

/// <param name="Late">Open tasks past their deadline.</param>
/// <param name="Extended">Tasks that were late and got the one extension.</param>
/// <param name="Returned">How many times the monitor sent this member's tasks back.</param>
/// <param name="Xp">XP earned in the sprint: tasks approved, commits, pull requests and Figma versions (and the project, in the last sprint).</param>
/// <param name="MentorScore">The monitor's review of the member in this sprint's round, from 1 to 5. A student sees only their own, when shared.</param>
public sealed record MemberSprintDto(
    Guid StudentId, string FullName, string? PhotoUrl, string Role, int TasksDone, int TasksTotal, int PointsDone, int Late, int Extended,
    int Returned, int Commits, int PullRequests, int FigmaVersions, int Xp, double? MentorScore, IReadOnlyList<SprintTaskDto> Tasks);

public sealed record SprintTaskDto(
    Guid Id, string Title, string Status, int StoryPoints, DateOnly? DueDate, DateTime? CompletedUtc, bool Late, bool Extended, int Returned,
    string? EvidenceUrl);

/// <summary>A round of the monitor's project review. Reviews come at submission, so they sit on the last sprint.</summary>
/// <param name="Decision">Approved or ChangesRequested.</param>
public sealed record SprintReviewDto(int Round, string Decision, string Feedback, DateTime CreatedUtc, decimal? AverageScore);

/// <summary>A squad the student is or was in.</summary>
public sealed record MyProjectDto(
    Guid SquadId, string SquadName, string ProjectTitle, string Level, string Status, bool IsCurrent, DateTime JoinedUtc, DateTime? CompletedUtc);

/// <summary>Who looks: the squad's staff see every monitor score; a student sees only their own shared one.</summary>
public sealed record ClockViewer(bool IsStaff, Guid? StudentId);

public sealed record ClockSquad(Guid Id, Guid? MonitorId);

public interface IProjectClockRepository
{
    Task<ClockSquad?> GetSquadAsync(Guid squadId, CancellationToken cancellationToken);
    Task<bool> WasMemberAsync(Guid squadId, Guid studentId, CancellationToken cancellationToken);
    Task<ProjectClockDto?> GetClockAsync(Guid squadId, CancellationToken cancellationToken);
    Task<SprintReportDto?> GetSprintAsync(Guid squadId, Guid sprintId, ClockViewer viewer, DateTime nowUtc, CancellationToken cancellationToken);
    Task<IReadOnlyList<MyProjectDto>> GetStudentProjectsAsync(Guid studentId, CancellationToken cancellationToken);
}

public static class ClockErrors
{
    public static readonly Error NotFound = new("SQUAD_NOT_FOUND", "We could not find this project.", ErrorType.NotFound);
    public static readonly Error SprintNotFound = new("SPRINT_NOT_FOUND", "We could not find this sprint.", ErrorType.NotFound);
}

/// <summary>The student's clock: their current squad, or any squad they were in (the history stays viewable).</summary>
public sealed class StudentClockHandler(ICurrentStudent currentStudent, IInternsRepository interns, IProjectClockRepository repo, TimeProvider clock)
{
    public async Task<Result<ProjectClockDto>> CurrentAsync(CancellationToken cancellationToken)
    {
        var squad = await interns.GetSquadAsync(currentStudent.Id, cancellationToken);
        if (squad is null) return InternsErrors.NoSquad;
        return await repo.GetClockAsync(squad.Id, cancellationToken) is { } found ? found : ClockErrors.NotFound;
    }

    public async Task<Result<ProjectClockDto>> ClockAsync(Guid squadId, CancellationToken cancellationToken)
    {
        if (!await repo.WasMemberAsync(squadId, currentStudent.Id, cancellationToken)) return ClockErrors.NotFound;
        return await repo.GetClockAsync(squadId, cancellationToken) is { } found ? found : ClockErrors.NotFound;
    }

    public async Task<Result<SprintReportDto>> SprintAsync(Guid squadId, Guid sprintId, CancellationToken cancellationToken)
    {
        if (!await repo.WasMemberAsync(squadId, currentStudent.Id, cancellationToken)) return ClockErrors.NotFound;
        var viewer = new ClockViewer(false, currentStudent.Id);
        return await repo.GetSprintAsync(squadId, sprintId, viewer, clock.GetUtcNow().UtcDateTime, cancellationToken) is { } found
            ? found
            : ClockErrors.SprintNotFound;
    }

    public async Task<Result<IReadOnlyList<MyProjectDto>>> ProjectsAsync(CancellationToken cancellationToken)
    {
        var current = await interns.GetSquadAsync(currentStudent.Id, cancellationToken);
        return (await repo.GetStudentProjectsAsync(currentStudent.Id, cancellationToken))
            .Select(p => p with { IsCurrent = p.SquadId == current?.Id })
            .ToList();
    }
}

/// <summary>The clock for the squad's monitor, or any squad for the admin.</summary>
public sealed class StaffClockHandler(ICurrentMentor currentMentor, IProjectClockRepository repo, TimeProvider clock)
{
    private async Task<bool> MaySeeAsync(Guid squadId, bool asAdmin, CancellationToken cancellationToken) =>
        await repo.GetSquadAsync(squadId, cancellationToken) is { } squad && (asAdmin || squad.MonitorId == currentMentor.Id);

    public async Task<Result<ProjectClockDto>> ClockAsync(Guid squadId, bool asAdmin, CancellationToken cancellationToken)
    {
        if (!await MaySeeAsync(squadId, asAdmin, cancellationToken)) return ClockErrors.NotFound;
        return await repo.GetClockAsync(squadId, cancellationToken) is { } found ? found : ClockErrors.NotFound;
    }

    public async Task<Result<SprintReportDto>> SprintAsync(Guid squadId, Guid sprintId, bool asAdmin, CancellationToken cancellationToken)
    {
        if (!await MaySeeAsync(squadId, asAdmin, cancellationToken)) return ClockErrors.NotFound;
        return await repo.GetSprintAsync(squadId, sprintId, new ClockViewer(true, null), clock.GetUtcNow().UtcDateTime, cancellationToken) is { } found
            ? found
            : ClockErrors.SprintNotFound;
    }
}

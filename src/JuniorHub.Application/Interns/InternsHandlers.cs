using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Application.Students;
using JuniorHub.Domain.Activity;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;
using Microsoft.Extensions.Options;

namespace JuniorHub.Application.Interns;

/// <summary>FR-INT-01: the student's squad, project and members (US-31).</summary>
public sealed class GetSquadHandler(ICurrentStudent currentStudent, IInternsRepository interns)
{
    public async Task<Result<SquadResponse>> HandleAsync(CancellationToken cancellationToken)
    {
        var squad = await interns.GetSquadAsync(currentStudent.Id, cancellationToken);
        if (squad is null) return InternsErrors.NoSquad;

        return ToResponse(squad, currentStudent.Id);
    }

    /// <summary>The project stays hidden (null) until every seat is taken (decision of 22 Oct 2026).</summary>
    internal static SquadResponse ToResponse(SquadInfo squad, Guid me)
    {
        var revealed = squad.IsProjectRevealed;
        var seats = SquadSeats.Of(squad);
        return new(squad.Id, squad.Name, revealed ? squad.ProjectTitle : null, revealed ? squad.ProjectDescription : null,
            squad.Members.Select(m => new SquadMemberDto(m.StudentId, Names.FirstName(m.FullName), m.FullName, m.PhotoUrl,
                m.Role.ToString(), m.StudentId == me)).ToList(),
            SquadMonitorDto.From(squad.Monitor), squad.Level.ToString(), revealed, squad.ProjectRevealedUtc,
            seats, seats.Sum(s => s.Needed), revealed ? squad.Project?.LogoUrl : null, revealed ? squad.Project?.DurationWeeks : null,
            revealed ? squad.Project?.Links ?? [] : []);
    }
}

/// <summary>FR-INT-02: the active sprint with its progress, tasks and story points (US-32).</summary>
public sealed class GetSprintHandler(ICurrentStudent currentStudent, IInternsRepository interns, TimeProvider clock)
{
    public async Task<Result<SprintResponse>> HandleAsync(CancellationToken cancellationToken)
    {
        var squad = await interns.GetSquadAsync(currentStudent.Id, cancellationToken);
        if (squad is null) return InternsErrors.NoSquad;
        if (!squad.IsProjectRevealed) return InternsErrors.ProjectNotReady;
        var sprint = await interns.GetActiveSprintAsync(squad.Id, cancellationToken);
        if (sprint is null) return InternsErrors.NoActiveSprint;

        return ToResponse(sprint, SchoolCalendar.Today(clock));
    }

    internal static SprintResponse ToResponse(SprintInfo sprint, DateOnly today)
    {
        var done = sprint.Tasks.Where(t => t.Status == SquadTaskStatus.Done).ToList();
        return new SprintResponse(sprint.Id, sprint.Name, sprint.StartDate, sprint.EndDate,
            Math.Max(0, sprint.EndDate.DayNumber - today.DayNumber),
            Sprint.CalculateProgressPercent(done.Count, sprint.Tasks.Count), done.Count, sprint.Tasks.Count,
            done.Sum(t => t.StoryPoints), sprint.Tasks.Sum(t => t.StoryPoints));
    }
}

/// <summary>FR-INT-03: the active sprint's tasks grouped by status, marking the student's own (US-33).</summary>
public sealed class GetTasksHandler(ICurrentStudent currentStudent, IInternsRepository interns, Chat.IChatLinkSigner signer, TimeProvider clock)
{
    public async Task<Result<TaskBoardResponse>> HandleAsync(CancellationToken cancellationToken)
    {
        var squad = await interns.GetSquadAsync(currentStudent.Id, cancellationToken);
        if (squad is null) return InternsErrors.NoSquad;
        if (!squad.IsProjectRevealed) return InternsErrors.ProjectNotReady;
        var sprint = await interns.GetActiveSprintAsync(squad.Id, cancellationToken);
        if (sprint is null) return InternsErrors.NoActiveSprint;

        var members = squad.Members.ToDictionary(m => m.StudentId);
        var now = clock.GetUtcNow().UtcDateTime;
        TaskDto ToDto(SprintTaskInfo t) => TaskViews.From(t,
            t.AssigneeStudentId is { } id && members.TryGetValue(id, out var m)
                ? new TaskAssigneeDto(m.StudentId, Names.FirstName(m.FullName), m.PhotoUrl, m.Role.ToString())
                : null,
            t.AssigneeStudentId == currentStudent.Id, now, signer);

        return new TaskBoardResponse(sprint.Id, Enum.GetValues<SquadTaskStatus>()
            .Select(status => new TaskColumnDto(status.ToString(), sprint.Tasks.Where(t => t.Status == status).Select(ToDto).ToList()))
            .ToList());
    }
}

/// <summary>
/// FR-INT-04: the assignee moves a task one step. Reaching Done awards the TaskDone XP once and records
/// the activity; moving back and forward again awards nothing more (DR-04). The squad's open boards hear about
/// the move, and the school's leaderboards when the progress changed (FR-INT-05).
/// </summary>
public sealed class MoveTaskHandler(
    ICurrentStudent currentStudent,
    IInternsRepository interns,
    IUnitOfWork unitOfWork,
    ILiveUpdates live,
    TimeProvider clock)
{
    public async Task<Result<MoveTaskResponse>> HandleAsync(Guid taskId, MoveTaskRequest request, CancellationToken cancellationToken)
    {
        var squad = await interns.GetSquadAsync(currentStudent.Id, cancellationToken);
        if (squad is null) return InternsErrors.NoSquad;
        if (!squad.IsProjectRevealed) return InternsErrors.ProjectNotReady;
        var task = await interns.GetActiveTaskAsync(taskId, squad.Id, cancellationToken);
        if (task is null) return InternsErrors.TaskNotFound;
        if (task.AssigneeStudentId != currentStudent.Id) return InternsErrors.NotTaskOwner;

        // Decisions of 1–2 Dec 2026: the student moves between To Do and In progress (or takes a task back from Review);
        // Review needs evidence, Done is the monitor's, and a late task is locked.
        var now = clock.GetUtcNow().UtcDateTime;
        if (task.Status == SquadTaskStatus.Done) return TaskErrors.AlreadyDone;
        if (task.IsLate(now)) return TaskErrors.Late;
        if (request.Status == SquadTaskStatus.Review) return TaskErrors.NeedsEvidence;
        if (request.Status == SquadTaskStatus.Done) return TaskErrors.DoneByMentor;
        var wasDone = false;
        task.MoveTo(request.Status, currentStudent.Id, now);
        const int xpAwarded = 0;

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var (done, total) = await interns.CountTasksAsync(task.SprintId, cancellationToken);
        var progress = new SprintProgressDto(Sprint.CalculateProgressPercent(done, total), done, total);

        await live.TaskUpdatedAsync(squad.Id,
            new TaskUpdatedEvent(task.Id, task.Status.ToString(), task.AssigneeStudentId, progress), cancellationToken);
        if (wasDone != (task.Status == SquadTaskStatus.Done))
            await live.LeaderboardUpdatedAsync(squad.SchoolId, new LeaderboardUpdatedEvent(squad.Id, progress.ProgressPercent), cancellationToken);

        return new MoveTaskResponse(task.Id, task.Status.ToString(), xpAwarded, progress);
    }
}

/// <summary>
/// FR-INT-06: the school's squads by sprint progress, ties by name. The top 5, plus the student's
/// squad with its rank when it is not among them (US-35).
/// </summary>
public sealed class GetLeaderboardHandler(ICurrentStudent currentStudent, IInternsRepository interns)
{
    public const int TopCount = 5;

    public async Task<Result<LeaderboardResponse>> HandleAsync(CancellationToken cancellationToken)
    {
        var squad = await interns.GetSquadAsync(currentStudent.Id, cancellationToken);
        if (squad is null) return InternsErrors.NoSquad;
        if (!squad.IsProjectRevealed) return InternsErrors.ProjectNotReady;

        var ranked = Rank(await interns.GetStandingsAsync(squad.SchoolId, cancellationToken), squad.Id);

        var top = ranked.Take(TopCount).ToList();
        return new LeaderboardResponse(top, top.Any(e => e.IsMine) ? null : ranked.FirstOrDefault(e => e.IsMine));
    }

    internal static List<LeaderboardEntryDto> Rank(IReadOnlyList<SquadStanding> standings, Guid mySquadId) =>
        standings
            .Select(s => (Standing: s, Progress: Sprint.CalculateProgressPercent(s.TasksDone, s.TasksTotal)))
            .OrderByDescending(s => s.Progress)
            .ThenBy(s => s.Standing.Name, StringComparer.Ordinal)
            .Select((s, i) => new LeaderboardEntryDto(i + 1, s.Standing.SquadId, s.Standing.Name, s.Progress, s.Standing.Xp,
                s.Standing.SquadId == mySquadId))
            .ToList();
}

/// <summary>
/// The squad competition: one squad of the leaderboard in detail — its rank, project, members with the work each
/// finished, and its sprint's tasks. Only squads of the student's school that are on the board.
/// </summary>
public sealed class GetCompetitorHandler(ICurrentStudent currentStudent, IInternsRepository interns, TimeProvider clock)
{
    public async Task<Result<CompetitorResponse>> HandleAsync(Guid squadId, CancellationToken cancellationToken)
    {
        var mine = await interns.GetSquadAsync(currentStudent.Id, cancellationToken);
        if (mine is null) return InternsErrors.NoSquad;
        if (!mine.IsProjectRevealed) return InternsErrors.ProjectNotReady;

        var entry = GetLeaderboardHandler.Rank(await interns.GetStandingsAsync(mine.SchoolId, cancellationToken), mine.Id)
            .FirstOrDefault(e => e.SquadId == squadId);
        var squad = entry is null ? null : await interns.GetSquadByIdAsync(squadId, cancellationToken);
        var sprint = squad is null ? null : await interns.GetActiveSprintAsync(squadId, cancellationToken);
        if (entry is null || squad is null || sprint is null) return InternsErrors.SquadNotOnBoard;

        var members = squad.Members.ToDictionary(m => m.StudentId);
        TaskDto ToDto(SprintTaskInfo t) => new(t.Id, t.Title, t.Status.ToString(), t.StoryPoints,
            t.AssigneeStudentId is { } id && members.TryGetValue(id, out var m)
                ? new TaskAssigneeDto(m.StudentId, Names.FirstName(m.FullName), m.PhotoUrl, m.Role.ToString())
                : null,
            t.AssigneeStudentId == currentStudent.Id);

        var done = sprint.Tasks.Where(t => t.Status == SquadTaskStatus.Done).ToList();
        return new CompetitorResponse(entry, squad.Level.ToString(), squad.ProjectTitle, squad.ProjectDescription,
            SquadMonitorDto.From(squad.Monitor),
            squad.Members.Select(m => new CompetitorMemberDto(m.StudentId, Names.FirstName(m.FullName), m.PhotoUrl, m.Role.ToString(),
                done.Count(t => t.AssigneeStudentId == m.StudentId),
                done.Where(t => t.AssigneeStudentId == m.StudentId).Sum(t => t.StoryPoints),
                m.StudentId == currentStudent.Id)).ToList(),
            GetSprintHandler.ToResponse(sprint, SchoolCalendar.Today(clock)),
            Enum.GetValues<SquadTaskStatus>()
                .Select(status => new TaskColumnDto(status.ToString(), sprint.Tasks.Where(t => t.Status == status).Select(ToDto).ToList()))
                .ToList());
    }
}

public static class InternsErrors
{
    public static readonly Error NoSquad = new("NO_SQUAD", "You are not in a squad yet.", ErrorType.NotFound);
    public static readonly Error ProjectNotFound = new("PROJECT_NOT_FOUND", "We could not find this project among yours.", ErrorType.NotFound);
    public static readonly Error NoActiveSprint = new("NO_ACTIVE_SPRINT", "Your squad has no sprint running right now.", ErrorType.NotFound);
    public static readonly Error SquadNotOnBoard = new("SQUAD_NOT_ON_BOARD", "This squad is not on your school's leaderboard.", ErrorType.NotFound);
    public static readonly Error TaskNotFound = new("TASK_NOT_FOUND", "We could not find this task in your squad's sprint.", ErrorType.NotFound);
    public static readonly Error AlreadyInSquad = new("ALREADY_IN_SQUAD", "You are already in a squad.", ErrorType.Conflict);
    public static readonly Error LevelNotComplete = new(
        "LEVEL_NOT_COMPLETE", "Finish your level first: complete its lessons (or the track quiz) to join a squad.", ErrorType.Conflict);
    public static readonly Error NoSquadAvailable = new("NO_SQUAD_AVAILABLE", "We could not form a squad right now. Please try again later.", ErrorType.Conflict);
    public static readonly Error ProjectNotInProgress = new(
        "PROJECT_NOT_IN_PROGRESS", "Your project is with the monitor or already completed.", ErrorType.Conflict);
    public static readonly Error ProjectNotInReview = new(
        "PROJECT_NOT_IN_REVIEW", "This project is not waiting for a review: every member must submit first.", ErrorType.Conflict);
    public static readonly Error NoMonitorToReview = new(
        "SQUAD_HAS_NO_MONITOR", "Give this squad a mentor before reviewing its project.", ErrorType.Conflict);
    public static readonly Error SubmitTasksOpen = new(
        "SUBMIT_TASKS_OPEN", "Move every task of yours to Done before you submit (and write at least one).", ErrorType.Conflict);
    public static readonly Error NotYourSquad = new("NOT_YOUR_SQUAD", "You do not monitor this squad.", ErrorType.NotFound);
    public static readonly Error ReviewInvalid = new(
        "REVIEW_INVALID", "Choose Approve or Request changes and write your review (up to 2000 characters).", ErrorType.Validation);
    public static readonly Error ProjectNotReady = new(
        "PROJECT_NOT_READY", "Your squad's project is not revealed yet: it appears when every seat in the squad is taken.", ErrorType.Conflict);
    public static readonly Error ChatNotFound = new("CHAT_NOT_FOUND", "You can only chat with your squad and its monitor.", ErrorType.NotFound);
    public static readonly Error NotTaskOwner = new("NOT_TASK_OWNER", "Only the student the task is assigned to can move it.", ErrorType.Forbidden);
}

/// <summary>Role: Frontend, Backend, UIUX, AI, Testing, Data, Mobile or Gaming.</summary>
/// <param name="Monitor">The mentor who supervises the project (not the student's own mentor), or null.</param>
/// <param name="ProjectTitle">Null until the project is revealed.</param>
/// <param name="Seats">The seats the project needs by role and how many are taken; empty for squads formed before seats.</param>
/// <param name="ProjectLogoUrl">The catalog project's logo, null until revealed or when it has none.</param>
/// <param name="ProjectDurationWeeks">How long the squad has, null until revealed or for squads formed before the catalog.</param>
/// <param name="ProjectLinks">The links the admin prepared with the project (chat, meeting, Figma, ...); empty until revealed.</param>
public sealed record SquadResponse(
    Guid Id, string Name, string? ProjectTitle, string? ProjectDescription, IReadOnlyList<SquadMemberDto> Members, SquadMonitorDto? Monitor,
    string Level, bool ProjectRevealed, DateTime? ProjectRevealedUtc, IReadOnlyList<SquadSeatDto> Seats, int SeatsTotal,
    string? ProjectLogoUrl = null, int? ProjectDurationWeeks = null, IReadOnlyList<ProjectLinkDto>? ProjectLinks = null);

public sealed record SquadSeatDto(string Role, int Needed, int Filled);

internal static class SquadSeats
{
    public static IReadOnlyList<SquadSeatDto> Of(SquadInfo squad) =>
        Squad.ParseSeats(squad.Seats)
            .Select(s => new SquadSeatDto(s.Key.ToString(), s.Value, squad.Members.Count(m => m.Role == s.Key)))
            .ToList();
}

public sealed record SquadMonitorDto(Guid Id, string FullName, string Title, string TrackCode, string PhotoUrl)
{
    public static SquadMonitorDto? From(SquadMonitorInfo? m) => m is null ? null : new(m.Id, m.FullName, m.Title, m.TrackCode, m.PhotoUrl);
}
public sealed record SquadMemberDto(Guid StudentId, string FirstName, string FullName, string? PhotoUrl, string Role, bool IsMe);

public sealed record SprintResponse(
    Guid Id, string Name, DateOnly StartDate, DateOnly EndDate, int DaysLeft,
    decimal ProgressPercent, int TasksDone, int TasksTotal, int StoryPointsDone, int StoryPointsTotal);

/// <summary>Columns in board order: ToDo, InProgress, Review, Done.</summary>
public sealed record TaskBoardResponse(Guid SprintId, IReadOnlyList<TaskColumnDto> Columns);
public sealed record TaskColumnDto(string Status, IReadOnlyList<TaskDto> Tasks);
/// <param name="DueDate">The deadline (2 Dec 2026); DaysLeft counts from today (negative once late).</param>
/// <param name="IsLate">Past the deadline and not yet sent to Review: the student cannot move it.</param>
/// <param name="CanExtend">Late and not extended yet: the monitor may extend it once.</param>
/// <param name="Extended">The monitor used the one extension.</param>
public sealed record TaskDto(
    Guid Id, string Title, string Status, int StoryPoints, TaskAssigneeDto? Assignee, bool IsMine,
    string? Description = null, DateOnly? DueDate = null, int? DaysLeft = null, bool IsLate = false, bool CanExtend = false,
    bool Extended = false, string? EvidenceUrl = null, string? EvidenceImageUrl = null, string? ReturnComment = null,
    string? BlockedReason = null, DateTime? BlockedUtc = null);
public sealed record TaskAssigneeDto(Guid StudentId, string FirstName, string? PhotoUrl, string Role);

public sealed record MoveTaskRequest(SquadTaskStatus Status);
public sealed record MoveTaskResponse(Guid TaskId, string Status, int XpAwarded, SprintProgressDto Sprint);
public sealed record SprintProgressDto(decimal ProgressPercent, int TasksDone, int TasksTotal);

/// <summary>Mine: the student's squad when it is not in <see cref="Top"/>, otherwise null.</summary>
public sealed record LeaderboardResponse(IReadOnlyList<LeaderboardEntryDto> Top, LeaderboardEntryDto? Mine);
public sealed record LeaderboardEntryDto(int Rank, Guid SquadId, string Name, decimal ProgressPercent, int Xp, bool IsMine);

/// <param name="Entry">The squad's row on the leaderboard (rank, progress, XP).</param>
/// <param name="Columns">The active sprint's tasks in board order: ToDo, InProgress, Review, Done.</param>
public sealed record CompetitorResponse(
    LeaderboardEntryDto Entry, string Level, string ProjectTitle, string ProjectDescription, SquadMonitorDto? Monitor,
    IReadOnlyList<CompetitorMemberDto> Members, SprintResponse Sprint, IReadOnlyList<TaskColumnDto> Columns);

/// <param name="TasksDone">Tasks of the active sprint the member moved to Done.</param>
public sealed record CompetitorMemberDto(
    Guid StudentId, string FirstName, string? PhotoUrl, string Role, int TasksDone, int StoryPointsDone, bool IsMe);

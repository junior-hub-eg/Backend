using JuniorHub.Domain.Activity;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;
using JuniorHub.Domain.Learning;

namespace JuniorHub.Application.Interns;

public interface IInternsRepository
{
    /// <summary>The student's squad with its members, or null when the student is in none.</summary>
    Task<SquadInfo?> GetSquadAsync(Guid studentId, CancellationToken cancellationToken);

    /// <summary>The squad's active sprint with its tasks in board order, or null when it has none.</summary>
    Task<SprintInfo?> GetActiveSprintAsync(Guid squadId, CancellationToken cancellationToken);

    /// <summary>A task of the squad's active sprint, tracked for changes, or null.</summary>
    Task<SquadTask?> GetActiveTaskAsync(Guid taskId, Guid squadId, CancellationToken cancellationToken);

    /// <summary>Done and total tasks of a sprint, as saved.</summary>
    Task<(int Done, int Total)> CountTasksAsync(Guid sprintId, CancellationToken cancellationToken);

    /// <summary>Every squad of the school with its active sprint's progress and the XP its tasks earned.</summary>
    Task<IReadOnlyList<SquadStanding>> GetStandingsAsync(Guid schoolId, CancellationToken cancellationToken);

    Task<bool> HasXpAsync(Guid studentId, XpReason reason, Guid sourceId, CancellationToken cancellationToken);

    /// <summary>The squad's work links, tracked for changes.</summary>
    Task<IReadOnlyList<SquadWorkLink>> GetWorkLinksAsync(Guid squadId, CancellationToken cancellationToken);
    /// <summary>Tracked.</summary>
    Task<SquadWorkLink?> FindWorkLinkAsync(Guid linkId, CancellationToken cancellationToken);
    Task<IReadOnlyDictionary<Guid, string?>> GetGithubUsernamesAsync(IReadOnlyList<Guid> studentIds, CancellationToken cancellationToken);
    /// <summary>Everyone who was in the squad (their latest membership), with their GitHub and Figma accounts.</summary>
    Task<IReadOnlyList<SquadLinkPerson>> GetSquadLinkPeopleAsync(Guid squadId, CancellationToken cancellationToken);

    /// <summary>Total XP of each student, for their level on the session page.</summary>
    Task<IReadOnlyDictionary<Guid, int>> GetTotalXpAsync(IReadOnlyList<Guid> studentIds, CancellationToken cancellationToken);

    /// <summary>Squads of the school at this level still waiting for members (project not revealed), with their seats and members' roles.</summary>
    Task<IReadOnlyList<OpenSquadInfo>> GetOpenSquadsAsync(Guid schoolId, TrackLevel level, CancellationToken cancellationToken);

    Task<IReadOnlyList<string>> GetSquadNamesAsync(Guid schoolId, CancellationToken cancellationToken);

    /// <summary>A school for a student who signed up without one (the demo school), or null.</summary>
    Task<Guid?> GetAnySchoolIdAsync(CancellationToken cancellationToken);

    /// <summary>A squad by id (the monitor's view): its members, monitor, level and project status.</summary>
    Task<SquadInfo?> GetSquadByIdAsync(Guid squadId, CancellationToken cancellationToken);

    Task<Squad?> GetSquadEntityAsync(Guid squadId, CancellationToken cancellationToken);

    /// <summary>The squad's current members, tracked.</summary>
    Task<IReadOnlyList<SquadMember>> GetCurrentMembersAsync(Guid squadId, CancellationToken cancellationToken);

    Task<Sprint?> GetActiveSprintEntityAsync(Guid squadId, CancellationToken cancellationToken);

    /// <summary>A task, tracked, wherever its sprint is.</summary>
    Task<SquadTask?> FindTaskAsync(Guid taskId, CancellationToken cancellationToken);

    /// <summary>The squad of a task's sprint.</summary>
    Task<Guid?> GetTaskSquadIdAsync(Guid taskId, CancellationToken cancellationToken);

    /// <summary>The monitor's reviews of the squad, newest first.</summary>
    Task<IReadOnlyList<SquadReviewInfo>> GetReviewsAsync(Guid squadId, CancellationToken cancellationToken);

    /// <summary>The squads a mentor monitors: in review first, then in progress, then completed.</summary>
    Task<IReadOnlyList<Guid>> GetMonitoredSquadIdsAsync(Guid mentorId, CancellationToken cancellationToken);

    /// <summary>The squad of the student's last completed project, or null.</summary>
    Task<Guid?> GetLastCompletedSquadIdAsync(Guid studentId, CancellationToken cancellationToken);

    /// <summary>
    /// The newest messages of one chat of the squad, newest first: the group chat (<paramref name="with"/> null) or the
    /// private chat between <paramref name="me"/> and <paramref name="with"/>; only those sent before <paramref name="before"/>.
    /// </summary>
    Task<IReadOnlyList<ChatMessageInfo>> GetChatMessagesAsync(
        Guid squadId, Guid me, Guid? with, DateTime? before, int take, CancellationToken cancellationToken);

    /// <summary>One chat's unread count for <paramref name="me"/> (messages from others after the read mark) and its last message.</summary>
    Task<ChatSummaryInfo> GetChatSummaryAsync(Guid squadId, Guid me, Guid? with, CancellationToken cancellationToken);

    /// <summary>The read mark of one chat, tracked, or null.</summary>
    Task<SquadChatRead?> GetChatReadAsync(Guid squadId, Guid readerId, Guid partnerId, CancellationToken cancellationToken);
    Task<Squad?> GetSquadByNameAsync(
    Guid? schoolId,
    string name,
    CancellationToken cancellationToken);

    Task<SquadMember?> GetCurrentMemberByStudentIdAsync(
        Guid studentId,
        CancellationToken cancellationToken);

    void Add(SquadChatMessage message);
    void Add(SquadChatRead read);

    void Add(SquadReview review);
    void Add(Squad squad);
    void Add(Sprint sprint);
    void Add(SquadMember member);
    void Add(SquadTask task);
    void Add(SquadWorkLink link);
    void Remove(SquadWorkLink link);

    void AddXp(XpTransaction transaction);

    void AddActivity(ActivityEvent activity);
}

/// <param name="Monitor">The mentor who supervises the project, or null.</param>
/// <param name="Project">The catalog project's logo and duration; null for squads formed before the catalog.</param>
public sealed record SquadInfo(
    Guid Id, Guid SchoolId, string Name, string ProjectTitle, string ProjectDescription, IReadOnlyList<SquadMemberInfo> Members,
    SquadMonitorInfo? Monitor = null, TrackLevel Level = TrackLevel.Beginner, ProjectStatus ProjectStatus = ProjectStatus.InProgress,
    DateTime? ProjectRevealedUtc = null, string Seats = "", SquadProjectInfo? Project = null)
{
    public bool IsProjectRevealed => ProjectRevealedUtc is not null;
}

public sealed record SquadProjectInfo(Guid Id, string? LogoUrl, int DurationWeeks, IReadOnlyList<ProjectLinkDto> Links);

public sealed record SquadReviewInfo(ReviewDecision Decision, string Feedback, string MonitorName, DateTime CreatedUtc);

public sealed record SquadMonitorInfo(Guid Id, string FullName, string Title, string TrackCode, string PhotoUrl);

public sealed record SquadMemberInfo(Guid StudentId, string FullName, string? PhotoUrl, SquadRole Role, DateTime? SubmittedUtc = null);

public sealed record SprintInfo(Guid Id, string Name, DateOnly StartDate, DateOnly EndDate, IReadOnlyList<SprintTaskInfo> Tasks);

public sealed record SprintTaskInfo(
    Guid Id, string Title, SquadTaskStatus Status, int StoryPoints, Guid? AssigneeStudentId,
    DateTime? DueUtc = null, bool ExtensionUsed = false, string? EvidenceUrl = null, string? EvidenceImagePath = null,
    string? ReturnComment = null, string? Description = null, string? BlockedReason = null, DateTime? BlockedUtc = null)
{
    /// <summary>Past its deadline and not yet sent to Review (see <see cref="SquadTask.IsLate"/>).</summary>
    public bool IsLate(DateTime nowUtc) => DueUtc is { } due && nowUtc > due && Status is SquadTaskStatus.ToDo or SquadTaskStatus.InProgress;
}

public sealed record SquadStanding(Guid SquadId, string Name, int TasksDone, int TasksTotal, int Xp);

public sealed record ChatMessageInfo(Guid Id, Guid SenderId, Guid? RecipientId, string Body, DateTime SentUtc);

public sealed record ChatSummaryInfo(int Unread, ChatMessageInfo? Last);


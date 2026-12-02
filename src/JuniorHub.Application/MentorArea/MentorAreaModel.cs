using JuniorHub.Application.Common;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;
using JuniorHub.Domain.Mentorship;

namespace JuniorHub.Application.MentorArea;

/*
 * The mentor area (design "Junior Hub · Mentor" M1–M9, 26 Oct 2026): the squads a mentor monitors, their members,
 * board, links, reviews and chat, the per-student review sheet, and the actions of the squad header (mark late,
 * propose a date change, report to the admin). The repository loads a snapshot of each squad; the rules below turn it
 * into the state, warnings and deadlines every page shows.
 */

/// <summary>Everything about one monitored squad the mentor pages need, loaded at once.</summary>
public sealed record SquadSnapshot(
    Guid Id,
    string Name,
    string ProjectTitle,
    string ProjectDescription,
    TrackLevel Level,
    ProjectStatus Status,
    DateTime? CompletedUtc,
    DateTime? RevealedUtc,
    string Goals,
    string TechStack,
    string? MonitorName,
    IReadOnlyList<MemberSnapshot> Members,
    IReadOnlyList<SprintSnapshot> Sprints,
    IReadOnlyList<LinkSnapshot> Links,
    IReadOnlyList<ReviewSnapshot> Reviews,
    IReadOnlyList<DelaySnapshot> Delays,
    IReadOnlyList<DeliverableSnapshot> Deliverables,
    DateChangeSnapshot? PendingDateChange,
    ChatSnapshot Chat,
    DateTime? AtRiskSinceUtc = null,
    string? RiskReasons = null);

/// <param name="LastSeenUtc">The student's last sign-in.</param>
public sealed record MemberSnapshot(
    Guid StudentId, string FullName, string? PhotoUrl, SquadRole Role, DateTime JoinedUtc, DateTime? SubmittedUtc, DateTime? LastSeenUtc);

public sealed record SprintSnapshot(Guid Id, string Name, DateOnly StartDate, DateOnly EndDate, SprintStatus Status, IReadOnlyList<TaskSnapshot> Tasks);

public sealed record TaskSnapshot(
    Guid Id, string Title, SquadTaskStatus Status, int StoryPoints, Guid? AssigneeId, DateTime UpdatedUtc, DateTime? CompletedUtc,
    DateTime? DueUtc = null, bool ExtensionUsed = false, string? EvidenceUrl = null, string? EvidenceImagePath = null,
    string? ReturnComment = null, string? Description = null, string? BlockedReason = null, DateTime? BlockedUtc = null);

public sealed record LinkSnapshot(Guid Id, Guid StudentId, WorkLinkKind Kind, string Url, DateTime UpdatedUtc, LinkCheckStatus CheckStatus, DateTime? CheckedUtc);

public sealed record ReviewSnapshot(int Round, ReviewDecision Decision, string Feedback, decimal? AverageScore, DateTime CreatedUtc, DateTime? SubmittedUtc);

public sealed record DelaySnapshot(Guid Id, Guid? SprintId, DelayReason Reason, string? Note, DateTime CreatedUtc);

public sealed record DeliverableSnapshot(string Title, SquadTaskStatus Status);

public sealed record DateChangeSnapshot(Guid Id, DateOnly CurrentEndDate, DateOnly ProposedEndDate, string Reason, DateTime CreatedUtc);

/// <param name="Unanswered">Group messages from students after the monitor last read or wrote in the chat.</param>
/// <param name="LastStudentMessageUtc">When a student last wrote in the group chat.</param>
/// <param name="LastSentByStudent">The last message of each student, for "last active".</param>
public sealed record ChatSnapshot(int Unanswered, DateTime? LastStudentMessageUtc, IReadOnlyDictionary<Guid, DateTime> LastSentByStudent);

/// <summary>Reads and writes of the mentor area. Snapshots only include squads the mentor monitors.</summary>
public interface IMentorAreaRepository
{
    /// <summary>The squads the mentor monitors, now and before (completed ones keep their former members).</summary>
    Task<IReadOnlyList<SquadSnapshot>> GetSquadsAsync(Guid mentorId, Guid? onlySquadId, CancellationToken cancellationToken);

    /// <summary>One squad whatever its monitor (for the admin); null when there is no such squad.</summary>
    Task<SquadSnapshot?> GetSquadAsync(Guid squadId, CancellationToken cancellationToken);

    /// <summary>Null when there is no such squad; otherwise its monitor (null when it has none).</summary>
    Task<(bool Exists, Guid? MonitorId)> GetMonitorAsync(Guid squadId, CancellationToken cancellationToken);

    Task<IReadOnlyList<StudentReview>> GetStudentReviewsAsync(Guid squadId, int? round, CancellationToken cancellationToken);
    Task<IReadOnlyList<StudentReview>> GetMentorStudentReviewsAsync(Guid mentorId, CancellationToken cancellationToken);
    Task<SquadReviewDraft?> GetDraftAsync(Guid squadId, Guid mentorId, CancellationToken cancellationToken);
    Task<IReadOnlyList<SquadReviewDraft>> GetDraftsAsync(Guid mentorId, CancellationToken cancellationToken);
    Task<Sprint?> GetActiveSprintAsync(Guid squadId, CancellationToken cancellationToken);
    Task<Sprint?> GetSprintAsync(Guid sprintId, CancellationToken cancellationToken);
    Task<IReadOnlyList<SquadWorkLink>> GetLinksAsync(Guid squadId, CancellationToken cancellationToken);
    Task<SprintDateChangeRequest?> GetDateChangeAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<DateChangeRowDto>> GetDateChangesAsync(RequestStatus? status, CancellationToken cancellationToken);
    Task<MentorReport?> GetReportAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<MentorReportDto>> GetReportsAsync(Guid? mentorId, bool? answered, CancellationToken cancellationToken);
    Task<IReadOnlyList<Guid>> GetCurrentMemberIdsAsync(Guid squadId, CancellationToken cancellationToken);

    /// <summary>The mentor's 1:1 and group sessions between the two times (not cancelled), with the student's name.</summary>
    Task<IReadOnlyList<SessionSnapshot>> GetSessionsAsync(Guid mentorId, DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken);

    /// <summary>The mentor's mentees (current), for the search.</summary>
    Task<IReadOnlyList<PersonRefDto>> GetMenteesAsync(Guid mentorId, CancellationToken cancellationToken);

    /// <summary>The newest report answers the mentor has not seen in the last <paramref name="sinceUtc"/>.</summary>
    Task<IReadOnlyList<MentorReportDto>> GetAnsweredReportsAsync(Guid mentorId, DateTime sinceUtc, CancellationToken cancellationToken);

    Task<string?> GetMentorNameAsync(Guid mentorId, CancellationToken cancellationToken);

    void Add(object entity);
}

public sealed record SessionSnapshot(Guid Id, Guid StudentId, string StudentName, MentorSessionType Type, DateTime StartsUtc);

/// <summary>Checks that a link opens (design M3 "Work links").</summary>
public interface ILinkChecker
{
    Task<LinkCheckStatus> CheckAsync(string url, CancellationToken cancellationToken);
}

/// <summary>The rules of the mentor area.</summary>
public static class MentorAreaRules
{
    /// <summary>"You have 3 days to review a submission; after that the Admin is reminded."</summary>
    public const int ReviewDays = 3;

    /// <summary>A member who moved no task and wrote nothing for this long gets the Inactive warning.</summary>
    public const int InactiveDays = 5;

    public static SprintSnapshot? ActiveSprint(SquadSnapshot squad) =>
        squad.Sprints.FirstOrDefault(s => s.Status == SprintStatus.Active) ?? squad.Sprints.OrderBy(s => s.EndDate).LastOrDefault();

    /// <summary>When the last member submitted, while the squad waits for the review.</summary>
    public static DateTime? SubmittedUtc(SquadSnapshot squad) =>
        squad.Status == ProjectStatus.InReview ? squad.Members.Max(m => m.SubmittedUtc) : null;

    public static DateTime? ReviewDueUtc(SquadSnapshot squad) => SubmittedUtc(squad)?.AddDays(ReviewDays);

    /// <summary>Working, WaitingForReview, Late, Completed or ChangesRequested (sent back and not submitted again).</summary>
    public static string State(SquadSnapshot squad, DateOnly today)
    {
        if (squad.Status == ProjectStatus.Completed) return "Completed";
        if (squad.Status == ProjectStatus.InReview) return "WaitingForReview";
        var sprint = ActiveSprint(squad);
        if (sprint is not null && (sprint.EndDate < today || squad.Delays.Any(d => d.SprintId == sprint.Id))) return "Late";
        if (squad.Reviews.OrderBy(r => r.CreatedUtc).LastOrDefault() is { Decision: ReviewDecision.ChangesRequested }) return "ChangesRequested";
        return "Working";
    }

    public static decimal Progress(SprintSnapshot? sprint)
    {
        if (sprint is null || sprint.Tasks.Count == 0) return 0;
        var total = sprint.Tasks.Sum(t => t.StoryPoints);
        var done = sprint.Tasks.Where(t => t.Status == SquadTaskStatus.Done).Sum(t => t.StoryPoints);
        return total == 0 ? 0 : Math.Round(100m * done / total, 0);
    }

    /// <summary>The member's last sign-in, task move, link change or chat message.</summary>
    public static DateTime? LastActiveUtc(SquadSnapshot squad, MemberSnapshot member)
    {
        var times = new List<DateTime?>
        {
            member.LastSeenUtc,
            member.SubmittedUtc,
            squad.Sprints.SelectMany(s => s.Tasks).Where(t => t.AssigneeId == member.StudentId).Max(t => (DateTime?)t.UpdatedUtc),
            squad.Links.Where(l => l.StudentId == member.StudentId).Max(l => (DateTime?)l.UpdatedUtc),
            squad.Chat.LastSentByStudent.TryGetValue(member.StudentId, out var sent) ? sent : null,
        };
        return times.Max();
    }

    /// <summary>When the member last moved one of their tasks, or joined if they never did.</summary>
    public static DateTime LastTaskMoveUtc(SquadSnapshot squad, MemberSnapshot member) =>
        squad.Sprints.SelectMany(s => s.Tasks).Where(t => t.AssigneeId == member.StudentId).Max(t => (DateTime?)t.UpdatedUtc) ?? member.JoinedUtc;

    /// <summary>Unfinished tasks of the member in a sprint that has ended.</summary>
    public static int OverdueTasks(SquadSnapshot squad, MemberSnapshot member, DateOnly today) =>
        squad.Sprints.Where(s => s.EndDate < today).SelectMany(s => s.Tasks)
            .Count(t => t.AssigneeId == member.StudentId && t.Status != SquadTaskStatus.Done);

    /// <summary>The member's warning while the squad works: Inactive (no task moved for 5 days) or Overdue tasks.</summary>
    public static MemberWarning? Warning(SquadSnapshot squad, MemberSnapshot member, DateTime nowUtc, DateOnly today)
    {
        if (squad.Status != ProjectStatus.InProgress) return null;
        var idleDays = (int)Math.Floor((nowUtc - LastTaskMoveUtc(squad, member)).TotalDays);
        if (idleDays >= InactiveDays && member.SubmittedUtc is null) return new MemberWarning("Inactive", idleDays, 0);
        var overdue = OverdueTasks(squad, member, today);
        return overdue > 0 ? new MemberWarning("Overdue", 0, overdue) : null;
    }

    public static IEnumerable<MemberSnapshot> Current(SquadSnapshot squad) => squad.Members;
}

/// <param name="Kind">Inactive or Overdue.</param>
public sealed record MemberWarning(string Kind, int IdleDays, int OverdueTasks);

public static class MentorAreaErrors
{
    public static readonly Error SquadNotFound = new("SQUAD_NOT_FOUND", "There is no such squad.", ErrorType.NotFound);
    public static readonly Error NotYourSquad = new("NOT_YOUR_SQUAD", "You do not monitor this squad.", ErrorType.Forbidden);
    public static readonly Error NotAMember = new("NOT_A_MEMBER", "This student is not in the squad.", ErrorType.NotFound);
    public static readonly Error ReviewsIncomplete = new(
        "REVIEWS_INCOMPLETE", "Score every student on all five criteria and mark their review done before you submit.", ErrorType.Conflict);
    public static readonly Error ReviewClosed = new("REVIEW_CLOSED", "This review round is already submitted.", ErrorType.Conflict);
    public static readonly Error NoActiveSprint = new("NO_ACTIVE_SPRINT", "The squad has no running sprint.", ErrorType.Conflict);
    public static readonly Error DateChangePending = new(
        "DATE_CHANGE_PENDING", "A date change for this squad already waits for the Admin.", ErrorType.Conflict);
    public static readonly Error DateChangeNotFound = new("DATE_CHANGE_NOT_FOUND", "There is no such date change request.", ErrorType.NotFound);
    public static readonly Error ReportNotFound = new("REPORT_NOT_FOUND", "There is no such report.", ErrorType.NotFound);
    public static readonly Error InvalidDate = new("INVALID_DATE", "Pick a date from today on, in the format yyyy-MM-dd.", ErrorType.Validation);
    public static readonly Error SquadCompleted = new("SQUAD_COMPLETED", "This squad's project is already completed.", ErrorType.Conflict);
}

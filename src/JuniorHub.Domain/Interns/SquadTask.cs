using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.People;

namespace JuniorHub.Domain.Interns;

/// <summary>A task in a sprint.</summary>
public sealed class SquadTask : Entity
{
    public Guid SprintId { get; set; }
    public Guid? AssigneeStudentId { get; set; }
    public Student? Assignee { get; private set; }
    public required string Title { get; set; }
    public string? Description { get; set; }
    public SquadTaskStatus Status { get; private set; } = SquadTaskStatus.ToDo;
    public int StoryPoints { get; set; }
    public int SortOrder { get; set; }
    public DateTime UpdatedUtc { get; set; }
    public DateTime? CompletedUtc { get; private set; }

    public const int EvidenceUrlMaxLength = 500;
    public const int ReturnCommentMaxLength = 1000;

    /// <summary>The deadline (decision of 2 Dec 2026): the end of the due day, UTC. Null for tasks written before deadlines.</summary>
    public DateTime? DueUtc { get; set; }

    /// <summary>The monitor gave this task its one extension.</summary>
    public bool ExtensionUsed { get; private set; }

    /// <summary>The link the student sent with the task to Review (a commit, a pull request, a Figma frame, a report).</summary>
    public string? EvidenceUrl { get; private set; }

    /// <summary>The screenshot sent with it, in the file store.</summary>
    public string? EvidenceImagePath { get; private set; }

    /// <summary>What the monitor asked for when they returned the task.</summary>
    public string? ReturnComment { get; private set; }

    /// <summary>How many times the monitor sent it back (phase F: the sprint history keeps it after approval clears the comment).</summary>
    public int ReturnCount { get; private set; }

    /// <summary>The end of a due day, the moment the task becomes late.</summary>
    public static DateTime EndOfDay(DateOnly day) => day.ToDateTime(new TimeOnly(23, 59, 59), DateTimeKind.Utc);

    /// <summary>Past its deadline and not yet sent to Review.</summary>
    public bool IsLate(DateTime nowUtc) => DueUtc is { } due && nowUtc > due && Status is SquadTaskStatus.ToDo or SquadTaskStatus.InProgress;

    public bool CanExtend(DateTime nowUtc) => IsLate(nowUtc) && !ExtensionUsed;

    /// <summary>The student sends the task to Review with a link and a screenshot.</summary>
    public void SubmitEvidence(string url, string imagePath, Guid actingStudentId, DateTime nowUtc)
    {
        if (AssigneeStudentId != actingStudentId)
            throw new DomainException("NOT_TASK_OWNER", "Only the assignee can send this task to review.");
        if (Status == SquadTaskStatus.Done) throw new DomainException("TASK_ALREADY_DONE", "This task is already approved.");
        if (IsLate(nowUtc)) throw new DomainException("TASK_LATE", "This task is past its deadline.");
        EvidenceUrl = url;
        EvidenceImagePath = imagePath;
        (BlockedReason, BlockedUtc) = (null, null);
        Status = SquadTaskStatus.Review;
        UpdatedUtc = nowUtc;
    }

    /// <summary>The monitor approves the work: the task is Done.</summary>
    public void Approve(DateTime nowUtc)
    {
        if (Status != SquadTaskStatus.Review) throw new DomainException("TASK_NOT_IN_REVIEW", "Only a task in Review can be approved.");
        Status = SquadTaskStatus.Done;
        ReturnComment = null;
        UpdatedUtc = nowUtc;
        CompletedUtc = nowUtc;
    }

    /// <summary>The monitor sends the task back with what to change.</summary>
    public void Return(string comment, DateTime nowUtc)
    {
        if (Status != SquadTaskStatus.Review) throw new DomainException("TASK_NOT_IN_REVIEW", "Only a task in Review can be returned.");
        Status = SquadTaskStatus.InProgress;
        ReturnComment = comment;
        ReturnCount++;
        UpdatedUtc = nowUtc;
    }

    // ---------- Phase D (decisions of 1 Dec 2026) ----------

    public const int BlockedReasonMaxLength = 500;

    /// <summary>The student pressed Blocked with what stops them; the monitor is told. Null when not blocked.</summary>
    public string? BlockedReason { get; private set; }
    public DateTime? BlockedUtc { get; private set; }

    /// <summary>The deadline reminders sent to the assignee: the day before and the day itself.</summary>
    public DateTime? DueSoonRemindedUtc { get; private set; }
    public DateTime? DueTodayRemindedUtc { get; private set; }

    public void Block(string reason, Guid actingStudentId, DateTime nowUtc)
    {
        if (AssigneeStudentId != actingStudentId) throw new DomainException("NOT_TASK_OWNER", "Only the assignee can mark this task blocked.");
        if (Status is SquadTaskStatus.Done or SquadTaskStatus.Review)
            throw new DomainException("TASK_NOT_OPEN", "Only a task in To Do or In progress can be blocked.");
        reason = reason.Trim();
        if (reason.Length is 0 or > BlockedReasonMaxLength)
            throw new DomainException("INVALID_BLOCK_REASON", $"Say what blocks you in 1 to {BlockedReasonMaxLength} characters.");
        BlockedReason = reason;
        BlockedUtc = nowUtc;
        UpdatedUtc = nowUtc;
    }

    /// <summary>The student, the monitor or the admin clears the block.</summary>
    public bool Unblock(DateTime nowUtc)
    {
        if (BlockedUtc is null) return false;
        (BlockedReason, BlockedUtc) = (null, null);
        UpdatedUtc = nowUtc;
        return true;
    }

    public void MarkDueSoonReminded(DateTime nowUtc) => DueSoonRemindedUtc ??= nowUtc;

    public void MarkDueTodayReminded(DateTime nowUtc)
    {
        DueSoonRemindedUtc ??= nowUtc;
        DueTodayRemindedUtc ??= nowUtc;
    }

    /// <summary>An approved leave moves the deadline later; the reminders are sent again for the new day.</summary>
    public void PushDeadline(int days, DateTime nowUtc)
    {
        if (DueUtc is not { } due || days <= 0) return;
        DueUtc = due.AddDays(days);
        (DueSoonRemindedUtc, DueTodayRemindedUtc) = (null, null);
        UpdatedUtc = nowUtc;
    }

    /// <summary>The monitor gives a late task a new deadline, once.</summary>
    public void Extend(DateTime newDueUtc, DateTime nowUtc)
    {
        if (ExtensionUsed) throw new DomainException("TASK_EXTENSION_USED", "This task was already extended once.");
        if (!IsLate(nowUtc)) throw new DomainException("TASK_NOT_LATE", "Only a late task can be extended.");
        DueUtc = newDueUtc;
        ExtensionUsed = true;
        (DueSoonRemindedUtc, DueTodayRemindedUtc) = (null, null);
        UpdatedUtc = nowUtc;
    }

    /// <summary>
    /// FR-INT-04: only the assignee may move the task. Since 21 Oct 2026 the board is dragged freely (for example
    /// To Do straight to Review, or back after a mistake); only staying in the same column is refused.
    /// Returns true when the task has just reached Done.
    /// </summary>
    public bool MoveTo(SquadTaskStatus target, Guid actingStudentId, DateTime nowUtc)
    {
        if (AssigneeStudentId != actingStudentId)
            throw new DomainException("NOT_TASK_OWNER", "Only the assignee can move this task.");
        if (target == Status || !Enum.IsDefined(target))
            throw new DomainException("INVALID_TRANSITION", $"A task cannot move from {Status} to {target}.");

        var wasDone = Status == SquadTaskStatus.Done;
        Status = target;
        UpdatedUtc = nowUtc;
        CompletedUtc = target == SquadTaskStatus.Done ? nowUtc : null;
        return target == SquadTaskStatus.Done && !wasDone;
    }

    /// <summary>Sets the starting status of seeded tasks. Not for student actions; use <see cref="MoveTo"/>.</summary>
    public void SeedStatus(SquadTaskStatus status, DateTime nowUtc)
    {
        Status = status;
        UpdatedUtc = nowUtc;
        CompletedUtc = status == SquadTaskStatus.Done ? nowUtc : null;
    }
}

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

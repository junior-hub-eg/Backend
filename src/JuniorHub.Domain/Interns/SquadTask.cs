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
    /// FR-INT-04: only the assignee may move the task, and only one step forward or back
    /// (ToDo ↔ InProgress ↔ Review ↔ Done). Returns true when the task has just reached Done.
    /// </summary>
    public bool MoveTo(SquadTaskStatus target, Guid actingStudentId, DateTime nowUtc)
    {
        if (AssigneeStudentId != actingStudentId)
            throw new DomainException("NOT_TASK_OWNER", "Only the assignee can move this task.");
        if (Math.Abs((int)target - (int)Status) != 1)
            throw new DomainException("INVALID_TRANSITION", $"A task cannot move from {Status} to {target}.");

        Status = target;
        UpdatedUtc = nowUtc;
        CompletedUtc = target == SquadTaskStatus.Done ? nowUtc : null;
        return target == SquadTaskStatus.Done;
    }

    /// <summary>Sets the starting status of seeded tasks. Not for student actions; use <see cref="MoveTo"/>.</summary>
    public void SeedStatus(SquadTaskStatus status, DateTime nowUtc)
    {
        Status = status;
        UpdatedUtc = nowUtc;
        CompletedUtc = status == SquadTaskStatus.Done ? nowUtc : null;
    }
}

using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.Interns;

/// <summary>A time-boxed period of squad work. One Active sprint per squad (DR-09).</summary>
public sealed class Sprint : Entity
{
    public Guid SquadId { get; set; }

    /// <summary>For example "Sprint 04".</summary>
    public required string Name { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public SprintStatus Status { get; set; }

    public ICollection<SquadTask> Tasks { get; } = new List<SquadTask>();

    /// <summary>BR-11, FR-INT-02: done tasks ÷ all tasks × 100, rounded to one decimal.</summary>
    public static decimal CalculateProgressPercent(int doneTasks, int totalTasks)
    {
        if (totalTasks < 0 || doneTasks < 0 || doneTasks > totalTasks) throw new ArgumentOutOfRangeException(nameof(doneTasks));
        return totalTasks == 0 ? 0m : Math.Round(doneTasks * 100m / totalTasks, 1, MidpointRounding.AwayFromZero);
    }
}

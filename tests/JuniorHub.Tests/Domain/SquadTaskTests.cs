using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;

namespace JuniorHub.Tests.Domain;

public sealed class SquadTaskTests
{
    private static readonly DateTime Now = new(2026, 10, 17, 9, 0, 0, DateTimeKind.Utc);
    private static readonly Guid Owner = Guid.NewGuid();

    private static SquadTask TaskIn(SquadTaskStatus status)
    {
        var task = new SquadTask { Title = "Build login", AssigneeStudentId = Owner };
        task.SeedStatus(status, Now);
        return task;
    }

    [Fact]
    public void Moving_from_review_to_done_completes_the_task()
    {
        var task = TaskIn(SquadTaskStatus.Review);

        var becameDone = task.MoveTo(SquadTaskStatus.Done, Owner, Now);

        Assert.True(becameDone);
        Assert.Equal(Now, task.CompletedUtc);
    }

    [Fact]
    public void Moving_back_from_done_clears_completion()
    {
        var task = TaskIn(SquadTaskStatus.Done);

        task.MoveTo(SquadTaskStatus.Review, Owner, Now);

        Assert.Null(task.CompletedUtc);
    }

    [Fact]
    public void Skipping_a_status_is_rejected()
    {
        var ex = Assert.Throws<DomainException>(() => TaskIn(SquadTaskStatus.ToDo).MoveTo(SquadTaskStatus.Review, Owner, Now));
        Assert.Equal("INVALID_TRANSITION", ex.Code);
    }

    [Fact]
    public void Only_the_assignee_can_move_the_task()
    {
        var ex = Assert.Throws<DomainException>(() => TaskIn(SquadTaskStatus.ToDo).MoveTo(SquadTaskStatus.InProgress, Guid.NewGuid(), Now));
        Assert.Equal("NOT_TASK_OWNER", ex.Code);
    }

    [Theory]
    [InlineData(5, 8, 62.5)]
    [InlineData(6, 8, 75.0)]
    [InlineData(1, 3, 33.3)]
    [InlineData(0, 0, 0.0)]
    public void Sprint_progress_is_done_over_total_to_one_decimal(int done, int total, double expected)
    {
        Assert.Equal((decimal)expected, Sprint.CalculateProgressPercent(done, total));
    }
}

using JuniorHub.Domain.Enums;
using JuniorHub.Domain.People;

namespace JuniorHub.Tests.Domain;

public sealed class PeopleTests
{
    private static readonly DateTime Now = new(2026, 10, 17, 9, 0, 0, DateTimeKind.Utc);

    private static Student NewStudent() => new(Guid.NewGuid(), Guid.NewGuid(), 9, "9A", Guid.NewGuid());

    [Fact]
    public void Awarding_xp_adds_to_the_total_and_returns_the_transaction()
    {
        var student = NewStudent();

        var first = student.AwardXp(XpReason.LessonPassed, Guid.NewGuid(), 40, Now);
        var second = student.AwardXp(XpReason.TaskDone, Guid.NewGuid(), 20, Now);

        Assert.Equal(60, student.TotalXp);
        Assert.Equal(student.TotalXp, first.Points + second.Points);
        Assert.Equal(student.Id, first.StudentId);
    }

    [Fact]
    public void The_streak_grows_on_consecutive_days_and_restarts_after_a_gap()
    {
        var student = NewStudent();
        var day = new DateOnly(2026, 10, 15);

        student.RecordLearningDay(day);
        student.RecordLearningDay(day);
        student.RecordLearningDay(day.AddDays(1));
        Assert.Equal(2, student.StreakDays);

        student.RecordLearningDay(day.AddDays(3));
        Assert.Equal(1, student.StreakDays);
    }

    [Fact]
    public void A_streak_is_shown_only_while_it_is_alive()
    {
        var student = NewStudent();
        var day = new DateOnly(2026, 10, 15);
        student.RecordLearningDay(day.AddDays(-1));
        student.RecordLearningDay(day);

        Assert.Equal(2, student.CurrentStreak(day));
        Assert.Equal(2, student.CurrentStreak(day.AddDays(1)));
        Assert.Equal(0, student.CurrentStreak(day.AddDays(2)));
        Assert.Equal(0, NewStudent().CurrentStreak(day));
    }

    [Fact]
    public void Five_failed_logins_lock_the_account_for_five_minutes()
    {
        var user = new User(Guid.NewGuid(), " Student@JuniorHub.Demo ", "hash", "Mohammed Yasser", Now);

        for (var i = 0; i < 4; i++) user.RecordFailedLogin(Now);
        Assert.False(user.IsLockedOut(Now));

        user.RecordFailedLogin(Now);
        Assert.True(user.IsLockedOut(Now.AddMinutes(4)));
        Assert.False(user.IsLockedOut(Now.AddMinutes(5)));
        Assert.Equal("student@juniorhub.demo", user.Email);
    }

    [Fact]
    public void A_successful_login_clears_failures()
    {
        var user = new User(Guid.NewGuid(), "a@b.c", "hash", "Name", Now);
        user.RecordFailedLogin(Now);

        user.RecordSuccessfulLogin(Now);

        Assert.Equal(0, user.FailedLoginCount);
        Assert.Equal(Now, user.LastLoginUtc);
    }
}

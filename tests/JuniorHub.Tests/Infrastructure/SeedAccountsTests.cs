using JuniorHub.Application.Common;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;
using JuniorHub.Infrastructure.Seeding;

namespace JuniorHub.Tests.Infrastructure;

public sealed class SeedAccountsTests
{
    private static readonly DateTime Now = new(2026, 10, 19, 9, 0, 0, DateTimeKind.Utc);

    private static DemoSeed SeedWith(params SeedAccount[] accounts)
    {
        var seed = DemoSeedBuilder.Build(SeedContent.Load(), new XpOptions(), "hash", Now);
        SeedAccounts.Add(seed, accounts, p => $"hash:{p}", new XpOptions(), Now);
        return seed;
    }

    [Fact]
    public void An_account_joins_the_demo_squad_with_its_own_tasks_and_no_track()
    {
        var seed = SeedWith(new SeedAccount { Email = " Team.Member@Example.com ", FullName = "Team Member", Password = "secret-1!" });

        var user = Assert.Single(seed.Users, u => u.Email == "team.member@example.com");
        Assert.Equal("hash:secret-1!", user.PasswordHash);
        var student = Assert.Single(seed.Students, s => s.Id == user.Id);
        Assert.Equal(9, student.Grade);
        Assert.Null(student.ActiveTrackId);

        var member = Assert.Single(seed.SquadMembers, m => m.StudentId == user.Id);
        Assert.Equal(seed.DemoSquadId, member.SquadId);
        Assert.Equal(SquadRole.UIUX, member.Role);

        var tasks = seed.SquadTasks.Where(t => t.AssigneeStudentId == user.Id).ToList();
        Assert.Equal([SquadTaskStatus.Done, SquadTaskStatus.Review, SquadTaskStatus.ToDo], tasks.Select(t => t.Status));
        Assert.Equal(20, student.TotalXp);
        Assert.Equal(student.TotalXp, seed.XpTransactions.Where(x => x.StudentId == user.Id).Sum(x => x.Points));
        // Task ids stay unique next to the seeded ones.
        Assert.Equal(seed.SquadTasks.Count, seed.SquadTasks.Select(t => t.Id).Distinct().Count());
    }

    [Fact]
    public void Accounts_without_a_password_and_seeded_emails_are_skipped()
    {
        var seed = SeedWith(
            new SeedAccount { Email = "no.password@example.com" },
            new SeedAccount { Email = "mohammed.yasser@juniorhub.demo", Password = "x" });

        Assert.DoesNotContain(seed.Users, u => u.Email == "no.password@example.com");
        Assert.Single(seed.Users, u => u.Email == "mohammed.yasser@juniorhub.demo");
        Assert.Equal(DemoSeedBuilder.Build(SeedContent.Load(), new XpOptions(), "hash", Now).Users.Count, seed.Users.Count);
    }
}

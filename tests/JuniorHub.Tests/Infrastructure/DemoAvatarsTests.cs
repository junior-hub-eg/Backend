using JuniorHub.Application.Abstractions;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;
using JuniorHub.Infrastructure.Persistence;
using JuniorHub.Infrastructure.Seeding;
using JuniorHub.Tests.Api;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace JuniorHub.Tests.Infrastructure;

/// <summary>Demo students have a gender and a smiling avatar of that gender (21 Oct 2026), so squads look right.</summary>
public sealed class DemoAvatarsTests
{
    private static string Prefix(Gender gender) => "/images/avatars/" + (gender == Gender.Male ? "boy-" : "girl-");

    [Fact]
    public async Task Every_active_demo_student_has_an_avatar_of_their_gender()
    {
        await using var factory = new ApiFactory();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();

        var students = await db.Students.Where(s => s.User.Email.EndsWith("@juniorhub.demo") && s.User.Status == UserStatus.Active).ToListAsync();
        Assert.NotEmpty(students);
        Assert.All(students, s =>
        {
            Assert.NotNull(s.Gender);
            Assert.StartsWith(Prefix(s.Gender!.Value), s.PhotoUrl);
        });
        // The characters are given in turn, so a squad does not show the same face five times.
        Assert.True(students.Select(s => s.PhotoUrl).Distinct().Count() >= 8);
    }

    [Fact]
    public async Task A_database_from_before_gets_the_missing_avatars_and_keeps_chosen_ones()
    {
        await using var factory = new ApiFactory();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();

        // Loaded before 21 Oct 2026: no gender and no avatar, except one student who picked an avatar.
        var students = await db.Students.Include(s => s.User).Where(s => s.User.Email.EndsWith("@juniorhub.demo") && s.Gender != null).ToListAsync();
        foreach (var s in students)
        {
            db.Entry(s).Property(x => x.Gender).CurrentValue = null;
            s.PhotoUrl = null;
        }
        var omar = students.Single(s => s.User.Email == "omar.khaled@juniorhub.demo");
        omar.PhotoUrl = "/images/avatars/boy-3-reading.webp";
        await db.SaveChangesAsync();

        var service = (DemoDataService)scope.ServiceProvider.GetRequiredService<IDemoDataService>();
        await service.FillDemoAvatarsAsync(CancellationToken.None);
        db.ChangeTracker.Clear();

        var after = await db.Students.Where(s => students.Select(x => x.Id).Contains(s.Id)).ToListAsync();
        Assert.All(after, s => Assert.StartsWith(Prefix(s.Gender!.Value), s.PhotoUrl));
        Assert.Equal("/images/avatars/boy-3-reading.webp", after.Single(s => s.Id == omar.Id).PhotoUrl);
    }
}

/// <summary>A database loaded before 21 Oct 2026 gets the new demo history at start-up, without touching what people did.</summary>
public sealed class DemoHistoryFillTests
{
    [Fact]
    public async Task Missing_history_is_added_once_and_live_rows_are_kept()
    {
        await using var factory = new ApiFactory();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
        var expected = new
        {
            Links = await db.SquadWorkLinks.CountAsync(),
            Reviews = await db.SquadReviews.CountAsync(),
            Sessions = await db.MentorSessions.CountAsync(),
            Applications = await db.JobApplications.CountAsync(),
            Certificates = await db.SimulationCertificates.CountAsync(),
            Squads = await db.Squads.CountAsync(),
        };
        var xpBefore = await db.Students.SumAsync(s => s.TotalXp);
        Assert.True(expected.Links > 0 && expected.Reviews > 0 && expected.Sessions > 0 && expected.Certificates > 0);

        // The older database: none of the new rows, and one of the new completed projects is missing.
        var newProject = await db.Squads.SingleAsync(q => q.ProjectTitle == "Weather Buddy");
        var sprintIds = await db.Sprints.Where(x => x.SquadId == newProject.Id).Select(x => x.Id).ToListAsync();
        db.SquadTasks.RemoveRange(await db.SquadTasks.Where(t => sprintIds.Contains(t.SprintId)).ToListAsync());
        db.Sprints.RemoveRange(await db.Sprints.Where(x => x.SquadId == newProject.Id).ToListAsync());
        db.SquadWorkLinks.RemoveRange(await db.SquadWorkLinks.ToListAsync());
        db.SquadReviews.RemoveRange(await db.SquadReviews.ToListAsync());
        db.SquadMembers.RemoveRange(await db.SquadMembers.Where(m => m.SquadId == newProject.Id).ToListAsync());
        db.Squads.RemoveRange(await db.Squads.Where(q => q.Id == newProject.Id).ToListAsync());
        db.MentorSessions.RemoveRange(await db.MentorSessions.ToListAsync());
        db.SimulationCertificates.RemoveRange(await db.SimulationCertificates.ToListAsync());
        db.SimulationAttempts.RemoveRange(await db.SimulationAttempts.ToListAsync());
        db.JobApplications.RemoveRange(await db.JobApplications.ToListAsync());
        var simulationXp = await db.XpTransactions.Where(x => x.Reason == XpReason.SimulationCompleted).ToListAsync();
        var removedXp = simulationXp.Sum(x => x.Points);
        db.XpTransactions.RemoveRange(simulationXp);
        foreach (var s in await db.Students.ToListAsync())
            db.Entry(s).Property(x => x.TotalXp).CurrentValue = s.TotalXp - simulationXp.Where(x => x.StudentId == s.Id).Sum(x => x.Points);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        // Meanwhile a student shared their own link live.
        var member = await db.SquadMembers.FirstAsync(m => m.LeftUtc == null && m.Role == SquadRole.Backend);
        db.SquadWorkLinks.Add(new SquadWorkLink(member.SquadId, member.StudentId, WorkLinkKind.GitHub, "https://github.com/someone/real-work", DateTime.UtcNow));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var service = (DemoDataService)scope.ServiceProvider.GetRequiredService<IDemoDataService>();
        await service.FillDemoHistoryAsync(CancellationToken.None);
        db.ChangeTracker.Clear();

        Assert.Equal(expected.Squads, await db.Squads.CountAsync());
        Assert.Equal(expected.Reviews, await db.SquadReviews.CountAsync());
        Assert.Equal(expected.Sessions, await db.MentorSessions.CountAsync());
        Assert.Equal(expected.Applications, await db.JobApplications.CountAsync());
        Assert.Equal(expected.Certificates, await db.SimulationCertificates.CountAsync());
        Assert.Equal(xpBefore, await db.Students.SumAsync(s => s.TotalXp));
        Assert.True(removedXp > 0);
        var mine = await db.SquadWorkLinks.Where(l => l.SquadId == member.SquadId && l.StudentId == member.StudentId).ToListAsync();
        Assert.Equal("https://github.com/someone/real-work", Assert.Single(mine).Url);

        // Running it again adds nothing.
        var links = await db.SquadWorkLinks.CountAsync();
        await service.FillDemoHistoryAsync(CancellationToken.None);
        Assert.Equal(links, await db.SquadWorkLinks.CountAsync());
        Assert.Equal(expected.Certificates, await db.SimulationCertificates.CountAsync());
    }
}

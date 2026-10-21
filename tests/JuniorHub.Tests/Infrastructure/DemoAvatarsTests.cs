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

/// <summary>Real accounts of team-accounts.json join their demo squad at start-up (21 Oct 2026).</summary>
public sealed class TeamAccountsTests
{
    private const string Email = "ayshakassem59@gmail.com";

    [Fact]
    public async Task A_student_alone_in_their_squad_joins_the_demo_squad_with_tasks_history_and_a_certificate()
    {
        await using var factory = new ApiFactory();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();

        // A self-registered Frontend student who formed a squad alone, without a gender saved.
        var frontend = await db.Tracks.SingleAsync(t => t.Code == "FRONTEND");
        var user = new JuniorHub.Domain.People.User(Guid.NewGuid(), Email, "hash", "Aysha Kassem", DateTime.UtcNow.AddDays(-5));
        var student = JuniorHub.Domain.People.Student.CreateIndependent(user.Id, Guid.NewGuid());
        student.SetActiveTrack(frontend.Id);
        var solo = new Squad { SchoolId = await db.Schools.Select(s => s.Id).FirstAsync(), Name = "Alone", ProjectTitle = "Solo", ProjectDescription = "Solo" };
        var sprint = new Sprint { SquadId = solo.Id, Name = "Sprint 01", StartDate = DateOnly.FromDateTime(DateTime.UtcNow), EndDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(13)), Status = SprintStatus.Active };
        db.AddRange(user, student, solo, sprint, new SquadMember { SquadId = solo.Id, StudentId = student.Id, Role = SquadRole.Frontend, JoinedUtc = DateTime.UtcNow });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var service = (DemoDataService)scope.ServiceProvider.GetRequiredService<IDemoDataService>();
        await service.PlaceTeamAccountsAsync(CancellationToken.None);
        await service.FixGendersAndAvatarsAsync(CancellationToken.None);
        await service.PlaceTeamAccountsAsync(CancellationToken.None); // a second start-up changes nothing
        db.ChangeTracker.Clear();

        var crafters = SeedIds.For("squad", "squad-40");
        var membership = await db.SquadMembers.SingleAsync(m => m.StudentId == student.Id && m.LeftUtc == null);
        Assert.Equal(crafters, membership.SquadId);
        Assert.Equal(SquadRole.Frontend, membership.Role);
        Assert.Equal(5, await db.SquadMembers.CountAsync(m => m.SquadId == crafters && m.LeftUtc == null));
        Assert.False(await db.Squads.AnyAsync(q => q.Id == solo.Id));
        var crafterSprints = await db.Sprints.Where(x => x.SquadId == crafters).Select(x => x.Id).ToListAsync();
        Assert.Equal(3, await db.SquadTasks.CountAsync(t => t.AssigneeStudentId == student.Id && crafterSprints.Contains(t.SprintId)));
        // Teammates have shared links; the completed project of the team now has her too, with her links.
        Assert.True(await db.SquadWorkLinks.AnyAsync(l => l.SquadId == crafters && l.StudentId != student.Id));
        var past = await db.SquadMembers.SingleAsync(m => m.StudentId == student.Id && m.LeftUtc != null);
        Assert.True(await db.SquadWorkLinks.AnyAsync(l => l.SquadId == past.SquadId && l.StudentId == student.Id));
        Assert.Single(await db.SimulationCertificates.Where(c => db.SimulationAttempts.Any(a => a.Id == c.SimulationAttemptId
            && db.JobApplications.Any(j => j.Id == a.JobApplicationId && j.StudentId == student.Id))).ToListAsync());

        var saved = await db.Students.SingleAsync(s => s.Id == student.Id);
        Assert.Equal(Gender.Female, saved.Gender);
        Assert.StartsWith("/images/avatars/girl-", saved.PhotoUrl);
        Assert.Equal(saved.TotalXp, await db.XpTransactions.Where(x => x.StudentId == student.Id).SumAsync(x => x.Points));
    }

    [Fact]
    public async Task Every_student_and_mentor_shows_an_avatar_of_their_gender_after_start_up()
    {
        await using var factory = new ApiFactory();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
        var service = (DemoDataService)scope.ServiceProvider.GetRequiredService<IDemoDataService>();

        // Start-up on a database that already has data runs every fill step.
        await service.UpdateExistingAsync(CancellationToken.None);
        await service.UpdateExistingAsync(CancellationToken.None);
        db.ChangeTracker.Clear();

        var students = await db.Students.Include(s => s.User).Where(s => s.User.Status == UserStatus.Active).ToListAsync();
        Assert.All(students.Where(s => s.Gender is not null), s =>
            Assert.StartsWith("/images/avatars/" + (s.Gender == Gender.Male ? "boy-" : "girl-"), s.PhotoUrl));
        var tarek = await db.Mentors.SingleAsync(m => m.FullName == "Tarek Mansour");
        var sara = await db.Mentors.SingleAsync(m => m.FullName == "Sara El-Masry");
        Assert.StartsWith("/images/avatars/mentors/man-", tarek.PhotoUrl);
        Assert.StartsWith("/images/avatars/mentors/woman-", sara.PhotoUrl);
        Assert.Equal(16, (await db.Mentors.Select(m => m.PhotoUrl).ToListAsync()).Distinct().Count());
    }
}

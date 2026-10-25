using System.Text.Json;
using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Domain.Enums;
using JuniorHub.Infrastructure.Persistence;
using JuniorHub.Infrastructure.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace JuniorHub.Tests.Api;

/// <summary>
/// The showcase data of the live server (26 Oct 2026): the demo school on a database that only has the catalog, and a full
/// workspace for a real mentor. Running it again adds nothing.
/// </summary>
public sealed class ShowcaseDataTests
{
    private const string RealMentorEmail = "real.mentor@example.com";
    private const string RealMentorPassword = "Mentor-password-1!";

    [Fact]
    public async Task A_real_mentor_gets_students_sessions_feedback_messages_and_squads()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var admin = await client.AdminTokenAsync();
        var created = await TracksApiTests.SendAsync(client, HttpMethod.Post, "/api/v1/admin/mentors", admin, new
        {
            fullName = "Real Mentor", email = RealMentorEmail, password = RealMentorPassword, title = "Frontend developer", trackCode = "FRONTEND",
        });
        Assert.True(created.IsSuccessStatusCode, await created.Content.ReadAsStringAsync());

        await FillAsync(factory, RealMentorEmail);
        var mentor = await client.LoginForTokenAsync(RealMentorEmail, RealMentorPassword);

        var home = await OkAsync(await client.GetAsync("/api/v1/monitor/home", mentor));
        Assert.Equal(6, home.GetProperty("totalStudents").GetInt32());
        Assert.True(home.GetProperty("upcomingSessionsWeek").GetInt32() + home.GetProperty("nextSessions").GetArrayLength() > 0);
        var sessions = (await OkAsync(await client.GetAsync("/api/v1/monitor/sessions", mentor))).EnumerateArray().ToList();
        Assert.Contains(sessions, s => s.GetProperty("status").GetString() == "Completed");
        Assert.Contains(sessions, s => s.GetProperty("status").GetString() == "NoShow");
        Assert.Contains(sessions, s => s.GetProperty("status").GetString() == "Upcoming");
        var feedback = await OkAsync(await client.GetAsync("/api/v1/monitor/feedback", mentor));
        Assert.True(feedback.GetProperty("totalReviews").GetInt32() > 0);
        var conversations = await OkAsync(await client.GetAsync("/api/v1/monitor/conversations", mentor));
        Assert.Contains(conversations.EnumerateArray(), c => c.GetProperty("unread").GetInt32() > 0);
        var squads = (await OkAsync(await client.GetAsync("/api/v1/monitor/squads", mentor))).EnumerateArray().ToList();
        Assert.Equal(3, squads.Count);
        Assert.Contains(squads, s => s.GetProperty("status").GetString() == "InReview");

        // The mentor's own profile is left as it was.
        var me = await OkAsync(await client.GetAsync("/api/v1/monitor/me", mentor));
        Assert.Equal(JsonValueKind.Null, me.GetProperty("meetingLink").ValueKind);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
        var before = await CountsAsync(db);
        await FillAsync(factory, RealMentorEmail);
        Assert.Equal(before, await CountsAsync(db));
    }

    private sealed class MigratingFactory : ApiFactory
    {
        protected override IEnumerable<KeyValuePair<string, string>> ExtraSettings => [new("Database:MigrateOnStartup", "true")];
    }

    [Fact]
    public async Task Migrate_on_startup_leaves_a_database_without_migrations_alone_and_the_site_starts()
    {
        // The in-memory test database has no migrations: the site must start and answer anyway.
        await using var factory = new MigratingFactory();
        var response = await factory.CreateApiClient().GetAsync("/health");
        Assert.True(response.IsSuccessStatusCode);
    }

    [Fact]
    public async Task The_demo_school_is_added_to_a_database_that_only_has_the_catalog_and_only_once()
    {
        var options = new DbContextOptionsBuilder<JuniorHubDbContext>().UseInMemoryDatabase($"jh-showcase-{Guid.NewGuid()}").Options;
        var seed = DemoSeedBuilder.Build(SeedContent.Load(), new XpOptions(), "hash", DateTime.UtcNow);
        await using (var catalog = new JuniorHubDbContext(options))
        {
            catalog.AddRange(seed.Tracks.Cast<object>().Concat(seed.TrackVideos).Concat(seed.TrackQuizQuestions).Concat(seed.Modules)
                .Concat(seed.Lessons).Concat(seed.LessonQuestions).Concat(seed.SchoolLessons).Concat(seed.Badges).Concat(seed.LessonLinks)
                .Concat(seed.Mentors).Concat(seed.JobPostings).Concat(seed.RecruitmentQuestions));
            await catalog.SaveChangesAsync();
        }

        await using var db = new JuniorHubDbContext(options);
        var service = Service(db, []);
        await service.AddDemoSchoolAsync(CancellationToken.None);

        Assert.Equal(seed.Students.Count, await db.Students.CountAsync());
        Assert.Equal(seed.Tracks.Count, await db.Tracks.CountAsync());
        Assert.Equal(seed.Mentors.Count, await db.Mentors.CountAsync());
        Assert.Equal(seed.Mentors.Count, await db.Users.CountAsync(u => u.Role == UserRole.Mentor));
        Assert.Equal(seed.Squads.Count, await db.Squads.CountAsync());

        var rows = (await db.ActivityEvents.CountAsync(), await db.MentorSessions.CountAsync(), await db.XpTransactions.CountAsync());
        await service.AddDemoSchoolAsync(CancellationToken.None);
        Assert.Equal(rows, (await db.ActivityEvents.CountAsync(), await db.MentorSessions.CountAsync(), await db.XpTransactions.CountAsync()));
    }

    [Fact]
    public async Task The_mentor_area_rows_are_added_to_a_demo_school_loaded_before_them_and_only_once()
    {
        var options = new DbContextOptionsBuilder<JuniorHubDbContext>().UseInMemoryDatabase($"jh-showcase-{Guid.NewGuid()}").Options;
        await using var db = new JuniorHubDbContext(options);
        var service = Service(db, []);
        await service.AddDemoSchoolAsync(CancellationToken.None);
        var full = (await db.SquadChatMessages.CountAsync(), await db.StudentReviews.CountAsync(), await db.ProjectDeliverables.CountAsync(),
            await db.Sprints.CountAsync(), await db.SquadTasks.CountAsync());

        // A school loaded before 26 Oct 2026 has none of them.
        db.SquadChatMessages.RemoveRange(db.SquadChatMessages);
        db.StudentReviews.RemoveRange(db.StudentReviews);
        db.ProjectDeliverables.RemoveRange(db.ProjectDeliverables);
        var earlier = await db.Sprints.Where(s => s.Name.StartsWith("Sprint 0") && s.Status == SprintStatus.Closed).ToListAsync();
        var earlierIds = earlier.Select(s => s.Id).ToList();
        db.SquadTasks.RemoveRange(db.SquadTasks.Where(t => earlierIds.Contains(t.SprintId)));
        db.Sprints.RemoveRange(earlier);
        foreach (var squad in db.Squads) squad.Goals = "";
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        await service.AddMentorAreaRowsAsync(CancellationToken.None);
        Assert.Equal(full, (await db.SquadChatMessages.CountAsync(), await db.StudentReviews.CountAsync(), await db.ProjectDeliverables.CountAsync(),
            await db.Sprints.CountAsync(), await db.SquadTasks.CountAsync()));
        Assert.DoesNotContain(await db.Squads.ToListAsync(), s => s.Goals == "");

        await service.AddMentorAreaRowsAsync(CancellationToken.None);
        Assert.Equal(full, (await db.SquadChatMessages.CountAsync(), await db.StudentReviews.CountAsync(), await db.ProjectDeliverables.CountAsync(),
            await db.Sprints.CountAsync(), await db.SquadTasks.CountAsync()));
    }

    private static async Task FillAsync(ApiFactory factory, string email)
    {
        using var scope = factory.Services.CreateScope();
        await Service(scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>(), [email],
            scope.ServiceProvider.GetRequiredService<IPasswordHasher>()).FillMentorAsync(email, CancellationToken.None);
    }

    private static ShowcaseDataService Service(JuniorHubDbContext db, List<string> emails, IPasswordHasher? hasher = null) =>
        new(db, hasher ?? new JuniorHub.Infrastructure.Security.PasswordHasher(), TimeProvider.System, Options.Create(new XpOptions()),
            Options.Create(new SeedOptions()), Options.Create(new ShowcaseOptions { Enabled = true, MentorEmails = emails }),
            NullLogger<ShowcaseDataService>.Instance);

    private static async Task<(int, int, int, int, int)> CountsAsync(JuniorHubDbContext db) =>
        (await db.MentorAssignments.CountAsync(), await db.MentorSessions.CountAsync(), await db.SessionFeedbacks.CountAsync(),
            await db.DirectMessages.CountAsync(), await db.MentorSlots.CountAsync());

    private static async Task<JsonElement> OkAsync(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return await response.JsonAsync();
    }
}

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

    [Fact]
    public async Task A_real_mentor_gets_notes_announcements_and_notifications_but_keeps_their_tracks_and_time_off()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var admin = await client.AdminTokenAsync();
        var created = await TracksApiTests.SendAsync(client, HttpMethod.Post, "/api/v1/admin/mentors", admin, new
        {
            fullName = "Real Mentor", email = RealMentorEmail, password = RealMentorPassword, title = "Frontend developer", trackCode = "FRONTEND",
        });
        Assert.True(created.IsSuccessStatusCode, await created.Content.ReadAsStringAsync());

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
        // First filled before the mentor was listed, as on the live server: the squads given to them then get their own rows.
        await Service(db, [], scope.ServiceProvider.GetRequiredService<IPasswordHasher>()).FillAsync();
        await Service(db, [RealMentorEmail], scope.ServiceProvider.GetRequiredService<IPasswordHasher>()).FillAsync();
        var mentorId = await db.Users.Where(u => u.Email == RealMentorEmail).Select(u => u.Id).SingleAsync();

        Assert.True(await db.MentorStudentNotes.AnyAsync(n => n.MentorId == mentorId));
        Assert.True(await db.MentorAnnouncements.AnyAsync(a => a.MentorId == mentorId && a.SentUtc != null));
        Assert.True(await db.Notifications.AnyAsync(n => n.RecipientId == mentorId));
        Assert.True(await db.SquadReviewDrafts.AnyAsync(d => d.MentorId == mentorId));
        Assert.True(await db.MentorReports.AnyAsync(r => r.MentorId == mentorId));
        Assert.True(await db.SprintDateChangeRequests.AnyAsync(r => r.MentorId == mentorId && r.Status == RequestStatus.Pending));
        Assert.False(await db.MentorTimeOffs.AnyAsync(t => t.MentorId == mentorId));
        Assert.False(await db.MentorTrackRequests.AnyAsync(r => r.MentorId == mentorId));
        var demo = await db.Users.Where(u => u.Email.EndsWith("@" + DemoSeedBuilder.EmailDomain)).Select(u => u.Id).ToListAsync();
        Assert.All(await db.MentorStudentNotes.Where(n => n.MentorId == mentorId).ToListAsync(), n => Assert.Contains(n.StudentId, demo));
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

    [Fact]
    public async Task The_extra_schools_get_their_students_squads_and_history_once()
    {
        var options = new DbContextOptionsBuilder<JuniorHubDbContext>().UseInMemoryDatabase($"jh-showcase-{Guid.NewGuid()}").Options;
        await using var db = new JuniorHubDbContext(options);
        var service = Service(db, []);
        await service.AddDemoSchoolAsync(CancellationToken.None);
        await service.AddExtraSchoolsAsync(CancellationToken.None);

        Assert.Equal(1 + ExtraSchools.Schools.Length, await db.Schools.CountAsync());
        foreach (var spec in ExtraSchools.Schools)
        {
            var id = SeedIds.For("school", spec.Key);
            Assert.Equal(spec.Students + 4, await db.Students.CountAsync(s => s.SchoolId == id));
            Assert.True(await db.Squads.CountAsync(q => q.SchoolId == id) >= 10);
            Assert.True(await db.Squads.AnyAsync(q => q.SchoolId == id && q.ProjectStatus == ProjectStatus.InReview));
            Assert.True(await db.Squads.AnyAsync(q => q.SchoolId == id && q.ProjectStatus == ProjectStatus.Completed));
        }
        var emails = await db.Users.Select(u => u.Email).ToListAsync();
        Assert.Equal(emails.Count, emails.Distinct().Count());
        var codes = await db.ActivationInvites.Select(i => i.Code).ToListAsync();
        Assert.Equal(codes.Count, codes.Distinct().Count());
        var oneToOne = await db.MentorSessions.Where(s => s.Type == MentorSessionType.OneToOne).Select(s => new { s.MentorId, s.StartsUtc }).ToListAsync();
        Assert.Equal(oneToOne.Count, oneToOne.Distinct().Count());

        var before = await AllCountsAsync(db);
        await service.AddExtraSchoolsAsync(CancellationToken.None);
        Assert.Equal(before, await AllCountsAsync(db));
    }

    [Fact]
    public async Task The_whole_showcase_fills_every_table_and_adds_nothing_the_second_time()
    {
        var options = new DbContextOptionsBuilder<JuniorHubDbContext>().UseInMemoryDatabase($"jh-showcase-{Guid.NewGuid()}").Options;
        await using (var setup = new JuniorHubDbContext(options))
        {
            setup.Users.Add(JuniorHub.Domain.People.User.CreateAdmin(Guid.NewGuid(), "admin@example.com", "hash", "Admin", DateTime.UtcNow.AddDays(-100)));
            await setup.SaveChangesAsync();
        }
        await using var db = new JuniorHubDbContext(options);
        await Service(db, []).FillAsync();
        Assert.Equal(1 + ExtraSchools.Schools.Length, await db.Schools.CountAsync());

        string[] empty = [.. (await AllCountsAsync(db)).Where(c => c.Value == 0).Select(c => c.Key)];
        // Rows only people make (sign-in tokens, codes, chat reads, the assistant, exports), and the roles the migrations add.
        string[] madeByPeople =
        [
            "Role", "RolePermission", "StoredRefreshToken", "StoredOneTimeCode", "SquadChatRead", "AssistantConversation", "AssistantMessage", "ReportExport",
            "MentorNotificationSettings", "GrammarExercise", "AdminAuditEntry", "LoginAttempt", "ReportSchedule", "ChatAttachment", "ChatReport",
            // The XP rulebook is added at start-up (XpRuleSeed), not by the showcase.
            "XpRule",
        ];
        Assert.Empty(empty.Except(madeByPeople));

        var before = await AllCountsAsync(db);
        await Service(db, []).FillAsync();
        Assert.Equal(before, await AllCountsAsync(db));
    }

    /// <summary>The number of rows of every entity in the model, by name.</summary>
    private static async Task<Dictionary<string, int>> AllCountsAsync(JuniorHubDbContext db)
    {
        db.ChangeTracker.Clear();
        var count = typeof(ShowcaseDataTests).GetMethod(nameof(CountOfAsync), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
        var result = new Dictionary<string, int>();
        foreach (var type in db.Model.GetEntityTypes().Where(t => !t.IsOwned() && t.FindPrimaryKey() is not null && !t.HasSharedClrType))
            result[type.ClrType.Name] = await (Task<int>)count.MakeGenericMethod(type.ClrType).Invoke(null, [db])!;
        return result;
    }

    private static Task<int> CountOfAsync<T>(JuniorHubDbContext db) where T : class => db.Set<T>().CountAsync();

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

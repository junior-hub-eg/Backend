using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using JuniorHub.Application.Common;
using JuniorHub.Domain.Enums;
using JuniorHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace JuniorHub.Tests.Api;

/// <summary>Rewards &amp; gamification managed by the admin (26 Oct 2026): XP rules, badges, leaderboards and the ledger.</summary>
public sealed class AdminRewardsApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateApiClient();

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string path, string token, object? body = null) =>
        TracksApiTests.SendAsync(client, method, path, token, body);

    private static async Task<JsonElement> OkAsync(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return await response.JsonAsync();
    }

    private static Guid DemoStudentId(ApiFactory f)
    {
        using var scope = f.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
        return db.Users.Single(u => u.Email == ApiFactory.DemoEmail).Id;
    }

    /// <summary>The monitor approves the demo student's "Build the sign-up form" task (seeded in Review); returns the XP awarded.</summary>
    private static async Task<int> ApproveSignupTaskAsync(ApiFactory factory, HttpClient client, string token)
    {
        var taskId = (await InternTaskFlow.MyTasksAsync(client, token))
            .Single(t => t.GetProperty("title").GetString() == "Build the sign-up form").GetProperty("id").GetGuid();
        var monitor = await InternTaskFlow.MonitorTokenAsync(factory, client, (await InternTaskFlow.SquadAsync(client, token)).MonitorId);
        return (await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/tasks/{taskId}/approve", monitor))).GetProperty("xpAwarded").GetInt32();
    }

    private static Task<HttpResponseMessage> PutRuleAsync(HttpClient client, string admin, string reason, int points, int? dailyLimit = null, bool isActive = true) =>
        SendAsync(client, HttpMethod.Put, $"/api/v1/admin/xp-rules/{reason}", admin, new { points, dailyLimit, isActive });

    [Fact]
    public async Task Rules_are_listed_with_the_default_amounts()
    {
        var admin = await _client.AdminTokenAsync();

        var rules = (await OkAsync(await _client.GetAsync("/api/v1/admin/xp-rules", admin))).EnumerateArray().ToList();

        var defaults = new XpOptions();
        Assert.Equal(XpDefaults.RuledReasons.Count, rules.Count);
        Assert.DoesNotContain(rules, r => r.GetProperty("reason").GetString() == "BadgeBonus");
        var taskDone = rules.Single(r => r.GetProperty("reason").GetString() == "TaskDone");
        Assert.Equal(defaults.TaskDone, taskDone.GetProperty("points").GetInt32());
        Assert.Equal(defaults.TaskDone, taskDone.GetProperty("defaultPoints").GetInt32());
        Assert.True(taskDone.GetProperty("isActive").GetBoolean());
        Assert.Equal(JsonValueKind.Null, taskDone.GetProperty("dailyLimit").ValueKind);
        Assert.Equal(defaults.LessonPassed, rules.Single(r => r.GetProperty("reason").GetString() == "LessonPassed").GetProperty("points").GetInt32());
    }

    [Fact]
    public async Task Changing_a_rules_points_changes_the_xp_awarded_next_time()
    {
        await using var own = new ApiFactory();
        var client = own.CreateApiClient();
        var admin = await client.AdminTokenAsync();
        var updated = await OkAsync(await PutRuleAsync(client, admin, "TaskDone", 35));
        Assert.Equal(35, updated.GetProperty("points").GetInt32());

        var student = await client.LoginWithTrackAsync();
        Assert.Equal(35, await ApproveSignupTaskAsync(own, client, student));

        var ledger = await OkAsync(await client.GetAsync($"/api/v1/admin/rewards/ledger?studentId={DemoStudentId(own)}&reason=TaskDone&pageSize=1", admin));
        var newest = ledger.GetProperty("items")[0];
        Assert.Equal(35, newest.GetProperty("points").GetInt32());
        Assert.Equal("Mohammed Yasser", newest.GetProperty("studentName").GetString());
    }

    [Fact]
    public async Task An_inactive_rule_awards_nothing()
    {
        await using var own = new ApiFactory();
        var client = own.CreateApiClient();
        var admin = await client.AdminTokenAsync();
        await OkAsync(await PutRuleAsync(client, admin, "TaskDone", 20, isActive: false));

        var student = await client.LoginWithTrackAsync();
        var before = (await (await client.GetAsync("/api/v1/hub", student)).JsonAsync()).GetProperty("totalXp").GetInt32();
        Assert.Equal(0, await ApproveSignupTaskAsync(own, client, student));
        var after = (await (await client.GetAsync("/api/v1/hub", student)).JsonAsync()).GetProperty("totalXp").GetInt32();
        Assert.Equal(before, after);
    }

    [Fact]
    public async Task The_daily_limit_stops_awards_once_reached()
    {
        await using var own = new ApiFactory();
        var client = own.CreateApiClient();
        var admin = await client.AdminTokenAsync();
        var studentId = DemoStudentId(own);
        int today;
        using (var scope = own.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
            var dayStart = SchoolCalendar.ToUtc(SchoolCalendar.Today(TimeProvider.System), TimeOnly.MinValue);
            today = await db.XpTransactions.CountAsync(t => t.StudentId == studentId && t.Reason == XpReason.TaskDone && t.CreatedUtc >= dayStart);
        }

        // Limit already reached today: no XP.
        if (today > 0) await OkAsync(await PutRuleAsync(client, admin, "TaskDone", 20, dailyLimit: today));
        else
        {
            // Nothing today yet: a limit of one, used up by an award added directly.
            await OkAsync(await PutRuleAsync(client, admin, "TaskDone", 20, dailyLimit: 1));
            using var scope = own.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
            var s = await db.Students.SingleAsync(x => x.Id == studentId);
            db.XpTransactions.Add(s.AwardXp(XpReason.TaskDone, Guid.NewGuid(), 20, DateTime.UtcNow));
            await db.SaveChangesAsync();
            today = 1;
        }
        var student = await client.LoginWithTrackAsync();
        Assert.Equal(0, await ApproveSignupTaskAsync(own, client, student));

        // One more allowed: the next approved task earns its XP.
        await OkAsync(await PutRuleAsync(client, admin, "TaskDone", 20, dailyLimit: today + 1));
        var (squadId, me, monitorId) = await InternTaskFlow.SquadAsync(client, student);
        var monitor = await InternTaskFlow.MonitorTokenAsync(own, client, monitorId);
        var next = (await (await InternTaskFlow.AddTaskAsync(client, monitor, squadId, me, "Polish the form")).JsonAsync()).GetProperty("id").GetGuid();
        (await InternTaskFlow.EvidenceAsync(client, student, next, "https://github.com/x/y/pull/9")).EnsureSuccessStatusCode();
        var approved = await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/tasks/{next}/approve", monitor));
        Assert.Equal(20, approved.GetProperty("xpAwarded").GetInt32());
    }

    [Fact]
    public async Task Rule_updates_are_validated()
    {
        var admin = await _client.AdminTokenAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await PutRuleAsync(_client, admin, "Nope", 10)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PutRuleAsync(_client, admin, "BadgeBonus", 10)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PutRuleAsync(_client, admin, "TaskDone", -1)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PutRuleAsync(_client, admin, "TaskDone", 10, dailyLimit: 0)).StatusCode);
    }

    [Fact]
    public async Task Badges_can_be_created_edited_awarded_once_and_deactivated()
    {
        await using var own = new ApiFactory();
        var client = own.CreateApiClient();
        var admin = await client.AdminTokenAsync();
        var studentId = DemoStudentId(own);

        var created = await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/admin/badges", admin,
            new { name = "Bug Hunter", description = "Found ten bugs", type = "Track", rarity = "Epic", iconKey = "bug", xpBonus = 15 }));
        var id = created.GetProperty("id").GetGuid();
        Assert.Equal("Epic", created.GetProperty("rarity").GetString());
        Assert.Equal(0, created.GetProperty("holders").GetInt32());
        Assert.True(created.GetProperty("isActive").GetBoolean());

        var edited = await OkAsync(await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/badges/{id}", admin,
            new { name = "Bug Slayer", description = "Found ten bugs", rarity = "Legendary", xpBonus = 25 }));
        Assert.Equal("Bug Slayer", edited.GetProperty("name").GetString());
        Assert.Equal("Legendary", edited.GetProperty("rarity").GetString());
        Assert.Equal(25, edited.GetProperty("xpBonus").GetInt32());

        var student = await client.LoginWithTrackAsync();
        var before = (await (await client.GetAsync("/api/v1/hub", student)).JsonAsync()).GetProperty("totalXp").GetInt32();
        var first = await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/badges/{id}/award", admin, new { studentId }));
        Assert.True(first.GetProperty("awarded").GetBoolean());
        Assert.Equal(25, first.GetProperty("xpAwarded").GetInt32());
        var again = await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/badges/{id}/award", admin, new { studentId }));
        Assert.False(again.GetProperty("awarded").GetBoolean());
        Assert.Equal(0, again.GetProperty("xpAwarded").GetInt32());
        var after = (await (await client.GetAsync("/api/v1/hub", student)).JsonAsync()).GetProperty("totalXp").GetInt32();
        Assert.Equal(before + 25, after);

        var badges = (await OkAsync(await client.GetAsync("/api/v1/admin/badges", admin))).EnumerateArray().ToList();
        Assert.Equal(1, badges.Single(b => b.GetProperty("id").GetGuid() == id).GetProperty("holders").GetInt32());

        // Held by a student: delete only deactivates; an inactive badge cannot be awarded.
        var deleted = await OkAsync(await SendAsync(client, HttpMethod.Delete, $"/api/v1/admin/badges/{id}", admin));
        Assert.False(deleted.GetProperty("deleted").GetBoolean());
        Assert.False(deleted.GetProperty("badge").GetProperty("isActive").GetBoolean());
        var other = await OkAsync(await client.GetAsync("/api/v1/admin/rewards/leaderboard/students?top=2", admin));
        var otherId = other.EnumerateArray().Select(s => s.GetProperty("studentId").GetGuid()).First(s => s != studentId);
        var inactive = await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/badges/{id}/award", admin, new { studentId = otherId });
        Assert.Equal(HttpStatusCode.Conflict, inactive.StatusCode);

        // Nobody holds it: delete removes it.
        var spare = (await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/admin/badges", admin, new { name = "Spare" }))).GetProperty("id").GetGuid();
        Assert.True((await OkAsync(await SendAsync(client, HttpMethod.Delete, $"/api/v1/admin/badges/{spare}", admin))).GetProperty("deleted").GetBoolean());

        Assert.Equal(HttpStatusCode.BadRequest,
            (await SendAsync(client, HttpMethod.Post, "/api/v1/admin/badges", admin, new { name = "" })).StatusCode);
    }

    [Fact]
    public async Task Leaderboards_are_ordered_by_xp()
    {
        var admin = await _client.AdminTokenAsync();

        var students = (await OkAsync(await _client.GetAsync("/api/v1/admin/rewards/leaderboard/students?top=5", admin))).EnumerateArray().ToList();
        Assert.InRange(students.Count, 2, 5);
        var xp = students.Select(s => s.GetProperty("totalXp").GetInt32()).ToList();
        Assert.Equal(xp.OrderByDescending(x => x), xp);
        Assert.Equal([1, 2], students.Take(2).Select(s => s.GetProperty("rank").GetInt32()));

        var squads = (await OkAsync(await _client.GetAsync("/api/v1/admin/rewards/leaderboard/squads", admin))).EnumerateArray().ToList();
        Assert.NotEmpty(squads);
        var squadXp = squads.Select(s => s.GetProperty("totalXp").GetInt32()).ToList();
        Assert.Equal(squadXp.OrderByDescending(x => x), squadXp);
        Assert.All(squads, s => Assert.True(s.GetProperty("members").GetInt32() > 0));

        var testing = (await OkAsync(await _client.GetAsync("/api/v1/admin/rewards/leaderboard/students?trackCode=testing&top=100", admin))).EnumerateArray().ToList();
        Assert.True(testing.Count <= 100);
    }

    [Fact]
    public async Task The_ledger_is_paged_newest_first_and_exports_csv()
    {
        var admin = await _client.AdminTokenAsync();

        var page1 = await OkAsync(await _client.GetAsync("/api/v1/admin/rewards/ledger?page=1&pageSize=5", admin));
        var page2 = await OkAsync(await _client.GetAsync("/api/v1/admin/rewards/ledger?page=2&pageSize=5", admin));
        Assert.Equal(5, page1.GetProperty("items").GetArrayLength());
        Assert.True(page1.GetProperty("total").GetInt32() > 5);
        var times = page1.GetProperty("items").EnumerateArray().Concat(page2.GetProperty("items").EnumerateArray())
            .Select(i => i.GetProperty("createdUtc").GetDateTime()).ToList();
        Assert.Equal(times.OrderByDescending(t => t), times);
        Assert.Empty(page1.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid())
            .Intersect(page2.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid())));

        var csv = await _client.GetAsync("/api/v1/admin/rewards/ledger/export", admin);
        Assert.Equal(HttpStatusCode.OK, csv.StatusCode);
        Assert.Equal("text/csv", csv.Content.Headers.ContentType?.MediaType);
        var text = await csv.Content.ReadAsStringAsync();
        Assert.Contains("Student,Student id,Reason,Points", text);

        var overview = await OkAsync(await _client.GetAsync("/api/v1/admin/rewards/overview", admin));
        Assert.True(overview.GetProperty("xpAwarded").GetInt64() > 0);
        Assert.True(overview.GetProperty("studentsWithXp").GetInt32() > 0);
        Assert.True(overview.GetProperty("activeBadges").GetInt32() > 0);
    }

    [Theory]
    [InlineData("/api/v1/admin/rewards/overview")]
    [InlineData("/api/v1/admin/rewards/ledger")]
    [InlineData("/api/v1/admin/badges")]
    [InlineData("/api/v1/admin/xp-rules")]
    public async Task Students_cannot_use_the_rewards_admin(string path)
    {
        var student = await _client.LoginWithTrackAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync(path, student)).StatusCode);
    }
}

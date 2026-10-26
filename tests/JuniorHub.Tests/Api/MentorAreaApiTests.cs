using System.Net;
using System.Text.Json;
using JuniorHub.Application.MentorArea;
using JuniorHub.Domain.Enums;
using JuniorHub.Infrastructure.Persistence;
using JuniorHub.Infrastructure.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

/// <summary>
/// The mentor area (design of 26 Oct 2026): Overview, My squads, squad detail, the review sheet, the Reviews page, the
/// squad chat and the header actions, with the admin's side of date changes and reports. The seed's Wedding Planners
/// wait for a second review round after a first one asked for changes.
/// </summary>
public sealed class MentorAreaApiTests
{
    private static readonly Guid Wedding = SeedIds.For("squad", "squad-52");
    private static readonly Guid Fitness = SeedIds.For("squad", "squad-51");
    private static readonly Guid DataWizards = SeedIds.For("squad", "squad-53");

    /// <summary>Answers every link check with "reachable", so the tests never go to the internet.</summary>
    private sealed class ReachableChecker : ILinkChecker
    {
        public Task<LinkCheckStatus> CheckAsync(string url, CancellationToken cancellationToken) =>
            Task.FromResult(url.Contains("figma") ? LinkCheckStatus.Expired : LinkCheckStatus.Reachable);
    }

    private sealed class Factory : ApiFactory
    {
        protected override void ConfigureTestServices(IServiceCollection services)
        {
            services.RemoveAll<ILinkChecker>();
            services.AddSingleton<ILinkChecker, ReachableChecker>();
        }
    }

    private static async Task<(Guid MentorId, string Token)> MonitorOfAsync(ApiFactory factory, HttpClient client, Guid squadId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
        var monitor = await db.Squads.Where(s => s.Id == squadId).Select(s => s.MonitorId!.Value).SingleAsync();
        var email = await db.Users.Where(u => u.Id == monitor).Select(u => u.Email).SingleAsync();
        return (monitor, await client.LoginForTokenAsync(email));
    }

    private static async Task<string> OtherMentorTokenAsync(ApiFactory factory, HttpClient client, Guid notThis)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
        var email = await db.Users.Where(u => u.Role == UserRole.Mentor && u.Id != notThis && !db.Squads.Any(s => s.Id == Wedding && s.MonitorId == u.Id))
            .OrderBy(u => u.Email).Select(u => u.Email).FirstAsync();
        return await client.LoginForTokenAsync(email);
    }

    private static async Task<JsonElement> OkAsync(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return await response.JsonAsync();
    }

    private static async Task AssertErrorAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(code, (await response.JsonAsync()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task My_squads_and_the_overview_show_state_deadlines_and_what_needs_action()
    {
        await using var factory = new Factory();
        var client = factory.CreateApiClient();
        var (_, token) = await MonitorOfAsync(factory, client, Wedding);

        var rows = (await OkAsync(await client.GetAsync("/api/v1/monitor/squad-list", token))).EnumerateArray().ToList();
        var wedding = rows.Single(r => r.GetProperty("id").GetGuid() == Wedding);
        Assert.Equal("WaitingForReview", wedding.GetProperty("state").GetString());
        Assert.Equal("Intermediate", wedding.GetProperty("level").GetString());
        Assert.Equal(wedding.GetProperty("memberCount").GetInt32(), wedding.GetProperty("submittedCount").GetInt32());
        var due = wedding.GetProperty("reviewDueUtc").GetDateTime();
        Assert.InRange((due - DateTime.UtcNow).TotalHours, 0, 24); // due in about five hours
        Assert.Equal("Sprint 04", wedding.GetProperty("sprintName").GetString());

        var overview = await OkAsync(await client.GetAsync("/api/v1/monitor/overview", token));
        var stats = overview.GetProperty("stats");
        Assert.Equal(rows.Count(r => r.GetProperty("isCurrent").GetBoolean()), stats.GetProperty("squads").GetInt32());
        Assert.True(stats.GetProperty("waiting").GetInt32() >= 1);
        Assert.True(stats.GetProperty("dueSoon").GetInt32() >= 1);
        Assert.Contains(overview.GetProperty("needsAction").EnumerateArray(),
            a => a.GetProperty("kind").GetString() == "Submitted" && a.GetProperty("squadId").GetGuid() == Wedding);
        Assert.Contains(overview.GetProperty("thisWeek").EnumerateArray(), e => e.GetProperty("kind").GetString() == "ReviewDue");

        var badges = await OkAsync(await client.GetAsync("/api/v1/monitor/badges", token));
        Assert.Equal(stats.GetProperty("waiting").GetInt32(), badges.GetProperty("waitingReviews").GetInt32());

        var search = await OkAsync(await client.GetAsync("/api/v1/monitor/search?q=wedd", token));
        Assert.Contains(search.GetProperty("squads").EnumerateArray(), s => s.GetProperty("id").GetGuid() == Wedding);
    }

    [Fact]
    public async Task The_admin_reads_any_squad_as_its_monitor_sees_it_with_every_sprint_board()
    {
        await using var factory = new Factory();
        var client = factory.CreateApiClient();
        var (_, monitor) = await MonitorOfAsync(factory, client, Wedding);
        var admin = await client.AdminTokenAsync();

        var mentorView = await OkAsync(await client.GetAsync($"/api/v1/monitor/squads/{Wedding}/detail", monitor));
        var adminView = await OkAsync(await client.GetAsync($"/api/v1/admin/squads/{Wedding}/monitor-detail", admin));
        Assert.Equal(mentorView.GetProperty("sprints").GetRawText(), adminView.GetProperty("sprints").GetRawText());
        Assert.Equal(mentorView.GetProperty("board").GetRawText(), adminView.GetProperty("board").GetRawText());
        Assert.Equal(mentorView.GetProperty("members").GetArrayLength(), adminView.GetProperty("members").GetArrayLength());
        var sprintIds = adminView.GetProperty("sprints").EnumerateArray().Select(s => s.GetProperty("id").GetGuid()).ToHashSet();
        Assert.All(adminView.GetProperty("board").EnumerateArray(), t => Assert.Contains(t.GetProperty("sprintId").GetGuid(), sprintIds));

        // A squad with no monitor yet still opens for the admin.
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
            (await db.Squads.SingleAsync(s => s.Id == Fitness)).MonitorId = null;
            await db.SaveChangesAsync();
        }
        var unmonitored = await OkAsync(await client.GetAsync($"/api/v1/admin/squads/{Fitness}/monitor-detail", admin));
        Assert.Equal(JsonValueKind.Null, unmonitored.GetProperty("info").GetProperty("monitorName").ValueKind);
        Assert.NotEmpty(unmonitored.GetProperty("sprints").EnumerateArray());

        await AssertErrorAsync(await client.GetAsync($"/api/v1/admin/squads/{Guid.NewGuid()}/monitor-detail", admin), HttpStatusCode.NotFound, "SQUAD_NOT_FOUND");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/v1/admin/squads/{Wedding}/monitor-detail", monitor)).StatusCode);
    }

    [Fact]
    public async Task The_squad_detail_has_members_project_board_links_reviews_and_another_monitor_is_refused()
    {
        await using var factory = new Factory();
        var client = factory.CreateApiClient();
        var (mentorId, token) = await MonitorOfAsync(factory, client, Wedding);

        var detail = await OkAsync(await client.GetAsync($"/api/v1/monitor/squads/{Wedding}/detail", token));
        Assert.True(detail.GetProperty("members").GetArrayLength() >= 5);
        Assert.Equal(4, detail.GetProperty("goals").GetArrayLength());
        Assert.True(detail.GetProperty("techStack").GetArrayLength() > 0);
        Assert.Equal(6, detail.GetProperty("deliverables").GetArrayLength());
        Assert.Equal(4, detail.GetProperty("sprints").GetArrayLength()); // Sprint 01–03 and the running Sprint 04
        Assert.Equal(32, detail.GetProperty("board").GetArrayLength());
        Assert.True(detail.GetProperty("links").GetArrayLength() > 0);
        var reviews = detail.GetProperty("reviews");
        Assert.Equal(2, reviews.GetProperty("rounds").GetInt32());
        Assert.Equal("Waiting", reviews.GetProperty("items")[0].GetProperty("status").GetString());
        Assert.Equal("ChangesRequested", reviews.GetProperty("items")[1].GetProperty("status").GetString());
        Assert.NotEqual(JsonValueKind.Null, reviews.GetProperty("averageScore").ValueKind);
        Assert.Equal("Monitor", detail.GetProperty("participants")[0].GetProperty("role").GetString());

        // The links check records each link's state.
        var checkedLinks = (await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/squads/{Wedding}/links/check", token)))
            .EnumerateArray().ToList();
        Assert.All(checkedLinks, l => Assert.Contains(l.GetProperty("status").GetString(), new[] { "Reachable", "Expired" }));
        Assert.Contains(checkedLinks, l => l.GetProperty("status").GetString() == "Expired");

        var other = await OtherMentorTokenAsync(factory, client, mentorId);
        await AssertErrorAsync(await client.GetAsync($"/api/v1/monitor/squads/{Wedding}/detail", other), HttpStatusCode.Forbidden, "NOT_YOUR_SQUAD");
        await AssertErrorAsync(await client.GetAsync($"/api/v1/monitor/squads/{Guid.NewGuid()}/detail", token), HttpStatusCode.NotFound, "SQUAD_NOT_FOUND");
    }

    [Fact]
    public async Task The_review_sheet_needs_every_student_done_then_approves_the_squad_with_the_round_score()
    {
        await using var factory = new Factory();
        var client = factory.CreateApiClient();
        var (_, token) = await MonitorOfAsync(factory, client, Wedding);

        var sheet = await OkAsync(await client.GetAsync($"/api/v1/monitor/squads/{Wedding}/review-sheet", token));
        Assert.Equal(2, sheet.GetProperty("round").GetInt32());
        Assert.False(sheet.GetProperty("readOnly").GetBoolean());
        var students = sheet.GetProperty("students").EnumerateArray().ToList();
        Assert.Equal(2, students.Count(s => s.GetProperty("status").GetString() == "Done"));
        Assert.Contains(students, s => s.GetProperty("status").GetString() == "NotStarted");

        // The Reviews page lists the squad as waiting and as a draft.
        var page = await OkAsync(await client.GetAsync("/api/v1/monitor/reviews", token));
        Assert.Contains(page.GetProperty("waiting").EnumerateArray(), w => w.GetProperty("squadId").GetGuid() == Wedding);
        Assert.Contains(page.GetProperty("drafts").EnumerateArray(), d => d.GetProperty("squadId").GetGuid() == Wedding);
        Assert.Contains(page.GetProperty("history").EnumerateArray(), h => h.GetProperty("decision").GetString() == "ChangesRequested");

        var approve = new { decision = "Approved", feedback = "Great teamwork and a solid final product." };
        await AssertErrorAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/squads/{Wedding}/review-sheet/submit", token, approve),
            HttpStatusCode.Conflict, "REVIEWS_INCOMPLETE");

        // Done needs all five scores and a strength.
        var first = students.First(s => s.GetProperty("status").GetString() != "Done").GetProperty("studentId").GetGuid();
        await AssertErrorAsync(await SendAsync(client, HttpMethod.Put, $"/api/v1/monitor/squads/{Wedding}/review-sheet/students/{first}", token,
            new { qualityOfWork = 4, done = true }), HttpStatusCode.Conflict, "REVIEW_INCOMPLETE");

        foreach (var student in students.Where(s => s.GetProperty("status").GetString() != "Done"))
        {
            var saved = await OkAsync(await SendAsync(client, HttpMethod.Put,
                $"/api/v1/monitor/squads/{Wedding}/review-sheet/students/{student.GetProperty("studentId").GetGuid()}", token,
                new { qualityOfWork = 4, deliveredOnTime = 5, teamwork = 4, communication = 4, roleSkills = 5, strengths = "Clean work.", toImprove = "More tests.", shareWithStudent = true, done = true }));
            Assert.Equal("Done", saved.GetProperty("status").GetString());
            Assert.Equal(4.4m, saved.GetProperty("overall").GetDecimal());
        }

        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(client, HttpMethod.Put, $"/api/v1/monitor/squads/{Wedding}/review-sheet/draft", token,
            new { decision = "Approved", feedback = "Draft text" })).StatusCode);
        var drafted = await OkAsync(await client.GetAsync($"/api/v1/monitor/squads/{Wedding}/review-sheet", token));
        Assert.Equal("Draft text", drafted.GetProperty("feedback").GetString());

        var result = await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/squads/{Wedding}/review-sheet/submit", token, approve));
        Assert.Equal("Completed", result.GetProperty("status").GetString());

        // Round 2 is now read only and the history has its score.
        var past = await OkAsync(await client.GetAsync($"/api/v1/monitor/squads/{Wedding}/review-sheet?round=2", token));
        Assert.True(past.GetProperty("readOnly").GetBoolean());
        Assert.Equal("Approved", past.GetProperty("decision").GetString());
        var after = await OkAsync(await client.GetAsync("/api/v1/monitor/reviews", token));
        var approved = after.GetProperty("history").EnumerateArray().First(h => h.GetProperty("squadId").GetGuid() == Wedding);
        Assert.Equal(2, approved.GetProperty("round").GetInt32());
        Assert.NotEqual(JsonValueKind.Null, approved.GetProperty("averageScore").ValueKind);
        Assert.NotEqual(JsonValueKind.Null, approved.GetProperty("daysToReview").ValueKind);
        Assert.DoesNotContain(after.GetProperty("waiting").EnumerateArray(), w => w.GetProperty("squadId").GetGuid() == Wedding);
        Assert.Contains(after.GetProperty("studentReviews").EnumerateArray(), r => r.GetProperty("squadId").GetGuid() == Wedding && r.GetProperty("round").GetInt32() == 2);
    }

    [Fact]
    public async Task The_monitor_reads_and_writes_the_squad_chat_and_its_unanswered_count_clears()
    {
        await using var factory = new Factory();
        var client = factory.CreateApiClient();
        var (_, token) = await MonitorOfAsync(factory, client, DataWizards);

        var overview = await OkAsync(await client.GetAsync("/api/v1/monitor/overview", token));
        Assert.Contains(overview.GetProperty("needsAction").EnumerateArray(),
            a => a.GetProperty("kind").GetString() == "Unanswered" && a.GetProperty("squadId").GetGuid() == DataWizards);

        // The squad's conversation of the one chat (27 Oct 2026). Two pages marking it read at once must not break the next reads.
        var conversation = (await OkAsync(await client.GetAsync("/api/v1/chat/conversations", token))).EnumerateArray()
            .Single(c => c.GetProperty("kind").GetString() == "squad" && c.GetProperty("title").GetString() == "Data Wizards").GetProperty("id").GetGuid();
        await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => SendAsync(client, HttpMethod.Post, $"/api/v1/chat/conversations/{conversation}/read", token)));
        await OkAsync(await client.GetAsync("/api/v1/monitor/badges", token));

        var chat = await OkAsync(await client.GetAsync($"/api/v1/chat/conversations/{conversation}/messages", token));
        Assert.Equal(5, chat.GetProperty("messages").GetArrayLength());
        await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/chat/conversations/{conversation}/messages", token, new { text = "Thanks, post the new link when ready." }));

        var later = await OkAsync(await client.GetAsync("/api/v1/monitor/overview", token));
        Assert.DoesNotContain(later.GetProperty("needsAction").EnumerateArray(),
            a => a.GetProperty("kind").GetString() == "Unanswered" && a.GetProperty("squadId").GetGuid() == DataWizards);
    }

    [Fact]
    public async Task A_mentor_can_open_the_live_channel()
    {
        await using var factory = new Factory();
        var client = factory.CreateApiClient();
        var (_, token) = await MonitorOfAsync(factory, client, DataWizards);
        var negotiate = await client.PostAsync($"/hubs/live/negotiate?negotiateVersion=1&access_token={token}", null);
        Assert.Equal(HttpStatusCode.OK, negotiate.StatusCode);
    }

    [Fact]
    public async Task Mark_late_date_change_and_report_reach_the_admin_who_decides_and_replies()
    {
        await using var factory = new Factory();
        var client = factory.CreateApiClient();
        var (_, token) = await MonitorOfAsync(factory, client, DataWizards);
        var admin = await client.AdminTokenAsync();

        var detail = await OkAsync(await client.GetAsync($"/api/v1/monitor/squads/{DataWizards}/detail", token));
        Assert.Equal("Late", detail.GetProperty("squad").GetProperty("state").GetString()); // marked late in the seed

        var delay = await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/squads/{DataWizards}/late", token,
            new { reason = "MissingMember", note = "One member is away this week." }));
        Assert.Equal("MissingMember", delay.GetProperty("reason").GetString());

        var end = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(20).ToString("yyyy-MM-dd");
        var change = await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/squads/{DataWizards}/date-change", token,
            new { proposedEndDate = end, reason = "The API was blocked for three days." }));
        Assert.Equal("Pending", change.GetProperty("status").GetString());
        await AssertErrorAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/squads/{DataWizards}/date-change", token,
            new { proposedEndDate = end, reason = "Again" }), HttpStatusCode.Conflict, "DATE_CHANGE_PENDING");

        var pending = (await OkAsync(await client.GetAsync("/api/v1/admin/date-change-requests", admin))).EnumerateArray().ToList();
        var row = pending.Single(p => p.GetProperty("squadId").GetGuid() == DataWizards);
        var decided = await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/date-change-requests/{row.GetProperty("id").GetGuid()}/approve", admin));
        Assert.Equal("Approved", decided.GetProperty("status").GetString());
        var moved = await OkAsync(await client.GetAsync($"/api/v1/monitor/squads/{DataWizards}/detail", token));
        Assert.Equal(end, moved.GetProperty("squad").GetProperty("sprintEndDate").GetString());

        var student = moved.GetProperty("members")[0].GetProperty("studentId").GetGuid();
        var report = await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/monitor/reports", token,
            new { squadId = DataWizards, studentId = student, category = "InactiveMember", message = "Has not moved a task for a week." }));
        Assert.Equal("Open", report.GetProperty("status").GetString());
        await AssertErrorAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/monitor/reports", token,
            new { squadId = Fitness == DataWizards ? Guid.NewGuid() : DataWizards, studentId = Guid.NewGuid(), category = "Other", message = "x" }),
            HttpStatusCode.NotFound, "NOT_A_MEMBER");

        var open = (await OkAsync(await client.GetAsync("/api/v1/admin/mentor-reports?answered=false", admin))).EnumerateArray().ToList();
        var mine = open.Single(r => r.GetProperty("id").GetGuid() == report.GetProperty("id").GetGuid());
        await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/mentor-reports/{mine.GetProperty("id").GetGuid()}/reply", admin,
            new { reply = "We talked to the student." }));

        var overview = await OkAsync(await client.GetAsync("/api/v1/monitor/overview", token));
        Assert.Contains(overview.GetProperty("needsAction").EnumerateArray(), a => a.GetProperty("kind").GetString() == "AdminReplied");
        var reports = (await OkAsync(await client.GetAsync("/api/v1/monitor/reports", token))).EnumerateArray().ToList();
        Assert.Equal("We talked to the student.", reports.Single().GetProperty("adminReply").GetString());
    }
}

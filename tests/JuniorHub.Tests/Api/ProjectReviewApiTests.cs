using System.Net;
using System.Text.Json;
using JuniorHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

/// <summary>
/// Decision of 21 Oct 2026: every member submits their work, then the squad's monitor (a mentor account) approves the
/// project, which completes it and moves the students up a level, or sends it back with what to change.
/// </summary>
public sealed class ProjectReviewApiTests
{
    // The demo squad, Code Hunters.
    private static readonly string[] Members =
        [ApiFactory.DemoEmail, "omar.khaled@juniorhub.demo", "nour.hassan@juniorhub.demo", "youssef.adel@juniorhub.demo"];

    private static async Task<string> TokenAsync(HttpClient client, string email) =>
        email == ApiFactory.DemoEmail ? await client.LoginWithTrackAsync(trackCode: "FRONTEND") : await client.LoginForTokenAsync(email);

    /// <summary>A link shared and every own task Done (evidence, then the monitor approves), as a member does before submitting.</summary>
    private static async Task GetReadyAsync(ApiFactory factory, HttpClient client, string token)
    {
        (await SendAsync(client, HttpMethod.Put, "/api/v1/interns/squad/links", token,
            new { links = new[] { new { kind = "GitHub", url = "https://github.com/junior-hub-eg/demo" } } })).EnsureSuccessStatusCode();
        var monitor = await InternTaskFlow.MonitorTokenAsync(factory, client, (await InternTaskFlow.SquadAsync(client, token)).MonitorId);
        await InternTaskFlow.FinishMyTasksAsync(client, token, monitor);
    }

    private static async Task<JsonElement> SubmitAsync(HttpClient client, string token)
    {
        var response = await SendAsync(client, HttpMethod.Post, "/api/v1/interns/project/submit", token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.JsonAsync();
    }

    private static async Task<string> MonitorTokenAsync(ApiFactory factory, HttpClient client, Guid monitorId)
    {
        using var scope = factory.Services.CreateScope();
        var email = await scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>().Users.Where(u => u.Id == monitorId).Select(u => u.Email).SingleAsync();
        var login = await (await client.LoginAsync(email, ApiFactory.Password)).JsonAsync();
        Assert.Equal("Mentor", login.GetProperty("role").GetString());
        Assert.Equal(monitorId, login.GetProperty("mentor").GetProperty("id").GetGuid());
        return login.GetProperty("accessToken").GetString()!;
    }

    [Fact]
    public async Task Submit_needs_links_and_done_tasks_then_the_monitor_reviews_and_completes_the_project()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var tokens = new List<string>();
        foreach (var email in Members) tokens.Add(await TokenAsync(client, email));

        // Not ready yet: no link shared.
        var early = await SendAsync(client, HttpMethod.Post, "/api/v1/interns/project/submit", tokens[0]);
        Assert.Equal(HttpStatusCode.Conflict, early.StatusCode);
        Assert.Equal("SUBMIT_NEEDS_LINKS", (await early.JsonAsync()).GetProperty("code").GetString());

        foreach (var token in tokens) await GetReadyAsync(factory, client, token);
        var first = await SubmitAsync(client, tokens[0]);
        Assert.Equal("InProgress", first.GetProperty("status").GetString());
        Assert.Equal(1, first.GetProperty("submitted").GetInt32());
        JsonElement last = default;
        foreach (var token in tokens.Skip(1)) last = await SubmitAsync(client, token);
        Assert.Equal("InReview", last.GetProperty("status").GetString());

        // Students cannot review; the monitor can.
        var squad = await (await client.GetAsync("/api/v1/interns/squad", tokens[0])).JsonAsync();
        var squadId = squad.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.Forbidden,
            (await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/squads/{squadId}/review", tokens[0], new { decision = "Approved", feedback = "x" })).StatusCode);

        var monitor = await MonitorTokenAsync(factory, client, squad.GetProperty("monitor").GetProperty("id").GetGuid());
        var listed = await (await client.GetAsync("/api/v1/monitor/squads", monitor)).JsonAsync();
        Assert.Equal("InReview", listed.EnumerateArray().Single(s => s.GetProperty("squadId").GetGuid() == squadId).GetProperty("status").GetString());
        var detail = await (await client.GetAsync($"/api/v1/monitor/squads/{squadId}", monitor)).JsonAsync();
        Assert.All(detail.GetProperty("members").EnumerateArray(), m => Assert.NotEmpty(m.GetProperty("links").EnumerateArray()));

        // Changes requested: back to the squad with the feedback, everyone submits again.
        var changes = await (await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/squads/{squadId}/review", monitor,
            new { decision = "ChangesRequested", feedback = "Add a README with how to run the project." })).JsonAsync();
        Assert.Equal("InProgress", changes.GetProperty("status").GetString());
        var seen = await (await client.GetAsync("/api/v1/interns/project", tokens[1])).JsonAsync();
        Assert.Equal(0, seen.GetProperty("submitted").GetInt32());
        Assert.Equal("Add a README with how to run the project.", seen.GetProperty("reviews")[0].GetProperty("feedback").GetString());

        // Decision of 1 Dec 2026: each member gets a revision task with the feedback, to finish before submitting again.
        var board = await (await client.GetAsync("/api/v1/interns/tasks", tokens[1])).JsonAsync();
        var revision = board.GetProperty("columns").EnumerateArray().SelectMany(c => c.GetProperty("tasks").EnumerateArray())
            .Where(t => t.GetProperty("isMine").GetBoolean() && t.GetProperty("status").GetString() != "Done").ToList();
        Assert.Single(revision);
        Assert.Contains("Add a README", revision[0].GetProperty("title").GetString());
        var notYet = await SendAsync(client, HttpMethod.Post, "/api/v1/interns/project/submit", tokens[1]);
        Assert.Equal(HttpStatusCode.Conflict, notYet.StatusCode);
        Assert.Equal("SUBMIT_TASKS_OPEN", (await notYet.JsonAsync()).GetProperty("code").GetString());

        foreach (var token in tokens) await GetReadyAsync(factory, client, token);
        foreach (var token in tokens) await SubmitAsync(client, token);
        var xpBefore = (await (await client.GetAsync("/api/v1/hub", tokens[0])).JsonAsync()).GetProperty("totalXp").GetInt32();
        var approved = await (await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/squads/{squadId}/review", monitor,
            new { decision = "Approved", feedback = "Great teamwork, the app works well." })).JsonAsync();
        Assert.Equal("Completed", approved.GetProperty("status").GetString());

        // The students left the squad, moved up a level and see the review.
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/interns/squad", tokens[0])).StatusCode);
        var hub = await (await client.GetAsync("/api/v1/hub", tokens[0])).JsonAsync();
        Assert.Equal("Intermediate", hub.GetProperty("courses").GetProperty("level").GetString());
        Assert.Equal(xpBefore + 100, hub.GetProperty("totalXp").GetInt32());
        var access = await (await client.GetAsync("/api/v1/interns/access", tokens[0])).JsonAsync();
        Assert.False(access.GetProperty("inSquad").GetBoolean());
        Assert.Equal("Great teamwork, the app works well.", access.GetProperty("lastProject").GetProperty("feedback").GetString());

        // A completed project cannot be reviewed again.
        var again = await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/squads/{squadId}/review", monitor, new { decision = "Approved", feedback = "Again" });
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);

        // Decision of 1 Dec 2026: the next project opens at once, without the new level's lessons first.
        Assert.True(access.GetProperty("open").GetBoolean());
        var joined = await SendAsync(client, HttpMethod.Post, "/api/v1/interns/squad/join", tokens[0]);
        Assert.Equal(HttpStatusCode.OK, joined.StatusCode);
        Assert.NotEqual(squadId, (await joined.JsonAsync()).GetProperty("id").GetGuid());
        Assert.True((await (await client.GetAsync("/api/v1/interns/access", tokens[0])).JsonAsync()).GetProperty("inSquad").GetBoolean());
    }

    [Fact]
    public async Task The_admin_edits_the_project_only_while_it_is_in_progress()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var tokens = new List<string>();
        foreach (var email in Members) tokens.Add(await TokenAsync(client, email));
        var squadId = (await (await client.GetAsync("/api/v1/interns/squad", tokens[0])).JsonAsync()).GetProperty("id").GetGuid();
        var admin = await client.AdminTokenAsync();

        // In progress: the project can be edited.
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/squads/{squadId}/project", admin,
            new { projectTitle = "Class Library App", projectDescription = "Borrow and return the class books." })).StatusCode);
        var useCase = await (await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/squads/{squadId}/use-cases", admin,
            new { title = "Borrow a book", actor = "Student" })).JsonAsync();

        foreach (var token in tokens) await GetReadyAsync(factory, client, token);
        foreach (var token in tokens) await SubmitAsync(client, token);

        // In review: the project, its use cases and the catalog project are locked; the squad name is not.
        async Task LockedAsync(HttpResponseMessage response)
        {
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal("PROJECT_LOCKED", (await response.JsonAsync()).GetProperty("code").GetString());
        }
        await LockedAsync(await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/squads/{squadId}/project", admin,
            new { projectTitle = "Something else" }));
        await LockedAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/squads/{squadId}/use-cases", admin,
            new { title = "Return a book", actor = "Student" }));
        await LockedAsync(await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/use-cases/{useCase.GetProperty("id").GetGuid()}", admin,
            new { title = "Borrow two books", actor = "Student" }));
        await LockedAsync(await SendAsync(client, HttpMethod.Delete, $"/api/v1/admin/use-cases/{useCase.GetProperty("id").GetGuid()}", admin));
        var renamed = await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/squads/{squadId}/project", admin, new { name = "Book Keepers" });
        Assert.Equal(HttpStatusCode.OK, renamed.StatusCode);
        var full = await (await client.GetAsync($"/api/v1/admin/squads/{squadId}/full", admin)).JsonAsync();
        Assert.Equal("Class Library App", full.GetProperty("projectTitle").GetString());
    }

    [Fact]
    public async Task A_squad_the_admin_creates_without_a_monitor_gets_one_at_random()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var admin = await client.AdminTokenAsync();
        var response = await SendAsync(client, HttpMethod.Post, "/api/v1/admin/squads", admin, new
        {
            name = "Night Owls", projectTitle = "Homework Planner", projectDescription = "Plan the week's homework.",
            level = "Beginner", seats = "Frontend:1,Backend:1",
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var squadId = (await response.JsonAsync()).GetProperty("id").GetGuid();

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
        var monitorId = await db.Squads.Where(s => s.Id == squadId).Select(s => s.MonitorId).SingleAsync();
        Assert.NotNull(monitorId);
        Assert.True(await db.Users.AnyAsync(u => u.Id == monitorId && u.Role == JuniorHub.Domain.Enums.UserRole.Mentor));
    }

    [Fact]
    public async Task A_mentor_cannot_see_or_review_a_squad_they_do_not_monitor()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var token = await TokenAsync(client, Members[0]);
        var squad = await (await client.GetAsync("/api/v1/interns/squad", token)).JsonAsync();
        var monitorId = squad.GetProperty("monitor").GetProperty("id").GetGuid();

        using var scope = factory.Services.CreateScope();
        var other = await scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>().Users
            .Where(u => u.Role == JuniorHub.Domain.Enums.UserRole.Mentor && u.Id != monitorId).Select(u => u.Email).FirstAsync();
        var otherToken = await client.LoginForTokenAsync(other);

        var response = await client.GetAsync($"/api/v1/monitor/squads/{squad.GetProperty("id").GetGuid()}", otherToken);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("NOT_YOUR_SQUAD", (await response.JsonAsync()).GetProperty("code").GetString());

        // A mentor's token cannot use student endpoints.
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/hub", otherToken)).StatusCode);
    }
}

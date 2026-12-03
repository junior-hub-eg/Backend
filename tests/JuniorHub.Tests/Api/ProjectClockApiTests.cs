using System.Net;
using System.Text.Json;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;
using JuniorHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

/// <summary>
/// Phase F (decision of 2 Dec 2026): the project clock, a ring split into the project's sprints that fills as each sprint
/// completes, for the student, the monitor and the admin. A segment opens the sprint: what each member did (tasks, late
/// and returned, evidence, commits and Figma, XP) and the reviews. When the project ends the whole history stays viewable.
/// </summary>
public sealed class ProjectClockApiTests
{
    private static readonly string[] Members =
        [ApiFactory.DemoEmail, "omar.khaled@juniorhub.demo", "nour.hassan@juniorhub.demo", "youssef.adel@juniorhub.demo"];

    private static async Task<List<string>> TokensAsync(HttpClient client)
    {
        var tokens = new List<string> { await client.LoginWithTrackAsync(trackCode: "FRONTEND") };
        foreach (var email in Members.Skip(1)) tokens.Add(await client.LoginForTokenAsync(email));
        return tokens;
    }

    private static async Task<JsonElement> OkJsonAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.JsonAsync();
    }

    private static JsonElement ActiveSprint(JsonElement clock) =>
        clock.GetProperty("sprints").EnumerateArray().Single(s => s.GetProperty("status").GetString() == "Active");

    [Fact]
    public async Task The_clock_has_a_segment_per_sprint_that_fills_as_its_tasks_finish_for_all_three_roles()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var student = await client.LoginWithTrackAsync(trackCode: "FRONTEND");
        var (squadId, _, monitorId) = await InternTaskFlow.SquadAsync(client, student);
        var monitor = await InternTaskFlow.MonitorTokenAsync(factory, client, monitorId);
        var admin = await client.AdminTokenAsync();

        var mine = await OkJsonAsync(await client.GetAsync("/api/v1/interns/clock", student));
        Assert.Equal(squadId, mine.GetProperty("squadId").GetGuid());
        var sprints = mine.GetProperty("sprints").EnumerateArray().ToList();
        Assert.NotEmpty(sprints);
        // In date order, each with its own fill.
        Assert.Equal(sprints.OrderBy(s => s.GetProperty("startDate").GetString()).Select(s => s.GetProperty("id").GetGuid()),
            sprints.Select(s => s.GetProperty("id").GetGuid()));
        var before = ActiveSprint(mine);

        // The monitor and the admin see the same clock.
        var theirs = await OkJsonAsync(await client.GetAsync($"/api/v1/monitor/squads/{squadId}/clock", monitor));
        var admins = await OkJsonAsync(await client.GetAsync($"/api/v1/admin/squads/{squadId}/clock", admin));
        Assert.Equal(mine.GetProperty("sprints").GetRawText(), theirs.GetProperty("sprints").GetRawText());
        Assert.Equal(mine.GetProperty("sprints").GetRawText(), admins.GetProperty("sprints").GetRawText());

        await InternTaskFlow.FinishMyTasksAsync(client, student, monitor);
        var after = ActiveSprint(await OkJsonAsync(await client.GetAsync("/api/v1/interns/clock", student)));
        Assert.True(after.GetProperty("tasksDone").GetInt32() > before.GetProperty("tasksDone").GetInt32());
        Assert.True(after.GetProperty("progress").GetInt32() > before.GetProperty("progress").GetInt32());
        Assert.Equal(
            (int)Math.Round(100.0 * after.GetProperty("tasksDone").GetInt32() / after.GetProperty("tasksTotal").GetInt32()),
            after.GetProperty("progress").GetInt32());
    }

    [Fact]
    public async Task A_sprint_segment_shows_what_each_member_did()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var student = await client.LoginWithTrackAsync(trackCode: "FRONTEND");
        var (squadId, me, monitorId) = await InternTaskFlow.SquadAsync(client, student);
        var monitor = await InternTaskFlow.MonitorTokenAsync(factory, client, monitorId);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        // A task returned once, then approved.
        var added = await InternTaskFlow.AddTaskAsync(client, monitor, squadId, me, "Clock: login page", today.AddDays(3));
        var taskId = (await added.JsonAsync()).GetProperty("id").GetGuid();
        (await InternTaskFlow.EvidenceAsync(client, student, taskId, "https://github.com/junior-hub-eg/demo/pull/7")).EnsureSuccessStatusCode();
        (await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/tasks/{taskId}/return", monitor, new { comment = "Add the error message." })).EnsureSuccessStatusCode();
        (await InternTaskFlow.EvidenceAsync(client, student, taskId, "https://github.com/junior-hub-eg/demo/pull/8")).EnsureSuccessStatusCode();
        (await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/tasks/{taskId}/approve", monitor)).EnsureSuccessStatusCode();

        // A task past its deadline, and a commit pushed today.
        var lateAdded = await InternTaskFlow.AddTaskAsync(client, monitor, squadId, me, "Clock: late one", today.AddDays(2));
        var lateId = (await lateAdded.JsonAsync()).GetProperty("id").GetGuid();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
            (await db.SquadTasks.SingleAsync(t => t.Id == lateId)).DueUtc = DateTime.UtcNow.AddDays(-1);
            db.ProjectActivities.Add(new ProjectActivity(squadId, me, WorkActivitySource.GitHub, WorkActivityKind.Commit, "clock-commit-1",
                "Add the login form", "https://github.com/junior-hub-eg/demo/commit/1", "hana-dev", DateTime.UtcNow, DateTime.UtcNow));
            await db.SaveChangesAsync();
        }

        var clock = await OkJsonAsync(await client.GetAsync("/api/v1/interns/clock", student));
        var sprintId = ActiveSprint(clock).GetProperty("id").GetGuid();
        var sprint = await OkJsonAsync(await client.GetAsync($"/api/v1/interns/squads/{squadId}/sprints/{sprintId}", student));
        var member = sprint.GetProperty("members").EnumerateArray().Single(m => m.GetProperty("studentId").GetGuid() == me);
        Assert.True(member.GetProperty("tasksDone").GetInt32() >= 1);
        Assert.Equal(1, member.GetProperty("late").GetInt32());
        Assert.Equal(1, member.GetProperty("returned").GetInt32());
        Assert.Equal(1, member.GetProperty("commits").GetInt32());
        Assert.True(member.GetProperty("xp").GetInt32() > 0);

        var task = member.GetProperty("tasks").EnumerateArray().Single(t => t.GetProperty("id").GetGuid() == taskId);
        Assert.Equal("Done", task.GetProperty("status").GetString());
        Assert.Equal(1, task.GetProperty("returned").GetInt32());
        Assert.Equal("https://github.com/junior-hub-eg/demo/pull/8", task.GetProperty("evidenceUrl").GetString());
        var late = member.GetProperty("tasks").EnumerateArray().Single(t => t.GetProperty("id").GetGuid() == lateId);
        Assert.True(late.GetProperty("late").GetBoolean());

        // Every member of the squad is listed; the monitor sees the same sprint.
        Assert.Equal(Members.Length, sprint.GetProperty("members").GetArrayLength());
        var monitorView = await OkJsonAsync(await client.GetAsync($"/api/v1/monitor/squads/{squadId}/sprints/{sprintId}", monitor));
        Assert.Equal(sprint.GetProperty("members").GetArrayLength(), monitorView.GetProperty("members").GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/v1/interns/squads/{squadId}/sprints/{Guid.NewGuid()}", student)).StatusCode);
    }

    /// <summary>
    /// 3 Dec 2026: the sprint lists the squad's members with their current role. A student who left is not listed in a
    /// sprint they did nothing in, and one who came back in another role is listed once, in the new role.
    /// </summary>
    [Fact]
    public async Task A_sprint_lists_current_members_once_with_their_current_role()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var student = await client.LoginWithTrackAsync(trackCode: "FRONTEND");
        var (squadId, me, _) = await InternTaskFlow.SquadAsync(client, student);
        var admin = await client.AdminTokenAsync();
        var mates = (await (await client.GetAsync("/api/v1/interns/squad", student)).JsonAsync()).GetProperty("members").EnumerateArray()
            .Where(m => !m.GetProperty("isMe").GetBoolean()).Select(m => m.GetProperty("studentId").GetGuid()).ToList();
        var switcher = mates[0];
        // A student from another squad joins, does nothing here and leaves.
        var otherSquad = (await (await client.GetAsync("/api/v1/admin/squads", admin)).JsonAsync()).EnumerateArray()
            .Select(x => x.GetProperty("id").GetGuid()).First(id => id != squadId);
        var leaver = (await (await client.GetAsync($"/api/v1/admin/squads/{otherSquad}/full", admin)).JsonAsync())
            .GetProperty("members").EnumerateArray().First().GetProperty("studentId").GetGuid();
        (await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/students/{leaver}/move-squad", admin, new { squadId, role = "Backend" })).EnsureSuccessStatusCode();
        (await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/students/{leaver}/move-squad", admin, new { squadId = (Guid?)null })).EnsureSuccessStatusCode();
        (await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/students/{switcher}/move-squad", admin, new { squadId = (Guid?)null })).EnsureSuccessStatusCode();
        (await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/students/{switcher}/move-squad", admin, new { squadId, role = "Testing" })).EnsureSuccessStatusCode();

        var clock = await (await client.GetAsync($"/api/v1/admin/squads/{squadId}/clock", admin)).JsonAsync();
        var sprintId = clock.GetProperty("sprints").EnumerateArray().Last().GetProperty("id").GetGuid();
        var report = await (await client.GetAsync($"/api/v1/admin/squads/{squadId}/sprints/{sprintId}", admin)).JsonAsync();
        var members = report.GetProperty("members").EnumerateArray().ToList();

        Assert.DoesNotContain(members, m => m.GetProperty("studentId").GetGuid() == leaver);
        var switched = Assert.Single(members, m => m.GetProperty("studentId").GetGuid() == switcher);
        Assert.Equal("Testing", switched.GetProperty("role").GetString());
        Assert.Contains(members, m => m.GetProperty("studentId").GetGuid() == me);
    }

    [Fact]
    public async Task Only_the_squad_its_monitor_and_the_admin_see_the_clock()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var student = await client.LoginWithTrackAsync(trackCode: "FRONTEND");
        var (squadId, _, monitorId) = await InternTaskFlow.SquadAsync(client, student);

        // A student of another squad, and a mentor who does not monitor this one.
        string? outsider = null;
        Guid otherMentor;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
            var otherStudent = await db.SquadMembers.Where(m => m.SquadId != squadId && m.LeftUtc == null).Select(m => m.StudentId).FirstAsync();
            var email = await db.Users.Where(u => u.Id == otherStudent).Select(u => u.Email).SingleAsync();
            outsider = await client.LoginForTokenAsync(email);
            otherMentor = await db.Mentors.Where(m => m.Id != monitorId).Select(m => m.Id).FirstAsync();
        }
        var stranger = await InternTaskFlow.MonitorTokenAsync(factory, client, otherMentor);

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/v1/interns/squads/{squadId}/clock", outsider)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/v1/monitor/squads/{squadId}/clock", stranger)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/v1/monitor/squads/{squadId}/clock", student)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/v1/admin/squads/{squadId}/clock", student)).StatusCode);
    }

    [Fact]
    public async Task After_the_project_ends_its_whole_history_stays_viewable_and_reviews_stay_private()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var tokens = await TokensAsync(client);
        var (squadId, me, monitorId) = await InternTaskFlow.SquadAsync(client, tokens[0]);
        var monitor = await InternTaskFlow.MonitorTokenAsync(factory, client, monitorId);
        var mates = (await (await client.GetAsync("/api/v1/interns/squad", tokens[0])).JsonAsync()).GetProperty("members").EnumerateArray()
            .Select(m => m.GetProperty("studentId").GetGuid()).ToList();
        var omar = (await InternTaskFlow.SquadAsync(client, tokens[1])).MeId;

        await InternTaskFlow.AddDemoAsync(client, tokens[0]);
        foreach (var token in tokens)
        {
            await InternTaskFlow.FinishMyTasksAsync(client, token, monitor);
            (await SendAsync(client, HttpMethod.Post, "/api/v1/interns/project/submit", token)).EnsureSuccessStatusCode();
        }
        // The monitor scores each student; Hana's review is not shared with her, the others' are.
        foreach (var id in mates)
            (await SendAsync(client, HttpMethod.Put, $"/api/v1/monitor/squads/{squadId}/review-sheet/students/{id}", monitor,
                new { qualityOfWork = 4, deliveredOnTime = 5, teamwork = 4, communication = 4, roleSkills = 5, strengths = "Clean work.",
                    toImprove = "More tests.", shareWithStudent = id != me, done = true })).EnsureSuccessStatusCode();
        (await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/squads/{squadId}/review-sheet/submit", monitor,
            new { decision = "Approved", feedback = "Great teamwork." })).EnsureSuccessStatusCode();

        // The student left the squad, and still finds the project in their history.
        var projects = await OkJsonAsync(await client.GetAsync("/api/v1/interns/projects", tokens[1]));
        var past = projects.EnumerateArray().Single(p => p.GetProperty("squadId").GetGuid() == squadId);
        Assert.False(past.GetProperty("isCurrent").GetBoolean());
        Assert.Equal("Completed", past.GetProperty("status").GetString());

        var clock = await OkJsonAsync(await client.GetAsync($"/api/v1/interns/squads/{squadId}/clock", tokens[1]));
        Assert.Equal("Completed", clock.GetProperty("status").GetString());
        var last = clock.GetProperty("sprints").EnumerateArray().Last();
        var sprint = await OkJsonAsync(await client.GetAsync($"/api/v1/interns/squads/{squadId}/sprints/{last.GetProperty("id").GetGuid()}", tokens[1]));
        Assert.Contains(sprint.GetProperty("reviews").EnumerateArray(), r => r.GetProperty("decision").GetString() == "Approved");

        // The monitor's scores: a student sees only their own, when shared; the monitor sees all.
        Assert.Equal(4.4, sprint.GetProperty("members").EnumerateArray()
            .Single(m => m.GetProperty("studentId").GetGuid() == omar).GetProperty("mentorScore").GetDouble());
        Assert.All(sprint.GetProperty("members").EnumerateArray().Where(m => m.GetProperty("studentId").GetGuid() != omar),
            m => Assert.Equal(JsonValueKind.Null, m.GetProperty("mentorScore").ValueKind));
        var hanaView = await OkJsonAsync(await client.GetAsync($"/api/v1/interns/squads/{squadId}/sprints/{last.GetProperty("id").GetGuid()}", tokens[0]));
        Assert.Equal(JsonValueKind.Null, hanaView.GetProperty("members").EnumerateArray()
            .Single(m => m.GetProperty("studentId").GetGuid() == me).GetProperty("mentorScore").ValueKind);
        var monitorView = await OkJsonAsync(await client.GetAsync($"/api/v1/monitor/squads/{squadId}/sprints/{last.GetProperty("id").GetGuid()}", monitor));
        Assert.All(monitorView.GetProperty("members").EnumerateArray(), m => Assert.Equal(4.4, m.GetProperty("mentorScore").GetDouble()));
    }
}

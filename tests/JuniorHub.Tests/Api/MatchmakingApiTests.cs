using System.Net;
using System.Text.Json;
using JuniorHub.Domain.Enums;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

/// <summary>
/// Decision of 21 Oct 2026: the Internship opens when the student finished their level; they then join a squad of
/// students of the same level from other tracks, with a monitor and a project for that level.
/// </summary>
public sealed class MatchmakingApiTests
{
    private const string Password = "New-pass-2026!";

    /// <summary>A new student (no school, no squad) learning the track at Beginner.</summary>
    internal static async Task<string> NewStudentAsync(HttpClient client, string email, string trackCode)
    {
        (await client.PostJsonAsync("/api/v1/auth/register",
            new { fullName = "Test Student", phone = "01012345678", email, password = Password, gender = "Female" })).EnsureSuccessStatusCode();
        (await client.PostJsonAsync("/api/v1/auth/register/confirm", new { email, code = ApiFactory.DemoCode })).EnsureSuccessStatusCode();
        var token = await client.LoginForTokenAsync(email, Password);
        (await SendAsync(client, HttpMethod.Put, "/api/v1/student/track", token, new { trackCode })).EnsureSuccessStatusCode();
        return token;
    }

    internal static async Task<JsonElement> JoinAsync(HttpClient client, string token)
    {
        var response = await SendAsync(client, HttpMethod.Post, "/api/v1/interns/squad/join", token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.JsonAsync();
    }

    [Fact]
    public async Task The_internship_opens_when_the_level_is_finished_and_the_student_joins_a_squad()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var token = await NewStudentAsync(client, "designer.one@example.com", "UIUX");

        var before = await (await client.GetAsync("/api/v1/interns/access", token)).JsonAsync();
        Assert.False(before.GetProperty("open").GetBoolean());
        Assert.Equal("Course", before.GetProperty("level").GetProperty("basis").GetString());
        Assert.Equal(0, before.GetProperty("level").GetProperty("percent").GetInt32());

        var early = await SendAsync(client, HttpMethod.Post, "/api/v1/interns/squad/join", token);
        Assert.Equal(HttpStatusCode.Conflict, early.StatusCode);
        Assert.Equal("LEVEL_NOT_COMPLETE", (await early.JsonAsync()).GetProperty("code").GetString());

        await CoursesApiTests.FinishFirstCourseAsync(factory, client, token, "uiux");
        var after = await (await client.GetAsync("/api/v1/interns/access", token)).JsonAsync();
        Assert.True(after.GetProperty("open").GetBoolean());
        Assert.Equal(100, after.GetProperty("level").GetProperty("percent").GetInt32());

        var squad = await JoinAsync(client, token);
        var me = squad.GetProperty("members").EnumerateArray().Single(m => m.GetProperty("isMe").GetBoolean());
        Assert.Equal("UIUX", me.GetProperty("role").GetString());
        // Teammates are from other tracks, and the squad has a monitor.
        Assert.Single(squad.GetProperty("members").EnumerateArray(), m => m.GetProperty("role").GetString() == "UIUX");
        Assert.Equal(JsonValueKind.Object, squad.GetProperty("monitor").ValueKind);
        // A Beginner project needs one student of every track: the project stays hidden until the squad is full.
        Assert.False(squad.GetProperty("projectRevealed").GetBoolean());
        var sprint = await client.GetAsync("/api/v1/interns/sprint", token);
        Assert.Equal(HttpStatusCode.Conflict, sprint.StatusCode);
        Assert.Equal("PROJECT_NOT_READY", (await sprint.JsonAsync()).GetProperty("code").GetString());

        var again = await SendAsync(client, HttpMethod.Post, "/api/v1/interns/squad/join", token);
        Assert.Equal("ALREADY_IN_SQUAD", (await again.JsonAsync()).GetProperty("code").GetString());
        Assert.True((await (await client.GetAsync("/api/v1/interns/access", token)).JsonAsync()).GetProperty("inSquad").GetBoolean());
    }

    [Fact]
    public async Task Two_students_of_the_same_track_never_share_a_squad()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var first = await NewStudentAsync(client, "designer.a@example.com", "UIUX");
        var second = await NewStudentAsync(client, "designer.b@example.com", "UIUX");
        await CoursesApiTests.FinishFirstCourseAsync(factory, client, first, "uiux");
        await CoursesApiTests.FinishFirstCourseAsync(factory, client, second, "uiux");

        var a = (await JoinAsync(client, first)).GetProperty("id").GetGuid();
        var b = (await JoinAsync(client, second)).GetProperty("id").GetGuid();

        Assert.NotEqual(a, b);
    }

    [Fact]
    public async Task The_monitor_writes_the_tasks_and_the_student_drags_them_across_the_board()
    {
        // A one-seat project, so the squad is full and its project revealed as soon as the student joins.
        await using var factory = new CatalogApiFactory((SquadRole.Backend, 1));
        var client = factory.CreateApiClient();
        var token = await NewStudentAsync(client, "builder@example.com", "BACKEND");
        await CoursesApiTests.FinishFirstCourseAsync(factory, client, token, "backend");
        await JoinAsync(client, token);
        var (squadId, me, monitorId) = await InternTaskFlow.SquadAsync(client, token);
        var monitor = await InternTaskFlow.MonitorTokenAsync(factory, client, monitorId);

        // Decision of 1 Dec 2026: the student cannot write tasks; the monitor does.
        Assert.Equal(HttpStatusCode.Forbidden,
            (await SendAsync(client, HttpMethod.Post, "/api/v1/interns/tasks", token, new { title = "Design the database", storyPoints = 3 })).StatusCode);
        var created = await InternTaskFlow.AddTaskAsync(client, monitor, squadId, me, "Design the database");
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var id = (await created.JsonAsync()).GetProperty("id").GetGuid();
        var task = (await InternTaskFlow.MyTasksAsync(client, token)).Single(t => t.GetProperty("id").GetGuid() == id);
        Assert.Equal("ToDo", task.GetProperty("status").GetString());

        // To Do to In progress, to Review with the evidence, then Done by the monitor (20 XP once).
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, HttpMethod.Patch, $"/api/v1/interns/tasks/{id}", token, new { status = "InProgress" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await InternTaskFlow.EvidenceAsync(client, token, id, "https://github.com/x/db/pull/1")).StatusCode);
        var done = await (await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/tasks/{id}/approve", monitor)).JsonAsync();
        Assert.Equal(20, done.GetProperty("xpAwarded").GetInt32());

        var empty = await InternTaskFlow.AddTaskAsync(client, monitor, squadId, me, "  ");
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
    }
}

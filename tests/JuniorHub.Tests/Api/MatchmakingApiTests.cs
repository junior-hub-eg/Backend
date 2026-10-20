using System.Net;
using System.Text.Json;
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
    private static async Task<string> NewStudentAsync(HttpClient client, string email, string trackCode)
    {
        (await client.PostJsonAsync("/api/v1/auth/register",
            new { fullName = "Test Student", phone = "01012345678", email, password = Password, gender = "Female" })).EnsureSuccessStatusCode();
        (await client.PostJsonAsync("/api/v1/auth/register/confirm", new { email, code = ApiFactory.DemoCode })).EnsureSuccessStatusCode();
        var token = await client.LoginForTokenAsync(email, Password);
        (await SendAsync(client, HttpMethod.Put, "/api/v1/student/track", token, new { trackCode })).EnsureSuccessStatusCode();
        return token;
    }

    /// <summary>UI/UX and Backend have no lessons yet, so passing the track quiz finishes the Beginner level.</summary>
    private static async Task FinishLevelByQuizAsync(HttpClient client, string token, string code)
    {
        var track = await (await client.GetAsync($"/api/v1/tracks/{code}", token)).JsonAsync();
        var video = track.GetProperty("videos")[0].GetProperty("id").GetGuid();
        (await SendAsync(client, HttpMethod.Put, $"/api/v1/tracks/{code}/videos/{video}/progress", token, new { percent = 100 })).EnsureSuccessStatusCode();

        var count = track.GetProperty("quiz").GetProperty("questions").GetArrayLength();
        var first = await (await SendAsync(client, HttpMethod.Post, $"/api/v1/tracks/{code}/quiz-attempts", token,
            new { answers = Enumerable.Repeat(0, count) })).JsonAsync();
        var right = first.GetProperty("results").EnumerateArray().Select(r => r.GetProperty("correctOptionIndex").GetInt32()).ToList();
        (await SendAsync(client, HttpMethod.Post, $"/api/v1/tracks/{code}/quiz-attempts", token, new { answers = right })).EnsureSuccessStatusCode();
    }

    private static async Task<JsonElement> JoinAsync(HttpClient client, string token)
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
        Assert.Equal("TrackQuiz", before.GetProperty("level").GetProperty("basis").GetString());
        Assert.Equal(0, before.GetProperty("level").GetProperty("percent").GetInt32());

        var early = await SendAsync(client, HttpMethod.Post, "/api/v1/interns/squad/join", token);
        Assert.Equal(HttpStatusCode.Conflict, early.StatusCode);
        Assert.Equal("LEVEL_NOT_COMPLETE", (await early.JsonAsync()).GetProperty("code").GetString());

        await FinishLevelByQuizAsync(client, token, "uiux");
        var after = await (await client.GetAsync("/api/v1/interns/access", token)).JsonAsync();
        Assert.True(after.GetProperty("open").GetBoolean());
        Assert.Equal(100, after.GetProperty("level").GetProperty("percent").GetInt32());

        var squad = await JoinAsync(client, token);
        var me = squad.GetProperty("members").EnumerateArray().Single(m => m.GetProperty("isMe").GetBoolean());
        Assert.Equal("UIUX", me.GetProperty("role").GetString());
        // Teammates are from other tracks, and the squad has a monitor.
        Assert.Single(squad.GetProperty("members").EnumerateArray(), m => m.GetProperty("role").GetString() == "UIUX");
        Assert.Equal(JsonValueKind.Object, squad.GetProperty("monitor").ValueKind);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/interns/sprint", token)).StatusCode);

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
        await FinishLevelByQuizAsync(client, first, "uiux");
        await FinishLevelByQuizAsync(client, second, "uiux");

        var a = (await JoinAsync(client, first)).GetProperty("id").GetGuid();
        var b = (await JoinAsync(client, second)).GetProperty("id").GetGuid();

        Assert.NotEqual(a, b);
    }

    [Fact]
    public async Task Students_write_their_own_tasks_and_drag_them_across_the_board()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var token = await NewStudentAsync(client, "builder@example.com", "BACKEND");
        await FinishLevelByQuizAsync(client, token, "backend");
        await JoinAsync(client, token);

        var created = await SendAsync(client, HttpMethod.Post, "/api/v1/interns/tasks", token, new { title = "Design the database", storyPoints = 3 });
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var task = await created.JsonAsync();
        Assert.Equal("ToDo", task.GetProperty("status").GetString());
        Assert.True(task.GetProperty("isMine").GetBoolean());
        var id = task.GetProperty("id").GetGuid();

        // To Do straight to Review, then Done (20 XP once).
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, HttpMethod.Patch, $"/api/v1/interns/tasks/{id}", token, new { status = "Review" })).StatusCode);
        var done = await (await SendAsync(client, HttpMethod.Patch, $"/api/v1/interns/tasks/{id}", token, new { status = "Done" })).JsonAsync();
        Assert.Equal(20, done.GetProperty("xpAwarded").GetInt32());

        var empty = await SendAsync(client, HttpMethod.Post, "/api/v1/interns/tasks", token, new { title = "  " });
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
    }
}

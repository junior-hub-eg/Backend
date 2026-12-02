using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using JuniorHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

/// <summary>Helpers for the task flow of 1–2 Dec 2026, shared by the internship tests.</summary>
internal static class InternTaskFlow
{
    public static readonly byte[] Png =
        [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0x0D, 0x49, 0x48, 0x44, 0x52, 0, 0, 0, 1, 0, 0, 0, 1];

    public static async Task<string> MonitorTokenAsync(ApiFactory factory, HttpClient client, Guid monitorId)
    {
        using var scope = factory.Services.CreateScope();
        var email = await scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>().Users
            .Where(u => u.Id == monitorId).Select(u => u.Email).SingleAsync();
        return await client.LoginForTokenAsync(email);
    }

    public static async Task<(Guid SquadId, Guid MeId, Guid MonitorId)> SquadAsync(HttpClient client, string token)
    {
        var squad = await (await client.GetAsync("/api/v1/interns/squad", token)).JsonAsync();
        var me = squad.GetProperty("members").EnumerateArray().Single(m => m.GetProperty("isMe").GetBoolean()).GetProperty("studentId").GetGuid();
        return (squad.GetProperty("id").GetGuid(), me, squad.GetProperty("monitor").GetProperty("id").GetGuid());
    }

    public static async Task<List<JsonElement>> MyTasksAsync(HttpClient client, string token)
    {
        var board = await (await client.GetAsync("/api/v1/interns/tasks", token)).JsonAsync();
        return board.GetProperty("columns").EnumerateArray().SelectMany(c => c.GetProperty("tasks").EnumerateArray())
            .Where(t => t.GetProperty("isMine").GetBoolean()).ToList();
    }

    public static Task<HttpResponseMessage> AddTaskAsync(HttpClient client, string monitor, Guid squadId, Guid studentId, string title, DateOnly? due = null) =>
        SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/squads/{squadId}/tasks", monitor,
            new { title, assigneeStudentId = studentId, storyPoints = 2, dueDate = due ?? DateOnly.FromDateTime(DateTime.UtcNow).AddDays(5) });

    public static async Task<HttpResponseMessage> EvidenceAsync(HttpClient client, string token, Guid taskId, string? url, bool withImage = true)
    {
        var form = new MultipartFormDataContent();
        if (url is not null) form.Add(new StringContent(url), "url");
        if (withImage) form.Add(new ByteArrayContent(Png), "screenshot", "screen.png");
        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/interns/tasks/{taskId}/evidence") { Content = form };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await client.SendAsync(request);
    }

    /// <summary>Every own task to Done the new way: evidence from the student, then the monitor approves.</summary>
    public static async Task FinishMyTasksAsync(HttpClient client, string token, string monitor)
    {
        var (squadId, me, _) = await SquadAsync(client, token);
        var mine = await MyTasksAsync(client, token);
        if (mine.Count == 0)
        {
            (await AddTaskAsync(client, monitor, squadId, me, "My part")).EnsureSuccessStatusCode();
            mine = await MyTasksAsync(client, token);
        }
        foreach (var task in mine.Where(t => t.GetProperty("status").GetString() != "Done"))
        {
            var id = task.GetProperty("id").GetGuid();
            if (task.GetProperty("status").GetString() != "Review")
                (await EvidenceAsync(client, token, id, "https://github.com/junior-hub-eg/demo/pull/1")).EnsureSuccessStatusCode();
            (await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/tasks/{id}/approve", monitor)).EnsureSuccessStatusCode();
        }
    }

    /// <summary>The squad's demo video (phase E, 3 Dec 2026), needed before anyone submits.</summary>
    public static async Task AddDemoAsync(HttpClient client, string token, string url = "https://youtu.be/demo-123") =>
        (await SendAsync(client, HttpMethod.Put, "/api/v1/interns/project/demo", token, new { url })).EnsureSuccessStatusCode();
}

/// <summary>
/// Decisions of 1–2 Dec 2026: only the admin and the monitor write tasks, each with a deadline. The student moves their own
/// task, sends it to Review with a link and a screenshot, and only the monitor marks it Done (or returns it). A task past its
/// deadline is Late: the student cannot move it; the monitor may extend it once.
/// </summary>
public sealed class TaskWorkflowApiTests
{
    private static async Task<string> CodeAsync(HttpResponseMessage response) =>
        (await response.JsonAsync()).GetProperty("code").GetString()!;

    private static async Task<(ApiFactory Factory, HttpClient Client, string Student, string Monitor, Guid SquadId, Guid Me)> SetUpAsync()
    {
        var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var student = await client.LoginWithTrackAsync(trackCode: "FRONTEND");
        var (squadId, me, monitorId) = await InternTaskFlow.SquadAsync(client, student);
        var monitor = await InternTaskFlow.MonitorTokenAsync(factory, client, monitorId);
        return (factory, client, student, monitor, squadId, me);
    }

    [Fact]
    public async Task Students_do_not_write_tasks_the_monitor_does_with_a_deadline()
    {
        var (factory, client, student, monitor, squadId, me) = await SetUpAsync();
        await using var _ = factory;

        var own = await SendAsync(client, HttpMethod.Post, "/api/v1/interns/tasks", student, new { title = "My own idea" });
        Assert.Equal(HttpStatusCode.Forbidden, own.StatusCode);
        Assert.Equal("TASKS_BY_MENTOR", await CodeAsync(own));

        var due = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(3);
        var added = await InternTaskFlow.AddTaskAsync(client, monitor, squadId, me, "Build the login page", due);
        Assert.Equal(HttpStatusCode.OK, added.StatusCode);
        var task = (await InternTaskFlow.MyTasksAsync(client, student)).Single(t => t.GetProperty("title").GetString() == "Build the login page");
        Assert.Equal("ToDo", task.GetProperty("status").GetString());
        Assert.Equal(due.ToString("yyyy-MM-dd"), task.GetProperty("dueDate").GetString());
        Assert.Equal(3, task.GetProperty("daysLeft").GetInt32());
        Assert.False(task.GetProperty("isLate").GetBoolean());

        // A deadline in the past, or a student outside the squad, is refused.
        Assert.Equal(HttpStatusCode.BadRequest,
            (await InternTaskFlow.AddTaskAsync(client, monitor, squadId, me, "Too late", DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await InternTaskFlow.AddTaskAsync(client, monitor, squadId, Guid.NewGuid(), "Stranger")).StatusCode);

        // Another mentor cannot add tasks to this squad.
        using var scope = factory.Services.CreateScope();
        var other = await scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>().Users
            .Where(u => u.Role == JuniorHub.Domain.Enums.UserRole.Mentor && u.Email != null)
            .Select(u => new { u.Id, u.Email }).ToListAsync();
        var monitorId = (await InternTaskFlow.SquadAsync(client, student)).MonitorId;
        var stranger = other.First(u => u.Id != monitorId);
        var strangerToken = await client.LoginForTokenAsync(stranger.Email);
        Assert.Equal(HttpStatusCode.NotFound, (await InternTaskFlow.AddTaskAsync(client, strangerToken, squadId, me, "Not mine")).StatusCode);
    }

    [Fact]
    public async Task Review_needs_a_link_and_a_screenshot_and_only_the_monitor_marks_it_done()
    {
        var (factory, client, student, monitor, squadId, me) = await SetUpAsync();
        await using var _ = factory;
        (await InternTaskFlow.AddTaskAsync(client, monitor, squadId, me, "Navbar")).EnsureSuccessStatusCode();
        var id = (await InternTaskFlow.MyTasksAsync(client, student)).Single(t => t.GetProperty("title").GetString() == "Navbar").GetProperty("id").GetGuid();

        // The student moves it to In progress, but not to Review or Done by dragging.
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, HttpMethod.Patch, $"/api/v1/interns/tasks/{id}", student, new { status = "InProgress" })).StatusCode);
        Assert.Equal("TASK_NEEDS_EVIDENCE", await CodeAsync(await SendAsync(client, HttpMethod.Patch, $"/api/v1/interns/tasks/{id}", student, new { status = "Review" })));
        Assert.Equal("TASK_DONE_BY_MENTOR", await CodeAsync(await SendAsync(client, HttpMethod.Patch, $"/api/v1/interns/tasks/{id}", student, new { status = "Done" })));

        // Evidence needs both a link and a screenshot.
        Assert.Equal(HttpStatusCode.BadRequest, (await InternTaskFlow.EvidenceAsync(client, student, id, "https://github.com/x/y/pull/2", withImage: false)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await InternTaskFlow.EvidenceAsync(client, student, id, null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await InternTaskFlow.EvidenceAsync(client, student, id, "not a link")).StatusCode);
        var sent = await (await InternTaskFlow.EvidenceAsync(client, student, id, "https://github.com/x/y/pull/2")).JsonAsync();
        Assert.Equal("Review", sent.GetProperty("status").GetString());
        var inReview = (await InternTaskFlow.MyTasksAsync(client, student)).Single(t => t.GetProperty("id").GetGuid() == id);
        Assert.Equal("https://github.com/x/y/pull/2", inReview.GetProperty("evidenceUrl").GetString());
        var image = inReview.GetProperty("evidenceImageUrl").GetString()!;
        var opened = await client.GetAsync(image);
        Assert.Equal(HttpStatusCode.OK, opened.StatusCode);
        Assert.Equal(InternTaskFlow.Png, await opened.Content.ReadAsByteArrayAsync());

        // The monitor's board shows the deadline, the link and the screenshot.
        var detail = await (await client.GetAsync($"/api/v1/monitor/squads/{squadId}/detail", monitor)).JsonAsync();
        var row = detail.GetProperty("board").EnumerateArray().Single(t => t.GetProperty("id").GetGuid() == id);
        Assert.Equal("Review", row.GetProperty("status").GetString());
        Assert.Equal("https://github.com/x/y/pull/2", row.GetProperty("evidenceUrl").GetString());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(row.GetProperty("evidenceImageUrl").GetString()!)).StatusCode);
        Assert.Equal(JsonValueKind.String, row.GetProperty("dueDate").ValueKind);

        // The monitor returns it with a comment, then approves it: Done, with the TaskDone XP.
        var returned = await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/tasks/{id}/return", monitor, new { comment = "Make it work on phones too." });
        Assert.Equal(HttpStatusCode.OK, returned.StatusCode);
        var back = (await InternTaskFlow.MyTasksAsync(client, student)).Single(t => t.GetProperty("id").GetGuid() == id);
        Assert.Equal("InProgress", back.GetProperty("status").GetString());
        Assert.Equal("Make it work on phones too.", back.GetProperty("returnComment").GetString());
        Assert.Equal("TASK_NOT_IN_REVIEW", await CodeAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/tasks/{id}/approve", monitor)));

        (await InternTaskFlow.EvidenceAsync(client, student, id, "https://github.com/x/y/pull/3")).EnsureSuccessStatusCode();
        var xpBefore = (await (await client.GetAsync("/api/v1/hub", student)).JsonAsync()).GetProperty("totalXp").GetInt32();
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/tasks/{id}/approve", monitor)).StatusCode);
        Assert.Equal("Done", (await InternTaskFlow.MyTasksAsync(client, student)).Single(t => t.GetProperty("id").GetGuid() == id).GetProperty("status").GetString());
        Assert.True((await (await client.GetAsync("/api/v1/hub", student)).JsonAsync()).GetProperty("totalXp").GetInt32() > xpBefore);

        // An approved task stays Done.
        Assert.Equal("TASK_ALREADY_DONE", await CodeAsync(await SendAsync(client, HttpMethod.Patch, $"/api/v1/interns/tasks/{id}", student, new { status = "InProgress" })));
    }

    [Fact]
    public async Task A_late_task_is_locked_and_the_monitor_extends_it_only_once()
    {
        var (factory, client, student, monitor, squadId, me) = await SetUpAsync();
        await using var _ = factory;
        (await InternTaskFlow.AddTaskAsync(client, monitor, squadId, me, "Footer")).EnsureSuccessStatusCode();
        var id = (await InternTaskFlow.MyTasksAsync(client, student)).Single(t => t.GetProperty("title").GetString() == "Footer").GetProperty("id").GetGuid();

        async Task MakeLateAsync()
        {
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
            var task = await db.SquadTasks.SingleAsync(t => t.Id == id);
            task.DueUtc = DateTime.UtcNow.AddDays(-1);
            await db.SaveChangesAsync();
        }

        await MakeLateAsync();
        var late = (await InternTaskFlow.MyTasksAsync(client, student)).Single(t => t.GetProperty("id").GetGuid() == id);
        Assert.True(late.GetProperty("isLate").GetBoolean());
        Assert.True(late.GetProperty("canExtend").GetBoolean());
        Assert.Equal("TASK_LATE", await CodeAsync(await SendAsync(client, HttpMethod.Patch, $"/api/v1/interns/tasks/{id}", student, new { status = "InProgress" })));
        Assert.Equal("TASK_LATE", await CodeAsync(await InternTaskFlow.EvidenceAsync(client, student, id, "https://github.com/x/y/pull/4")));

        // Extended once: open again, marked as extended.
        var newDue = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/tasks/{id}/extend", monitor, new { dueDate = newDue })).StatusCode);
        var extended = (await InternTaskFlow.MyTasksAsync(client, student)).Single(t => t.GetProperty("id").GetGuid() == id);
        Assert.False(extended.GetProperty("isLate").GetBoolean());
        Assert.True(extended.GetProperty("extended").GetBoolean());
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, HttpMethod.Patch, $"/api/v1/interns/tasks/{id}", student, new { status = "InProgress" })).StatusCode);

        // Late again: locked for good, and it does not stop the project being submitted.
        await MakeLateAsync();
        Assert.Equal("TASK_EXTENSION_USED", await CodeAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/tasks/{id}/extend", monitor, new { dueDate = newDue })));
        var locked = (await InternTaskFlow.MyTasksAsync(client, student)).Single(t => t.GetProperty("id").GetGuid() == id);
        Assert.False(locked.GetProperty("canExtend").GetBoolean());

        foreach (var task in (await InternTaskFlow.MyTasksAsync(client, student))
                     .Where(t => t.GetProperty("id").GetGuid() != id && t.GetProperty("status").GetString() != "Done"))
        {
            var taskId = task.GetProperty("id").GetGuid();
            if (task.GetProperty("status").GetString() != "Review")
                (await InternTaskFlow.EvidenceAsync(client, student, taskId, "https://github.com/x/y/pull/5")).EnsureSuccessStatusCode();
            (await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/tasks/{taskId}/approve", monitor)).EnsureSuccessStatusCode();
        }
        await InternTaskFlow.AddDemoAsync(client, student);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, HttpMethod.Post, "/api/v1/interns/project/submit", student)).StatusCode);
    }

    [Fact]
    public async Task The_revision_task_of_a_changes_request_is_due_in_three_days()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        string[] members = [ApiFactory.DemoEmail, "omar.khaled@juniorhub.demo", "nour.hassan@juniorhub.demo", "youssef.adel@juniorhub.demo"];
        var tokens = new List<string> { await client.LoginWithTrackAsync(trackCode: "FRONTEND") };
        foreach (var email in members.Skip(1)) tokens.Add(await client.LoginForTokenAsync(email));
        var (squadId, _, monitorId) = await InternTaskFlow.SquadAsync(client, tokens[0]);
        var monitor = await InternTaskFlow.MonitorTokenAsync(factory, client, monitorId);
        await InternTaskFlow.AddDemoAsync(client, tokens[0]);

        foreach (var token in tokens)
        {
            await InternTaskFlow.FinishMyTasksAsync(client, token, monitor);
            (await SendAsync(client, HttpMethod.Post, "/api/v1/interns/project/submit", token)).EnsureSuccessStatusCode();
        }
        (await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/squads/{squadId}/review", monitor,
            new { decision = "ChangesRequested", feedback = "Add a README." })).EnsureSuccessStatusCode();

        var revision = (await InternTaskFlow.MyTasksAsync(client, tokens[0])).Single(t => t.GetProperty("status").GetString() == "ToDo");
        Assert.Equal(3, revision.GetProperty("daysLeft").GetInt32());
    }
}

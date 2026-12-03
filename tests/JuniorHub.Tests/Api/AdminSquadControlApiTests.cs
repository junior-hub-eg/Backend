using System.Net;
using System.Text.Json;
using JuniorHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

/// <summary>
/// Decision of 2 Dec 2026: the admin controls everything in a squad and its project. On top of the monitor change, members
/// and the project, the admin edits, reassigns and deletes tasks, approves, returns or extends them like the monitor, and
/// changes a sprint's dates.
/// </summary>
public sealed class AdminSquadControlApiTests
{
    private static async Task<string> CodeAsync(HttpResponseMessage response) =>
        (await response.JsonAsync()).GetProperty("code").GetString()!;

    private static async Task<(ApiFactory Factory, HttpClient Client, string Admin, string Student, string Monitor, Guid SquadId, Guid Me)> SetUpAsync()
    {
        var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var student = await client.LoginWithTrackAsync(trackCode: "FRONTEND");
        var (squadId, me, monitorId) = await InternTaskFlow.SquadAsync(client, student);
        var monitor = await InternTaskFlow.MonitorTokenAsync(factory, client, monitorId);
        var admin = await client.AdminTokenAsync();
        return (factory, client, admin, student, monitor, squadId, me);
    }

    private static async Task<JsonElement> FullAsync(HttpClient client, string admin, Guid squadId) =>
        await (await client.GetAsync($"/api/v1/admin/squads/{squadId}/full", admin)).JsonAsync();

    private static async Task<Guid> TaskIdAsync(HttpClient client, string student, string title) =>
        (await InternTaskFlow.MyTasksAsync(client, student)).Single(t => t.GetProperty("title").GetString() == title).GetProperty("id").GetGuid();

    [Fact]
    public async Task The_admin_edits_reassigns_and_deletes_a_task()
    {
        var (factory, client, admin, student, monitor, squadId, me) = await SetUpAsync();
        await using var _ = factory;
        (await InternTaskFlow.AddTaskAsync(client, monitor, squadId, me, "Header")).EnsureSuccessStatusCode();
        var id = await TaskIdAsync(client, student, "Header");

        var due = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(9);
        var edited = await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/tasks/{id}", admin,
            new { title = "Header and menu", description = "Both on phones", storyPoints = 5, dueDate = due });
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        var row = (await edited.JsonAsync()).GetProperty("tasks").EnumerateArray().Single(t => t.GetProperty("id").GetGuid() == id);
        Assert.Equal("Header and menu", row.GetProperty("title").GetString());
        Assert.Equal(5, row.GetProperty("storyPoints").GetInt32());
        Assert.Equal(due.ToString("yyyy-MM-dd"), row.GetProperty("dueDate").GetString());
        Assert.Equal(9, row.GetProperty("daysLeft").GetInt32());

        // Bad values are refused.
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/tasks/{id}", admin, new { title = "" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/tasks/{id}", admin, new { storyPoints = 40 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/tasks/{id}", admin,
            new { dueDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-2) })).StatusCode);
        Assert.Equal("NOT_A_SQUAD_MEMBER", await CodeAsync(await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/tasks/{id}", admin,
            new { assigneeStudentId = Guid.NewGuid() })));

        // Reassigned to a teammate: it leaves the student's own tasks.
        var mate = (await FullAsync(client, admin, squadId)).GetProperty("members").EnumerateArray()
            .Select(m => m.GetProperty("studentId").GetGuid()).First(s => s != me);
        (await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/tasks/{id}", admin, new { assigneeStudentId = mate })).EnsureSuccessStatusCode();
        Assert.DoesNotContain(await InternTaskFlow.MyTasksAsync(client, student), t => t.GetProperty("id").GetGuid() == id);

        // Deleted.
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(client, HttpMethod.Delete, $"/api/v1/admin/tasks/{id}", admin)).StatusCode);
        Assert.DoesNotContain((await FullAsync(client, admin, squadId)).GetProperty("tasks").EnumerateArray(), t => t.GetProperty("id").GetGuid() == id);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(client, HttpMethod.Delete, $"/api/v1/admin/tasks/{id}", admin)).StatusCode);

        // Only the admin.
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/tasks/{Guid.NewGuid()}", monitor, new { title = "x" })).StatusCode);
    }

    [Fact]
    public async Task The_admin_reviews_a_task_like_the_monitor_and_sees_the_evidence()
    {
        var (factory, client, admin, student, monitor, squadId, me) = await SetUpAsync();
        await using var _ = factory;
        (await InternTaskFlow.AddTaskAsync(client, monitor, squadId, me, "Cards")).EnsureSuccessStatusCode();
        var id = await TaskIdAsync(client, student, "Cards");
        (await InternTaskFlow.EvidenceAsync(client, student, id, "https://github.com/x/y/pull/4")).EnsureSuccessStatusCode();

        var row = (await FullAsync(client, admin, squadId)).GetProperty("tasks").EnumerateArray().Single(t => t.GetProperty("id").GetGuid() == id);
        Assert.Equal("https://github.com/x/y/pull/4", row.GetProperty("evidenceUrl").GetString());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(row.GetProperty("evidenceImageUrl").GetString()!)).StatusCode);

        var returned = await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/tasks/{id}/return", admin, new { comment = "Round the corners." });
        Assert.Equal(HttpStatusCode.OK, returned.StatusCode);
        Assert.Equal("Round the corners.", (await InternTaskFlow.MyTasksAsync(client, student)).Single(t => t.GetProperty("id").GetGuid() == id)
            .GetProperty("returnComment").GetString());

        (await InternTaskFlow.EvidenceAsync(client, student, id, "https://github.com/x/y/pull/5")).EnsureSuccessStatusCode();
        var xpBefore = (await (await client.GetAsync("/api/v1/hub", student)).JsonAsync()).GetProperty("totalXp").GetInt32();
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/tasks/{id}/approve", admin)).StatusCode);
        Assert.Equal("Done", (await InternTaskFlow.MyTasksAsync(client, student)).Single(t => t.GetProperty("id").GetGuid() == id).GetProperty("status").GetString());
        Assert.True((await (await client.GetAsync("/api/v1/hub", student)).JsonAsync()).GetProperty("totalXp").GetInt32() > xpBefore);
        Assert.Equal("TASK_NOT_IN_REVIEW", await CodeAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/tasks/{id}/approve", admin)));
    }

    [Fact]
    public async Task The_admin_extends_a_late_task_and_a_new_deadline_unlocks_it()
    {
        var (factory, client, admin, student, monitor, squadId, me) = await SetUpAsync();
        await using var _ = factory;
        (await InternTaskFlow.AddTaskAsync(client, monitor, squadId, me, "Footer")).EnsureSuccessStatusCode();
        (await InternTaskFlow.AddTaskAsync(client, monitor, squadId, me, "Sidebar")).EnsureSuccessStatusCode();
        var footer = await TaskIdAsync(client, student, "Footer");
        var sidebar = await TaskIdAsync(client, student, "Sidebar");
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
            foreach (var task in await db.SquadTasks.Where(t => t.Id == footer || t.Id == sidebar).ToListAsync())
                task.DueUtc = DateTime.UtcNow.AddDays(-1);
            await db.SaveChangesAsync();
        }

        var late = (await FullAsync(client, admin, squadId)).GetProperty("tasks").EnumerateArray().Single(t => t.GetProperty("id").GetGuid() == footer);
        Assert.True(late.GetProperty("isLate").GetBoolean());
        Assert.True(late.GetProperty("canExtend").GetBoolean());

        var due = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/tasks/{footer}/extend", admin, new { dueDate = due })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, HttpMethod.Patch, $"/api/v1/interns/tasks/{footer}", student, new { status = "InProgress" })).StatusCode);

        // The admin's own edit of the deadline also unlocks a late task, even after the one extension.
        (await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/tasks/{sidebar}", admin, new { dueDate = due })).EnsureSuccessStatusCode();
        var mine = (await InternTaskFlow.MyTasksAsync(client, student)).Single(t => t.GetProperty("id").GetGuid() == sidebar);
        Assert.False(mine.GetProperty("isLate").GetBoolean());
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, HttpMethod.Patch, $"/api/v1/interns/tasks/{sidebar}", student, new { status = "InProgress" })).StatusCode);
    }

    [Fact]
    public async Task The_admin_changes_a_sprints_name_and_dates()
    {
        var (factory, client, admin, _, _, squadId, _) = await SetUpAsync();
        await using var __ = factory;
        var sprint = (await FullAsync(client, admin, squadId)).GetProperty("sprints").EnumerateArray().Last();
        var id = sprint.GetProperty("id").GetGuid();
        var start = DateOnly.Parse(sprint.GetProperty("startDate").GetString()!);
        var end = start.AddDays(20);

        var changed = await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/sprints/{id}", admin, new { name = "Sprint Alpha", endDate = end });
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        var row = (await changed.JsonAsync()).GetProperty("sprints").EnumerateArray().Single(s => s.GetProperty("id").GetGuid() == id);
        Assert.Equal("Sprint Alpha", row.GetProperty("name").GetString());
        Assert.Equal(end.ToString("yyyy-MM-dd"), row.GetProperty("endDate").GetString());

        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/sprints/{id}", admin,
            new { endDate = start.AddDays(-1) })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/sprints/{id}", admin, new { name = " " })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/sprints/{Guid.NewGuid()}", admin, new { name = "x" })).StatusCode);
    }
}

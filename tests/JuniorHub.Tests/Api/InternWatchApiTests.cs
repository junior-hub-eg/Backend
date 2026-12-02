using System.Net;
using System.Text.Json;
using JuniorHub.Application.Common;
using JuniorHub.Application.Interns;
using JuniorHub.Domain.Enums;
using JuniorHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

/// <summary>
/// Phase D (decisions of 1 Dec 2026): deadline reminders the day before and the day itself, a Blocked button that tells
/// the monitor, inactivity alerts, the squad-at-risk flag and leave requests that move the deadlines.
/// </summary>
public sealed class InternWatchApiTests
{
    private static DateOnly Today => SchoolCalendar.Today(TimeProvider.System);

    private static async Task<string> CodeAsync(HttpResponseMessage response) =>
        (await response.JsonAsync()).GetProperty("code").GetString()!;

    private static async Task RunWatchAsync(ApiFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<InternWatchJob>().RunAsync(CancellationToken.None);
    }

    private static async Task DbAsync(ApiFactory factory, Func<JuniorHubDbContext, Task> change)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
        await change(db);
        await db.SaveChangesAsync();
    }

    private static async Task<List<JsonElement>> NotificationsAsync(HttpClient client, string token, string type) =>
        (await (await client.GetAsync("/api/v1/notifications?limit=100", token)).JsonAsync()).EnumerateArray()
            .Where(n => n.GetProperty("type").GetString() == type).ToList();

    private static async Task<Guid> AddTaskAsync(HttpClient client, string monitor, Guid squadId, Guid studentId, string title, DateOnly due)
    {
        var added = await InternTaskFlow.AddTaskAsync(client, monitor, squadId, studentId, title, due);
        Assert.Equal(HttpStatusCode.OK, added.StatusCode);
        return (await added.JsonAsync()).GetProperty("id").GetGuid();
    }

    private static async Task<JsonElement> MyTaskAsync(HttpClient client, string student, Guid taskId) =>
        (await InternTaskFlow.MyTasksAsync(client, student)).Single(t => t.GetProperty("id").GetGuid() == taskId);

    [Fact]
    public async Task The_student_marks_a_task_blocked_and_the_monitor_is_told_and_can_clear_it()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var student = await client.LoginWithTrackAsync(trackCode: "FRONTEND");
        var (squadId, me, monitorId) = await InternTaskFlow.SquadAsync(client, student);
        var monitor = await InternTaskFlow.MonitorTokenAsync(factory, client, monitorId);
        var taskId = await AddTaskAsync(client, monitor, squadId, me, "Build the login form", Today.AddDays(4));

        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(client, HttpMethod.Post, $"/api/v1/interns/tasks/{taskId}/block", student, new { reason = " " })).StatusCode);
        var blocked = await SendAsync(client, HttpMethod.Post, $"/api/v1/interns/tasks/{taskId}/block", student, new { reason = "The API returns 500 on login." });
        Assert.Equal(HttpStatusCode.OK, blocked.StatusCode);
        var task = await MyTaskAsync(client, student, taskId);
        Assert.Equal("The API returns 500 on login.", task.GetProperty("blockedReason").GetString());

        var told = Assert.Single(await NotificationsAsync(client, monitor, "TaskBlocked"));
        Assert.Contains("Build the login form", told.GetProperty("extraText").GetString());

        // A teammate's task is not theirs to block.
        var mate = (await (await client.GetAsync("/api/v1/interns/squad", student)).JsonAsync()).GetProperty("members").EnumerateArray()
            .Select(m => m.GetProperty("studentId").GetGuid()).First(id => id != me);
        var theirs = await AddTaskAsync(client, monitor, squadId, mate, "Their task", Today.AddDays(4));
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(client, HttpMethod.Post, $"/api/v1/interns/tasks/{theirs}/block", student, new { reason = "x" })).StatusCode);

        // The monitor clears it; the board shows it free again.
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/tasks/{taskId}/unblock", monitor)).StatusCode);
        Assert.Equal(JsonValueKind.Null, (await MyTaskAsync(client, student, taskId)).GetProperty("blockedReason").ValueKind);
        Assert.Single(await NotificationsAsync(client, student, "TaskUnblocked"));

        // The student can also clear their own block.
        (await SendAsync(client, HttpMethod.Post, $"/api/v1/interns/tasks/{taskId}/block", student, new { reason = "Waiting for the design." })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, HttpMethod.Delete, $"/api/v1/interns/tasks/{taskId}/block", student)).StatusCode);
        Assert.Equal(JsonValueKind.Null, (await MyTaskAsync(client, student, taskId)).GetProperty("blockedReason").ValueKind);
    }

    [Fact]
    public async Task Deadline_reminders_come_the_day_before_and_the_day_itself_once()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var student = await client.LoginWithTrackAsync(trackCode: "FRONTEND");
        var (squadId, me, monitorId) = await InternTaskFlow.SquadAsync(client, student);
        var monitor = await InternTaskFlow.MonitorTokenAsync(factory, client, monitorId);
        await AddTaskAsync(client, monitor, squadId, me, "Due tomorrow task", Today.AddDays(1));
        await AddTaskAsync(client, monitor, squadId, me, "Due today task", Today);
        await AddTaskAsync(client, monitor, squadId, me, "Due next week task", Today.AddDays(7));

        await RunWatchAsync(factory);
        await RunWatchAsync(factory);

        var tomorrow = await NotificationsAsync(client, student, "TaskDueTomorrow");
        Assert.Single(tomorrow, n => n.GetProperty("extraText").GetString() == "Due tomorrow task");
        var today = await NotificationsAsync(client, student, "TaskDueToday");
        Assert.Single(today, n => n.GetProperty("extraText").GetString() == "Due today task");
        Assert.DoesNotContain(tomorrow.Concat(today), n => n.GetProperty("extraText").GetString() == "Due next week task");
        Assert.DoesNotContain(tomorrow, n => n.GetProperty("extraText").GetString() == "Due today task");
    }

    [Fact]
    public async Task An_idle_member_is_nudged_and_the_monitor_alerted_once()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var student = await client.LoginWithTrackAsync(trackCode: "FRONTEND");
        var (squadId, me, monitorId) = await InternTaskFlow.SquadAsync(client, student);
        var monitor = await InternTaskFlow.MonitorTokenAsync(factory, client, monitorId);
        var name = (await (await client.GetAsync("/api/v1/interns/squad", student)).JsonAsync()).GetProperty("members").EnumerateArray()
            .Single(m => m.GetProperty("isMe").GetBoolean()).GetProperty("fullName").GetString()!;

        var longAgo = DateTime.UtcNow.AddDays(-8);
        await DbAsync(factory, async db =>
        {
            foreach (var m in await db.SquadMembers.Where(m => m.SquadId == squadId && m.StudentId == me).ToListAsync()) m.JoinedUtc = longAgo;
            foreach (var t in await db.SquadTasks.Where(t => t.AssigneeStudentId == me).ToListAsync()) t.UpdatedUtc = longAgo;
        });

        await RunWatchAsync(factory);
        await RunWatchAsync(factory);

        Assert.Single(await NotificationsAsync(client, student, "InactiveNudge"));
        Assert.Single(await NotificationsAsync(client, monitor, "MemberInactive"), n => n.GetProperty("extraText").GetString() == name);
    }

    [Fact]
    public async Task A_squad_with_late_tasks_is_at_risk_until_they_are_on_time_again()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var student = await client.LoginWithTrackAsync(trackCode: "FRONTEND");
        var admin = await client.AdminTokenAsync();
        var (squadId, me, monitorId) = await InternTaskFlow.SquadAsync(client, student);
        var monitor = await InternTaskFlow.MonitorTokenAsync(factory, client, monitorId);
        var first = await AddTaskAsync(client, monitor, squadId, me, "Late one", Today.AddDays(3));
        var second = await AddTaskAsync(client, monitor, squadId, me, "Late two", Today.AddDays(3));

        await DbAsync(factory, async db =>
        {
            foreach (var t in await db.SquadTasks.Where(t => t.Id == first || t.Id == second).ToListAsync()) t.DueUtc = DateTime.UtcNow.AddDays(-3);
        });
        await RunWatchAsync(factory);

        var squad = await (await client.GetAsync($"/api/v1/admin/squads/{squadId}/full", admin)).JsonAsync();
        Assert.Contains("LateTasks", squad.GetProperty("riskReasons").EnumerateArray().Select(r => r.GetString()));
        Assert.NotEqual(JsonValueKind.Null, squad.GetProperty("atRiskSinceUtc").ValueKind);
        Assert.Single(await NotificationsAsync(client, monitor, "SquadAtRisk"));

        await DbAsync(factory, async db =>
        {
            foreach (var t in await db.SquadTasks.Where(t => t.DueUtc < DateTime.UtcNow && t.Status != SquadTaskStatus.Done).ToListAsync())
                t.DueUtc = DateTime.UtcNow.AddDays(5);
        });
        await RunWatchAsync(factory);
        squad = await (await client.GetAsync($"/api/v1/admin/squads/{squadId}/full", admin)).JsonAsync();
        Assert.DoesNotContain("LateTasks", squad.GetProperty("riskReasons").EnumerateArray().Select(r => r.GetString()));
    }

    [Fact]
    public async Task An_approved_leave_moves_the_open_deadlines_from_its_first_day()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var student = await client.LoginWithTrackAsync(trackCode: "FRONTEND");
        var admin = await client.AdminTokenAsync();
        var (squadId, me, monitorId) = await InternTaskFlow.SquadAsync(client, student);
        var monitor = await InternTaskFlow.MonitorTokenAsync(factory, client, monitorId);
        var before = await AddTaskAsync(client, monitor, squadId, me, "Before the leave", Today);
        var during = await AddTaskAsync(client, monitor, squadId, me, "During the leave", Today.AddDays(2));
        var after = await AddTaskAsync(client, monitor, squadId, me, "After the leave", Today.AddDays(8));

        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(client, HttpMethod.Post, "/api/v1/interns/leave", student,
            new { startDate = Today.AddDays(3), endDate = Today.AddDays(1), reason = "Exams" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(client, HttpMethod.Post, "/api/v1/interns/leave", student,
            new { startDate = Today.AddDays(-2), endDate = Today, reason = "Exams" })).StatusCode);

        var asked = await SendAsync(client, HttpMethod.Post, "/api/v1/interns/leave", student,
            new { startDate = Today.AddDays(1), endDate = Today.AddDays(3), reason = "School exams" });
        Assert.Equal(HttpStatusCode.OK, asked.StatusCode);
        var leave = await asked.JsonAsync();
        Assert.Equal("Pending", leave.GetProperty("status").GetString());
        Assert.Equal(3, leave.GetProperty("days").GetInt32());
        var leaveId = leave.GetProperty("id").GetGuid();

        // One open request at a time for the same days.
        Assert.Equal("LEAVE_OVERLAPS", await CodeAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/interns/leave", student,
            new { startDate = Today.AddDays(2), endDate = Today.AddDays(4), reason = "Again" })));

        Assert.Single(await NotificationsAsync(client, monitor, "LeaveRequested"));
        var pending = await (await client.GetAsync("/api/v1/monitor/leave-requests", monitor)).JsonAsync();
        Assert.Contains(pending.EnumerateArray(), l => l.GetProperty("id").GetGuid() == leaveId);
        var all = await (await client.GetAsync("/api/v1/admin/leave-requests", admin)).JsonAsync();
        Assert.Contains(all.EnumerateArray(), l => l.GetProperty("id").GetGuid() == leaveId);

        var decided = await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/leave-requests/{leaveId}/decide", monitor,
            new { approve = true, note = "Good luck!" });
        Assert.Equal(HttpStatusCode.OK, decided.StatusCode);
        Assert.Equal("Approved", (await decided.JsonAsync()).GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/leave-requests/{leaveId}/decide", monitor,
            new { approve = false })).StatusCode);

        async Task<DateOnly> DueAsync(Guid id) => DateOnly.Parse((await MyTaskAsync(client, student, id)).GetProperty("dueDate").GetString()!);
        Assert.Equal(Today, await DueAsync(before));
        Assert.Equal(Today.AddDays(5), await DueAsync(during));
        Assert.Equal(Today.AddDays(11), await DueAsync(after));
        Assert.Single(await NotificationsAsync(client, student, "LeaveApproved"));

        var mine = await (await client.GetAsync("/api/v1/interns/leave", student)).JsonAsync();
        Assert.Equal("Approved", mine.EnumerateArray().Single(l => l.GetProperty("id").GetGuid() == leaveId).GetProperty("status").GetString());

        // A pending request can be withdrawn.
        var other = await (await SendAsync(client, HttpMethod.Post, "/api/v1/interns/leave", student,
            new { startDate = Today.AddDays(10), endDate = Today.AddDays(10), reason = "Family trip" })).JsonAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(client, HttpMethod.Delete, $"/api/v1/interns/leave/{other.GetProperty("id").GetGuid()}", student)).StatusCode);
    }
}

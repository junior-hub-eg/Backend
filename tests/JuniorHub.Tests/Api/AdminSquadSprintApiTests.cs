using System.Net;
using System.Text.Json;
using JuniorHub.Domain.Enums;
using JuniorHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

/// <summary>
/// 1 Dec 2026: a squad filled from the admin "Add Member" button had its project revealed but no sprint, so no task
/// could be added ("This squad has no active sprint yet"). Every way of revealing a project now starts "Sprint 01".
/// </summary>
public sealed class AdminSquadSprintApiTests
{
    private static async Task<JsonElement> OkAsync(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return await response.JsonAsync();
    }

    private static object NewSquad(string name, string seats) => new
    {
        name, level = "Beginner", seats,
        projectTitle = "Study Buddy Planner", projectDescription = "Students plan their study week and get reminders.",
    };

    private static async Task<List<JsonElement>> SprintsAsync(HttpClient client, string admin, Guid squadId) =>
        (await OkAsync(await client.GetAsync($"/api/v1/admin/squads/{squadId}/full", admin))).GetProperty("sprints").EnumerateArray().ToList();

    [Fact]
    public async Task Filling_the_last_seat_from_add_member_starts_sprint_01_and_tasks_can_be_added()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var admin = await client.AdminTokenAsync();

        var squad = await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/admin/squads", admin, NewSquad("Planner Squad", "Frontend:1")));
        var squadId = squad.GetProperty("id").GetGuid();
        Assert.Empty(await SprintsAsync(client, admin, squadId)); // seats still open: no sprint yet

        var student = await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/admin/students", admin,
            new { fullName = "Menna Taher", email = "menna.taher@example.com", password = "Strong-Pass-123!", gender = "Female" }));
        var studentId = student.GetProperty("id").GetGuid();
        await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/squads/{squadId}/students", admin,
            new { studentId, role = "Frontend" }));

        var sprint = Assert.Single(await SprintsAsync(client, admin, squadId));
        Assert.Equal("Sprint 01", sprint.GetProperty("name").GetString());
        Assert.Equal("Active", sprint.GetProperty("status").GetString());

        var withTask = await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/squads/{squadId}/tasks", admin,
            new { title = "Build login and sign-up pages", assigneeStudentId = studentId, storyPoints = 3 }));
        Assert.Contains(withTask.GetProperty("tasks").EnumerateArray(), t => t.GetProperty("title").GetString() == "Build login and sign-up pages");
    }

    [Fact]
    public async Task A_squad_without_seats_is_revealed_with_its_sprint_at_once()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var admin = await client.AdminTokenAsync();

        var squad = await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/admin/squads", admin, NewSquad("Open Squad", "")));

        var sprint = Assert.Single(await SprintsAsync(client, admin, squad.GetProperty("id").GetGuid()));
        Assert.Equal("Active", sprint.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Complete_sprint_closes_it_today_starts_the_next_and_moves_the_unfinished_tasks()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var admin = await client.AdminTokenAsync();
        var squad = await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/admin/squads", admin, NewSquad("Sprinters", "Frontend:1")));
        var squadId = squad.GetProperty("id").GetGuid();
        var student = await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/admin/students", admin,
            new { fullName = "Nada Etman", email = "nada.etman@example.com", password = "Strong-Pass-123!", gender = "Female" }));
        var studentId = student.GetProperty("id").GetGuid();
        await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/squads/{squadId}/students", admin, new { studentId, role = "Frontend" }));
        foreach (var title in new[] { "Design login", "Build weekly view" })
            await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/squads/{squadId}/tasks", admin,
                new { title, assigneeStudentId = studentId, storyPoints = 3 }));
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
            var sprintIds = await db.Sprints.Where(p => p.SquadId == squadId).Select(p => p.Id).ToListAsync();
            var done = await db.SquadTasks.SingleAsync(t => t.Title == "Design login" && sprintIds.Contains(t.SprintId));
            Assert.True(done.MoveTo(SquadTaskStatus.Done, studentId, DateTime.UtcNow));
            await db.SaveChangesAsync();
        }

        var detail = await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/squads/{squadId}/sprints/complete", admin));

        var sprints = detail.GetProperty("sprints").EnumerateArray().ToDictionary(p => p.GetProperty("name").GetString()!);
        Assert.Equal(2, sprints.Count);
        Assert.Equal("Closed", sprints["Sprint 01"].GetProperty("status").GetString());
        Assert.Equal((1, 1), (sprints["Sprint 01"].GetProperty("tasksDone").GetInt32(), sprints["Sprint 01"].GetProperty("tasksTotal").GetInt32()));
        Assert.Equal("Active", sprints["Sprint 02"].GetProperty("status").GetString());
        Assert.Equal((0, 1), (sprints["Sprint 02"].GetProperty("tasksDone").GetInt32(), sprints["Sprint 02"].GetProperty("tasksTotal").GetInt32()));
        var start = DateOnly.Parse(sprints["Sprint 02"].GetProperty("startDate").GetString()!);
        Assert.Equal(start.AddDays(13), DateOnly.Parse(sprints["Sprint 02"].GetProperty("endDate").GetString()!));
        Assert.Equal(start, DateOnly.Parse(sprints["Sprint 01"].GetProperty("endDate").GetString()!)); // closed early: ends today

        // New tasks go to the new sprint, and the next completion makes Sprint 03.
        await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/squads/{squadId}/tasks", admin, new { title = "Test on phones" }));
        var again = await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/squads/{squadId}/sprints/complete", admin));
        var third = again.GetProperty("sprints").EnumerateArray().Single(p => p.GetProperty("status").GetString() == "Active");
        Assert.Equal(("Sprint 03", 2), (third.GetProperty("name").GetString(), third.GetProperty("tasksTotal").GetInt32()));
    }

    [Fact]
    public async Task Complete_sprint_needs_an_active_sprint()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var admin = await client.AdminTokenAsync();
        var squad = await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/admin/squads", admin, NewSquad("Still Filling", "Frontend:2")));

        var response = await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/squads/{squad.GetProperty("id").GetGuid()}/sprints/complete", admin);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("NO_ACTIVE_SPRINT", (await response.JsonAsync()).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.NotFound,
            (await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/squads/{Guid.NewGuid()}/sprints/complete", admin)).StatusCode);
    }
}

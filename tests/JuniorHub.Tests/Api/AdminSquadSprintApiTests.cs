using System.Net;
using System.Text.Json;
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
}

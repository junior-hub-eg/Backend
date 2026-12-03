using System.Net;
using System.Text.Json;
using JuniorHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

/// <summary>
/// 3 Dec 2026: the mentor controls their own squads like the admin does: the project and use cases, tasks, sprints,
/// project links and members. Creating or deleting a squad, choosing its mentor and moving a student to another squad
/// stay with the admin. Another mentor's squad answers 403 NOT_YOUR_SQUAD.
/// </summary>
public sealed class MentorSquadControlApiTests
{
    private static async Task<JsonElement> OkAsync(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return response.StatusCode == HttpStatusCode.NoContent ? default : await response.JsonAsync();
    }

    private static async Task<(ApiFactory Factory, HttpClient Client, Guid SquadId, Guid Me, string Monitor, string Other, string Student)> SetUpAsync()
    {
        var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var student = await client.LoginWithTrackAsync(trackCode: "FRONTEND");
        var (squadId, me, monitorId) = await InternTaskFlow.SquadAsync(client, student);
        var monitor = await InternTaskFlow.MonitorTokenAsync(factory, client, monitorId);
        Guid otherId;
        using (var scope = factory.Services.CreateScope())
            otherId = await scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>().Mentors
                .Where(m => m.Id != monitorId).Select(m => m.Id).FirstAsync();
        var other = await InternTaskFlow.MonitorTokenAsync(factory, client, otherId);
        return (factory, client, squadId, me, monitor, other, student);
    }

    [Fact]
    public async Task The_mentor_edits_the_project_use_cases_tasks_and_sprints_of_their_squad()
    {
        var (factory, client, squadId, me, monitor, other, _) = await SetUpAsync();
        await using var _f = factory;

        var project = await OkAsync(await SendAsync(client, HttpMethod.Put, $"/api/v1/monitor/squads/{squadId}/project", monitor,
            new { name = "Book Worms", projectTitle = "Class Library App" }));
        Assert.Equal("Book Worms", project.GetProperty("name").GetString());
        Assert.Equal("Class Library App", project.GetProperty("projectTitle").GetString());

        var useCase = await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/squads/{squadId}/use-cases", monitor,
            new { title = "Borrow a book", actor = "Student", description = "A student borrows a book.", role = "Backend" }));
        var useCaseId = useCase.GetProperty("id").GetGuid();
        Assert.Equal("Return a book", (await OkAsync(await SendAsync(client, HttpMethod.Put, $"/api/v1/monitor/use-cases/{useCaseId}", monitor,
            new { title = "Return a book", actor = "Student", description = "A student returns a book.", role = "Backend" }))).GetProperty("title").GetString());

        (await InternTaskFlow.AddTaskAsync(client, monitor, squadId, me, "Draft the shelves page")).EnsureSuccessStatusCode();
        var full = await OkAsync(await client.GetAsync($"/api/v1/monitor/squads/{squadId}/full", monitor));
        var taskId = full.GetProperty("tasks").EnumerateArray().Single(t => t.GetProperty("title").GetString() == "Draft the shelves page").GetProperty("id").GetGuid();
        var edited = await OkAsync(await SendAsync(client, HttpMethod.Put, $"/api/v1/monitor/tasks/{taskId}", monitor, new { title = "Build the shelves page", storyPoints = 5 }));
        Assert.Contains(edited.GetProperty("tasks").EnumerateArray(), t => t.GetProperty("title").GetString() == "Build the shelves page");

        var sprint = full.GetProperty("sprints").EnumerateArray().Single(s => s.GetProperty("status").GetString() == "Active");
        var renamed = await OkAsync(await SendAsync(client, HttpMethod.Put, $"/api/v1/monitor/sprints/{sprint.GetProperty("id").GetGuid()}", monitor, new { name = "Kick-off" }));
        Assert.Contains(renamed.GetProperty("sprints").EnumerateArray(), s => s.GetProperty("name").GetString() == "Kick-off");

        // Another mentor can do none of it.
        foreach (var (method, path, body) in new (HttpMethod, string, object?)[]
                 {
                     (HttpMethod.Put, $"/api/v1/monitor/squads/{squadId}/project", new { name = "Taken" }),
                     (HttpMethod.Delete, $"/api/v1/monitor/use-cases/{useCaseId}", null),
                     (HttpMethod.Put, $"/api/v1/monitor/tasks/{taskId}", new { title = "Taken" }),
                     (HttpMethod.Delete, $"/api/v1/monitor/tasks/{taskId}", null),
                     (HttpMethod.Put, $"/api/v1/monitor/sprints/{sprint.GetProperty("id").GetGuid()}", new { name = "Taken" }),
                     (HttpMethod.Post, $"/api/v1/monitor/squads/{squadId}/sprints/complete", null),
                     (HttpMethod.Get, $"/api/v1/monitor/squads/{squadId}/links", null),
                     (HttpMethod.Get, $"/api/v1/monitor/squads/{squadId}/full", null),
                     (HttpMethod.Delete, $"/api/v1/monitor/squads/{squadId}/students/{me}", null),
                 })
        {
            var refused = await SendAsync(client, method, path, other, body);
            Assert.True(refused.StatusCode == HttpStatusCode.Forbidden, $"{method} {path}: {(int)refused.StatusCode}");
        }

        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(client, HttpMethod.Delete, $"/api/v1/monitor/tasks/{taskId}", monitor)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(client, HttpMethod.Delete, $"/api/v1/monitor/use-cases/{useCaseId}", monitor)).StatusCode);

        var next = await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/squads/{squadId}/sprints/complete", monitor));
        Assert.Equal("Active", next.GetProperty("sprints").EnumerateArray().Last().GetProperty("status").GetString());
        Assert.True(next.GetProperty("sprints").GetArrayLength() > full.GetProperty("sprints").GetArrayLength());
    }

    [Fact]
    public async Task The_mentor_manages_the_project_links_and_takes_a_student_out_of_their_squad()
    {
        var (factory, client, squadId, me, monitor, _, student) = await SetUpAsync();
        await using var _f = factory;

        var links = await OkAsync(await client.GetAsync($"/api/v1/monitor/squads/{squadId}/links", monitor));
        Assert.Equal(JsonValueKind.Array, links.GetProperty("members").ValueKind);
        var saved = await OkAsync(await SendAsync(client, HttpMethod.Put, $"/api/v1/monitor/squads/{squadId}/links", monitor,
            new { links = new object[] { new { studentId = me, kind = "Figma", url = "https://www.figma.com/design/MeNtOr123/shelves" } } }));
        Assert.Contains("MeNtOr123", saved.GetRawText());

        await OkAsync(await SendAsync(client, HttpMethod.Delete, $"/api/v1/monitor/squads/{squadId}/students/{me}", monitor));
        Assert.NotEqual(HttpStatusCode.OK, (await client.GetAsync("/api/v1/interns/squad", student)).StatusCode);

        // The admin's own powers stay the admin's.
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/squads/{squadId}/monitor", monitor, new { mentorId = Guid.NewGuid() })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(client, HttpMethod.Delete, $"/api/v1/admin/squads/{squadId}", monitor)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/students/{me}/move-squad", monitor, new { squadId = (Guid?)null })).StatusCode);
    }
}

using System.Net;
using JuniorHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

/// <summary>
/// 3 Dec 2026: "Finish project" next to "Complete Sprint". A squad done early ends the project instead of opening
/// another sprint: it goes straight to review, then the admin or the mentor approves it or requests changes.
/// </summary>
public sealed class FinishProjectApiTests
{
    [Fact]
    public async Task The_mentor_finishes_the_project_early_and_it_goes_straight_to_review()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var student = await client.LoginWithTrackAsync(trackCode: "FRONTEND");
        var (squadId, _, monitorId) = await InternTaskFlow.SquadAsync(client, student);
        var monitor = await InternTaskFlow.MonitorTokenAsync(factory, client, monitorId);
        Guid otherId;
        using (var scope = factory.Services.CreateScope())
            otherId = await scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>().Mentors.Where(m => m.Id != monitorId).Select(m => m.Id).FirstAsync();
        var other = await InternTaskFlow.MonitorTokenAsync(factory, client, otherId);
        var admin = await client.AdminTokenAsync();

        foreach (var token in new[] { other, student })
            Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/squads/{squadId}/finish", token)).StatusCode);

        var sprintsBefore = (await (await client.GetAsync($"/api/v1/admin/squads/{squadId}/full", admin)).JsonAsync()).GetProperty("sprints").GetArrayLength();
        var finished = await (await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/squads/{squadId}/finish", monitor)).JsonAsync();
        Assert.Equal("InReview", finished.GetProperty("status").GetString());
        var project = await (await client.GetAsync("/api/v1/interns/project", student)).JsonAsync();
        Assert.Equal("InReview", project.GetProperty("status").GetString());
        // No new sprint was opened.
        Assert.Single(finished.GetProperty("sprints").EnumerateArray(), s => s.GetProperty("status").GetString() == "Active");
        Assert.Equal(sprintsBefore, finished.GetProperty("sprints").GetArrayLength());

        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/squads/{squadId}/finish", admin)).StatusCode);

        // Something is missing: changes requested, the squad works again in the open sprint, then the admin finishes it.
        var changes = await (await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/squads/{squadId}/review", admin,
            new { decision = "ChangesRequested", feedback = "Add the settings page." })).JsonAsync();
        Assert.Equal("InProgress", changes.GetProperty("status").GetString());
        var board = await (await client.GetAsync("/api/v1/interns/tasks", student)).JsonAsync();
        Assert.Contains(board.GetProperty("columns").EnumerateArray().SelectMany(c => c.GetProperty("tasks").EnumerateArray()),
            t => t.GetProperty("title").GetString()!.Contains("Add the settings page"));

        Assert.Equal("InReview", (await (await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/squads/{squadId}/finish", admin)).JsonAsync())
            .GetProperty("status").GetString());
        var approved = await (await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/squads/{squadId}/review", admin,
            new { decision = "Approved", feedback = "Done early and well." })).JsonAsync();
        Assert.Equal("Completed", approved.GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/squads/{squadId}/finish", monitor)).StatusCode);
    }
}

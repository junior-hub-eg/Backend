using System.Net;
using System.Text.Json;
using JuniorHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

/// <summary>
/// 3 Dec 2026: the admin can approve a submitted project, or send it back with changes, like the squad's mentor does.
/// The review is recorded for the squad's mentor; the students and the mentor are told it was the admin.
/// </summary>
public sealed class AdminProjectReviewApiTests
{
    private static readonly string[] Members =
        [ApiFactory.DemoEmail, "omar.khaled@juniorhub.demo", "nour.hassan@juniorhub.demo", "youssef.adel@juniorhub.demo"];

    private static async Task<(ApiFactory Factory, HttpClient Client, Guid SquadId, List<string> Tokens, string Admin)> InReviewAsync()
    {
        var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var tokens = new List<string>();
        foreach (var email in Members)
            tokens.Add(email == ApiFactory.DemoEmail ? await client.LoginWithTrackAsync(trackCode: "FRONTEND") : await client.LoginForTokenAsync(email));
        var (squadId, _, monitorId) = await InternTaskFlow.SquadAsync(client, tokens[0]);
        var monitor = await InternTaskFlow.MonitorTokenAsync(factory, client, monitorId);
        foreach (var token in tokens) await InternTaskFlow.FinishMyTasksAsync(client, token, monitor);
        await InternTaskFlow.AddDemoAsync(client, tokens[0]);
        foreach (var token in tokens)
            Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, HttpMethod.Post, "/api/v1/interns/project/submit", token)).StatusCode);
        return (factory, client, squadId, tokens, await client.AdminTokenAsync());
    }

    [Fact]
    public async Task The_admin_sends_a_project_back_then_approves_it()
    {
        var (factory, client, squadId, tokens, admin) = await InReviewAsync();
        await using var _f = factory;
        var path = $"/api/v1/admin/squads/{squadId}/review";

        // A student cannot, and a review needs feedback.
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(client, HttpMethod.Post, path, tokens[0], new { decision = "Approved", feedback = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(client, HttpMethod.Post, path, admin, new { decision = "Approved", feedback = "" })).StatusCode);

        var changes = await (await SendAsync(client, HttpMethod.Post, path, admin,
            new { decision = "ChangesRequested", feedback = "Add a README with how to run the project." })).JsonAsync();
        Assert.Equal("InProgress", changes.GetProperty("status").GetString());
        var board = await (await client.GetAsync("/api/v1/interns/tasks", tokens[1])).JsonAsync();
        Assert.Contains(board.GetProperty("columns").EnumerateArray().SelectMany(c => c.GetProperty("tasks").EnumerateArray()),
            t => t.GetProperty("isMine").GetBoolean() && t.GetProperty("title").GetString()!.Contains("Add a README"));

        // Not in review any more: nothing to decide.
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(client, HttpMethod.Post, path, admin, new { decision = "Approved", feedback = "Early" })).StatusCode);

        var monitorId = (await InternTaskFlow.SquadAsync(client, tokens[0])).MonitorId;
        var monitor = await InternTaskFlow.MonitorTokenAsync(factory, client, monitorId);
        foreach (var token in tokens) await InternTaskFlow.FinishMyTasksAsync(client, token, monitor);
        foreach (var token in tokens)
            Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, HttpMethod.Post, "/api/v1/interns/project/submit", token)).StatusCode);

        var approved = await (await SendAsync(client, HttpMethod.Post, path, admin, new { decision = "Approved", feedback = "Well done, the app works." })).JsonAsync();
        Assert.Equal("Completed", approved.GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/interns/squad", tokens[0])).StatusCode);
        var hub = await (await client.GetAsync("/api/v1/hub", tokens[0])).JsonAsync();
        Assert.Equal("Intermediate", hub.GetProperty("courses").GetProperty("level").GetString());

        // The students and the mentor were told the admin decided.
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
        var told = await db.Notifications.Where(n => n.TextEn != null && n.TextEn.Contains("The admin approved")).Select(n => n.RecipientId).ToListAsync();
        Assert.Contains(monitorId, told);
        Assert.True(told.Count >= Members.Length + 1);
    }
}

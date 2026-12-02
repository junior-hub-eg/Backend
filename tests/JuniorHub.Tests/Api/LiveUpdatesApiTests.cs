using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;

namespace JuniorHub.Tests.Api;

/// <summary>FR-INT-05: a moved task reaches open pages within 2 seconds.</summary>
public sealed class LiveUpdatesApiTests
{
    private static readonly TimeSpan Within = LiveReady.Within;

    private static HubConnection Connect(ApiFactory factory, string? token) =>
        new HubConnectionBuilder()
            .WithUrl(new Uri(factory.Server.BaseAddress, "hubs/live"), options =>
            {
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                options.Transports = HttpTransportType.LongPolling;
                if (token is not null) options.AccessTokenProvider = () => Task.FromResult<string?>(token);
            })
            .Build();

    private static TaskCompletionSource<JsonElement> Listen(HubConnection connection, string method)
    {
        var received = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.On<JsonElement>(method, update => received.TrySetResult(update));
        return received;
    }

    [Fact]
    public async Task Finishing_a_task_updates_the_squads_board_and_the_schools_leaderboard()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var token = await client.LoginWithTrackAsync();
        var otherSquadToken = await client.LoginWithTrackAsync("hana.magdy@juniorhub.demo");

        await using var squadPage = Connect(factory, token);
        var squadTask = Listen(squadPage, "TaskUpdated");
        var squadLeaderboard = Listen(squadPage, "LeaderboardUpdated");
        await squadPage.StartLiveAsync();

        await using var otherSquadPage = Connect(factory, otherSquadToken);
        var otherTask = Listen(otherSquadPage, "TaskUpdated");
        var otherLeaderboard = Listen(otherSquadPage, "LeaderboardUpdated");
        await otherSquadPage.StartLiveAsync();

        var board = await (await client.GetAsync("/api/v1/interns/tasks", token)).JsonAsync();
        var taskId = board.GetProperty("columns").EnumerateArray().SelectMany(c => c.GetProperty("tasks").EnumerateArray())
            .Single(t => t.GetProperty("title").GetString() == "Build the sign-up form").GetProperty("id").GetGuid();
        // The monitor approves it (1 Dec 2026).
        var monitor = await InternTaskFlow.MonitorTokenAsync(factory, client, (await InternTaskFlow.SquadAsync(client, token)).MonitorId);
        Assert.Equal(HttpStatusCode.OK,
            (await TracksApiTests.SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/tasks/{taskId}/approve", monitor)).StatusCode);

        var update = await squadTask.Task.WaitAsync(Within);
        Assert.Equal(taskId, update.GetProperty("taskId").GetGuid());
        Assert.Equal("Done", update.GetProperty("status").GetString());
        Assert.Equal(75.0m, update.GetProperty("sprint").GetProperty("progressPercent").GetDecimal());

        var leaderboard = await squadLeaderboard.Task.WaitAsync(Within);
        Assert.Equal(75.0m, leaderboard.GetProperty("progressPercent").GetDecimal());

        // Another squad of the same school sees the leaderboard move, but not Code Hunters' board.
        await otherLeaderboard.Task.WaitAsync(Within);
        Assert.False(otherTask.Task.IsCompleted);
    }

    [Fact]
    public async Task The_live_channel_needs_a_signed_in_student()
    {
        await using var factory = new ApiFactory();

        await using var anonymous = Connect(factory, token: null);

        var error = await Assert.ThrowsAsync<HttpRequestException>(() => anonymous.StartAsync());
        Assert.Equal(HttpStatusCode.Unauthorized, error.StatusCode);
    }

    [Fact]
    public async Task Browsers_can_send_the_token_in_the_url()
    {
        // WebSockets cannot carry an Authorization header.
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var token = await client.LoginWithTrackAsync();

        var withToken = await client.PostAsync($"/hubs/live/negotiate?negotiateVersion=1&access_token={token}", null);
        var withoutToken = await client.PostAsync("/hubs/live/negotiate?negotiateVersion=1", null);
        var elsewhere = await client.GetAsync($"/api/v1/hub?access_token={token}");

        Assert.Equal(HttpStatusCode.OK, withToken.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, withoutToken.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, elsewhere.StatusCode);
    }
}

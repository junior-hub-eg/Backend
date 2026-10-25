using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;

namespace JuniorHub.Tests.Api;

/// <summary>
/// Tests only. A SignalR client's StartAsync returns after the handshake, while the hub's OnConnectedAsync may still be
/// adding the connection to its squad and school groups. A test that acts right away can then miss the update on a slow
/// machine (CI). This filter tells the client "Ready" once OnConnectedAsync has finished.
/// </summary>
internal sealed class ReadyHubFilter : IHubFilter
{
    public const string Method = "Ready";

    public async Task OnConnectedAsync(HubLifetimeContext context, Func<HubLifetimeContext, Task> next)
    {
        await next(context);
        await context.Hub.Clients.Caller.SendAsync(Method);
    }
}

internal static class LiveReady
{
    /// <summary>Generous on purpose: it only matters when something is wrong.</summary>
    public static readonly TimeSpan Within = TimeSpan.FromSeconds(15);

    /// <summary>Starts the connection and waits until the hub has joined it to its groups.</summary>
    public static async Task StartLiveAsync(this HubConnection connection)
    {
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = connection.On(ReadyHubFilter.Method, () => ready.TrySetResult());
        await connection.StartAsync();
        await ready.Task.WaitAsync(Within);
    }
}

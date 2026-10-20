using JuniorHub.Application.Interns;
using Microsoft.AspNetCore.SignalR;

namespace JuniorHub.Api.Live;

/// <summary>Sends the live updates through <see cref="LiveHub"/>. A failed send is logged, never thrown: the change is saved.</summary>
internal sealed class SignalRLiveUpdates(IHubContext<LiveHub> hub, ILogger<SignalRLiveUpdates> logger) : ILiveUpdates
{
    public const string TaskUpdated = "TaskUpdated";
    public const string LeaderboardUpdated = "LeaderboardUpdated";

    public Task TaskUpdatedAsync(Guid squadId, TaskUpdatedEvent update, CancellationToken cancellationToken) =>
        SendAsync(LiveHub.SquadGroup(squadId), TaskUpdated, update, cancellationToken);

    public Task LeaderboardUpdatedAsync(Guid schoolId, LeaderboardUpdatedEvent update, CancellationToken cancellationToken) =>
        SendAsync(LiveHub.SchoolGroup(schoolId), LeaderboardUpdated, update, cancellationToken);

    private async Task SendAsync(string group, string method, object update, CancellationToken cancellationToken)
    {
        try
        {
            await hub.Clients.Group(group).SendAsync(method, update, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Could not send {Method} to {Group}.", method, group);
        }
    }
}

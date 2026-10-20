using JuniorHub.Application.Interns;
using JuniorHub.Infrastructure.Auth;
using Microsoft.AspNetCore.SignalR;

namespace JuniorHub.Api.Live;

/// <summary>
/// FR-INT-05: the live channel at /hubs/live. A signed-in student joins their squad and their school, and hears
/// "TaskUpdated" (TaskUpdatedEvent) for the squad's board and "LeaderboardUpdated" (LeaderboardUpdatedEvent) for the
/// school's. Clients only listen; there is nothing to call. Browsers send the access token as ?access_token=.
/// </summary>
public sealed class LiveHub(IInternsRepository interns) : Hub
{
    public const string Path = "/hubs/live";

    public static string SquadGroup(Guid squadId) => $"squad:{squadId}";

    public static string SchoolGroup(Guid schoolId) => $"school:{schoolId}";

    public override async Task OnConnectedAsync()
    {
        if (Guid.TryParse(Context.User?.FindFirst(JwtClaims.Subject)?.Value, out var studentId)
            && await interns.GetSquadAsync(studentId, Context.ConnectionAborted) is { } squad)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, SquadGroup(squad.Id), Context.ConnectionAborted);
            await Groups.AddToGroupAsync(Context.ConnectionId, SchoolGroup(squad.SchoolId), Context.ConnectionAborted);
        }

        await base.OnConnectedAsync();
    }
}

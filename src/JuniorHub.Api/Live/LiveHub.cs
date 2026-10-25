using JuniorHub.Application.Interns;
using JuniorHub.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace JuniorHub.Api.Live;

/// <summary>
/// FR-INT-05: the live channel at /hubs/live. A signed-in student joins their squad and their school, and hears
/// "TaskUpdated" (TaskUpdatedEvent) for the squad's board and "LeaderboardUpdated" (LeaderboardUpdatedEvent) for the
/// school's. Since 22 Oct 2026 also "SquadUpdated" (SquadUpdatedEvent: someone joined, the project was revealed) and
/// "ChatMessage" (ChatMessageEvent): group messages to the squad, private ones to the person's own group. Clients only
/// listen; there is nothing to call. Browsers send the access token as ?access_token=. A mentor also joins the squads
/// they monitor.
/// </summary>
// Every signed-in role hears its own notifications; mentors also their squads (26 Oct 2026). The default policy is students only.
[Authorize(Roles = "Student,Mentor,Teacher,Admin")]
public sealed class LiveHub(IInternsRepository interns) : Hub
{
    public const string Path = "/hubs/live";

    public static string SquadGroup(Guid squadId) => $"squad:{squadId}";

    public static string SchoolGroup(Guid schoolId) => $"school:{schoolId}";

    /// <summary>Every open page of one student or mentor, for private chat messages.</summary>
    public static string PersonGroup(Guid personId) => $"person:{personId}";

    public override async Task OnConnectedAsync()
    {
        if (!Guid.TryParse(Context.User?.FindFirst(JwtClaims.Subject)?.Value, out var studentId))
        {
            await base.OnConnectedAsync();
            return;
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, PersonGroup(studentId), Context.ConnectionAborted);
        if (await interns.GetSquadAsync(studentId, Context.ConnectionAborted) is { } squad)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, SquadGroup(squad.Id), Context.ConnectionAborted);
            await Groups.AddToGroupAsync(Context.ConnectionId, SchoolGroup(squad.SchoolId), Context.ConnectionAborted);
        }

        // A mentor hears the squads they monitor: the group chat and the board (26 Oct 2026).
        if (Context.User?.IsInRole("Mentor") == true)
            foreach (var monitored in await interns.GetMonitoredSquadIdsAsync(studentId, Context.ConnectionAborted))
                await Groups.AddToGroupAsync(Context.ConnectionId, SquadGroup(monitored), Context.ConnectionAborted);

        await base.OnConnectedAsync();
    }
}

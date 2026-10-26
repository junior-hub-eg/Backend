using JuniorHub.Application.Interns;
using Microsoft.AspNetCore.SignalR;

namespace JuniorHub.Api.Live;

/// <summary>Sends the live updates through <see cref="LiveHub"/>. A failed send is logged, never thrown: the change is saved.</summary>
internal sealed class SignalRLiveUpdates(IHubContext<LiveHub> hub, ILogger<SignalRLiveUpdates> logger) : ILiveUpdates
{
    public const string TaskUpdated = "TaskUpdated";
    public const string LeaderboardUpdated = "LeaderboardUpdated";
    public const string SquadUpdated = "SquadUpdated";
    public const string ChatMessage = "ChatMessage";
    public const string NotificationReceived = "NotificationReceived";
    public const string DirectMessage = "DirectMessage";
    public const string ConversationMessage = "ConversationMessage";

    public Task TaskUpdatedAsync(Guid squadId, TaskUpdatedEvent update, CancellationToken cancellationToken) =>
        SendAsync(LiveHub.SquadGroup(squadId), TaskUpdated, update, cancellationToken);

    public Task LeaderboardUpdatedAsync(Guid schoolId, LeaderboardUpdatedEvent update, CancellationToken cancellationToken) =>
        SendAsync(LiveHub.SchoolGroup(schoolId), LeaderboardUpdated, update, cancellationToken);

    public Task SquadUpdatedAsync(Guid squadId, SquadUpdatedEvent update, CancellationToken cancellationToken) =>
        SendAsync(LiveHub.SquadGroup(squadId), SquadUpdated, update, cancellationToken);

    /// <summary>The group chat to the whole squad; a private message only to its two people (each on every open page).</summary>
    public Task ChatMessageAsync(Guid squadId, ChatMessageEvent message, CancellationToken cancellationToken) =>
        message.RecipientId is { } recipient
            ? SendAsync([LiveHub.PersonGroup(message.SenderId), LiveHub.PersonGroup(recipient)], ChatMessage, message, cancellationToken)
            : SendAsync(LiveHub.SquadGroup(squadId), ChatMessage, message, cancellationToken);

    public Task DirectMessageAsync(DirectMessageEvent message, CancellationToken cancellationToken) =>
        SendAsync([LiveHub.PersonGroup(message.SenderId), LiveHub.PersonGroup(message.RecipientId)], DirectMessage, message, cancellationToken);

    public Task NotificationReceivedAsync(Guid recipientId, NotificationEvent notification, CancellationToken cancellationToken) =>
        SendAsync(LiveHub.PersonGroup(recipientId), NotificationReceived, notification, cancellationToken);

    public Task ConversationMessageAsync(IReadOnlyCollection<Guid> userIds, Application.Chat.ConversationMessageEvent message, CancellationToken cancellationToken) =>
        userIds.Count == 0
            ? Task.CompletedTask
            : SendAsync(userIds.Distinct().Select(LiveHub.PersonGroup).ToList(), ConversationMessage, message, cancellationToken);

    private Task SendAsync(string group, string method, object update, CancellationToken cancellationToken) =>
        SendAsync([group], method, update, cancellationToken);

    private async Task SendAsync(IReadOnlyList<string> groups, string method, object update, CancellationToken cancellationToken)
    {
        var group = string.Join(", ", groups);
        try
        {
            await hub.Clients.Groups(groups).SendAsync(method, update, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Could not send {Method} to {Group}.", method, group);
        }
    }
}

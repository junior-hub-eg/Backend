namespace JuniorHub.Application.Interns;

/// <summary>
/// FR-INT-05: tells open pages about a change within 2 seconds, without a reload. Best effort: the change is
/// already saved, so a failed push never fails the request.
/// </summary>
public interface ILiveUpdates
{
    /// <summary>"TaskUpdated" to every member of the squad.</summary>
    Task TaskUpdatedAsync(Guid squadId, TaskUpdatedEvent update, CancellationToken cancellationToken);

    /// <summary>"LeaderboardUpdated" to every student of the school; pages then reload GET /interns/leaderboard.</summary>
    Task LeaderboardUpdatedAsync(Guid schoolId, LeaderboardUpdatedEvent update, CancellationToken cancellationToken);

    /// <summary>"SquadUpdated" to every member when someone joins and when the project is revealed (the cube rolls).</summary>
    Task SquadUpdatedAsync(Guid squadId, SquadUpdatedEvent update, CancellationToken cancellationToken);

    /// <summary>"ChatMessage" to the squad for the group chat, or to the two people of a private chat.</summary>
    Task ChatMessageAsync(Guid squadId, ChatMessageEvent message, CancellationToken cancellationToken);

    /// <summary>"DirectMessage" to both people of a mentor-student conversation, on every open page.</summary>
    Task DirectMessageAsync(DirectMessageEvent message, CancellationToken cancellationToken);

    /// <summary>"NotificationReceived" to a specific user (student, mentor, admin).</summary>
    Task NotificationReceivedAsync(Guid recipientId, NotificationEvent notification, CancellationToken cancellationToken);

    /// <summary>"ConversationMessage" to everyone in a conversation of the one chat (27 Oct 2026): a new or deleted message.</summary>
    Task ConversationMessageAsync(IReadOnlyCollection<Guid> userIds, Chat.ConversationMessageEvent message, CancellationToken cancellationToken);
}

public sealed record NotificationEvent(
    Guid Id,
    string Type,
    string? TextAr,
    string? TextEn,
    string? Link,
    string? ExtraText,
    DateTime CreatedUtc);

/// <param name="SenderRole">"mentor" or "student".</param>
public sealed record DirectMessageEvent(Guid Id, Guid SenderId, Guid RecipientId, string SenderRole, string Text, DateTime SentUtc);

public sealed record TaskUpdatedEvent(Guid TaskId, string Status, Guid? AssigneeStudentId, SprintProgressDto Sprint);

public sealed record LeaderboardUpdatedEvent(Guid SquadId, decimal ProgressPercent);

public sealed record SquadUpdatedEvent(Guid SquadId, int Members, int SeatsTotal, bool ProjectRevealed);

/// <param name="RecipientId">Null for the group chat.</param>
public sealed record ChatMessageEvent(
    Guid Id, Guid SquadId, Guid SenderId, string SenderName, string? SenderPhotoUrl, Guid? RecipientId, string Body, DateTime SentUtc);

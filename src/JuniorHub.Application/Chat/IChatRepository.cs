using JuniorHub.Domain.Chat;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Application.Chat;

/// <summary>A person as the chat shows them: name, role and picture.</summary>
public sealed record ChatPerson(Guid Id, string Name, UserRole Role, string? PhotoUrl);

public sealed record ChatUnreadRow(Guid ConversationId, int Count);

public interface IChatRepository
{
    /// <summary>The people with an active account among these ids.</summary>
    Task<IReadOnlyDictionary<Guid, ChatPerson>> GetPeopleAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken);

    /// <summary>Active accounts by name or email, except <paramref name="exceptId"/>, by name.</summary>
    Task<IReadOnlyList<ChatPerson>> SearchPeopleAsync(Guid exceptId, string? query, UserRole? role, int take, CancellationToken cancellationToken);

    /// <summary>The ids of every active account of a role, or of every role.</summary>
    Task<IReadOnlyList<Guid>> GetActiveUserIdsAsync(UserRole? role, CancellationToken cancellationToken);

    Task<Conversation?> FindConversationAsync(Guid conversationId, CancellationToken cancellationToken);
    Task<Conversation?> FindDirectAsync(string directKey, CancellationToken cancellationToken);
    Task<Conversation?> FindSquadConversationAsync(Guid squadId, CancellationToken cancellationToken);
    Task<Conversation?> FindClassConversationAsync(Guid classId, CancellationToken cancellationToken);
    Task<Conversation?> FindSupportAsync(Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<Conversation>> GetConversationsAsync(ConversationKind kind, CancellationToken cancellationToken);
    Task<IReadOnlyList<Conversation>> GetConversationsAsync(IReadOnlyCollection<Guid> conversationIds, CancellationToken cancellationToken);

    /// <summary>Every membership of a person, left ones too (tracked).</summary>
    Task<IReadOnlyList<ConversationMember>> GetMembershipsAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Every member of a conversation, left ones too (tracked).</summary>
    Task<IReadOnlyList<ConversationMember>> GetMembersAsync(Guid conversationId, CancellationToken cancellationToken);

    /// <summary>How many people are still in each conversation.</summary>
    Task<IReadOnlyDictionary<Guid, int>> CountMembersAsync(IReadOnlyCollection<Guid> conversationIds, CancellationToken cancellationToken);

    /// <summary>The newest message of each conversation.</summary>
    Task<IReadOnlyList<ChatMessage>> GetLastMessagesAsync(IReadOnlyCollection<Guid> conversationIds, CancellationToken cancellationToken);

    /// <summary>Messages of others after the person last read, per conversation they are still in.</summary>
    Task<IReadOnlyList<ChatUnreadRow>> CountUnreadAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Up to <paramref name="take"/> messages before a time, newest first.</summary>
    Task<IReadOnlyList<ChatMessage>> GetMessagesAsync(Guid conversationId, DateTime? beforeUtc, int take, CancellationToken cancellationToken);

    Task<IReadOnlyList<ChatMessage>> GetMessagesAsync(IReadOnlyCollection<Guid> messageIds, CancellationToken cancellationToken);

    Task<ChatMessage?> FindMessageAsync(Guid messageId, CancellationToken cancellationToken);

    Task<IReadOnlyList<ChatAttachment>> GetAttachmentsAsync(IReadOnlyCollection<Guid> messageIds, CancellationToken cancellationToken);

    Task<ChatAttachment?> FindAttachmentAsync(Guid attachmentId, CancellationToken cancellationToken);

    Task<IReadOnlyList<ChatReport>> GetReportsAsync(bool openOnly, CancellationToken cancellationToken);

    Task<ChatReport?> FindReportAsync(Guid reportId, CancellationToken cancellationToken);

    Task<bool> HasReportedAsync(Guid messageId, Guid reporterId, CancellationToken cancellationToken);

    /// <summary>The open reports of a message (tracked).</summary>
    Task<IReadOnlyList<ChatReport>> GetOpenReportsAsync(Guid messageId, CancellationToken cancellationToken);

    /// <summary>Open reports per conversation.</summary>
    Task<IReadOnlyDictionary<Guid, int>> CountOpenReportsAsync(IReadOnlyCollection<Guid> conversationIds, CancellationToken cancellationToken);

    /// <summary>
    /// Every conversation for the admins, newest activity first: of one kind, with a member (name or e-mail) or title
    /// matching the query, or with open reports only. Direct and group conversations without messages are left out.
    /// </summary>
    Task<(IReadOnlyList<Conversation> Items, int Total)> SearchConversationsAsync(
        ConversationKind? kind, string? query, bool flaggedOnly, int skip, int take, CancellationToken cancellationToken);

    /// <summary>The people still in each conversation.</summary>
    Task<IReadOnlyList<ConversationMember>> GetActiveMembersAsync(IReadOnlyCollection<Guid> conversationIds, CancellationToken cancellationToken);

    /// <summary>A page of messages with text that are not deleted and the safety check has not flagged, oldest first.</summary>
    Task<IReadOnlyList<ChatMessage>> GetUncheckedTextMessagesAsync(int skip, int take, CancellationToken cancellationToken);

    void Add(Conversation conversation);
    void Add(ConversationMember member);
    void Add(ChatMessage message);
    void Add(ChatAttachment attachment);
    void Add(ChatReport report);
}

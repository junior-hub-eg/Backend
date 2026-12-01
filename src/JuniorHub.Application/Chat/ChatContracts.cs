using JuniorHub.Application.Common;
using JuniorHub.Domain.Chat;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Application.Chat;

// The one chat of every dashboard (27 Oct 2026): api/v1/chat for every signed-in role, api/v1/admin/chat for the admins.

/// <summary>The signed-in person, whatever their role.</summary>
public interface ICurrentUser
{
    Guid Id { get; }
    UserRole Role { get; }
}

/// <param name="Role">"student", "mentor", "teacher" or "admin".</param>
public sealed record ChatContactDto(Guid Id, string Name, string Role, string? PhotoUrl);

/// <param name="Url">A signed link that works without the access token, so it can be an image's src; it expires.</param>
public sealed record ChatAttachmentDto(Guid Id, string FileName, string ContentType, long SizeBytes, bool IsImage, string Url);

public sealed record ChatReplyDto(Guid Id, string SenderName, string Kind, string? Text);

/// <param name="Kind">"text", "sticker", "image" or "file".</param>
public sealed record ConversationMessageDto(
    Guid Id,
    Guid ConversationId,
    ChatContactDto Sender,
    string Kind,
    string? Text,
    string? StickerCode,
    IReadOnlyList<ChatAttachmentDto> Attachments,
    ChatReplyDto? ReplyTo,
    DateTime CreatedUtc,
    bool Deleted);

/// <param name="Kind">"direct", "group", "squad", "class", "support" or "broadcast".</param>
/// <param name="Other">The other person of a direct conversation, or the user of a support one (for the admins).</param>
/// <param name="Audience">A broadcast's audience: "everyone", "students", "mentors" or "teachers".</param>
/// <param name="CanWrite">False for a broadcast to someone who is not an admin: their replies go to support.</param>
public sealed record ConversationDto(
    Guid Id,
    string Kind,
    string Title,
    ChatContactDto? Other,
    string? Audience,
    int MemberCount,
    int Unread,
    ConversationMessageDto? LastMessage,
    DateTime LastMessageUtc,
    bool CanWrite,
    Guid? SquadId,
    Guid? ClassId);

public sealed record ConversationDetailDto(ConversationDto Conversation, IReadOnlyList<ChatContactDto> Members);

/// <param name="Messages">Oldest first.</param>
/// <param name="HasMore">Older messages exist: ask again with before = the first message's time.</param>
public sealed record ChatPageDto(IReadOnlyList<ConversationMessageDto> Messages, bool HasMore);

public sealed record ChatUnreadDto(int Conversations, int Messages);

/// <param name="StickerCode">One of the site's stickers instead of text.</param>
public sealed record SendConversationMessageRequest(string? Text, string? StickerCode, Guid? ReplyToId);

public sealed record StartDirectRequest(Guid UserId);

public sealed record CreateGroupRequest(string? Title, IReadOnlyList<Guid>? MemberIds);

public sealed record ReportChatMessageRequest(string? Reason);

/// <summary>A file sent with a message, as the request read it.</summary>
public sealed record ChatUpload(string FileName, string? ContentType, long Length, Func<Stream> Open);

/// <param name="Automatic">The safety check flagged it (a phone number, an e-mail address or an outside link), not a person.</param>
public sealed record ChatReportDto(
    Guid Id,
    ConversationMessageDto Message,
    string ConversationKind,
    string ConversationTitle,
    ChatContactDto Reporter,
    string? Reason,
    DateTime CreatedUtc,
    DateTime? ResolvedUtc,
    Guid ConversationId,
    bool Automatic);

/// <summary>A conversation as the admins watch it: who is in it and how many open flags it has.</summary>
/// <param name="Members">Up to 10 people in the list, everyone in the detail; none for a broadcast.</param>
/// <param name="OpenFlags">Open reports on its messages, automatic ones included.</param>
public sealed record AdminConversationDto(
    Guid Id,
    string Kind,
    string Title,
    IReadOnlyList<ChatContactDto> Members,
    int MemberCount,
    int OpenFlags,
    ConversationMessageDto? LastMessage,
    DateTime LastMessageUtc,
    string? Audience,
    Guid? SquadId,
    Guid? ClassId);

public sealed record AdminConversationPageDto(IReadOnlyList<AdminConversationDto> Items, int Total);

/// <param name="Flagged">Old messages the safety check flagged now.</param>
public sealed record ChatScanDto(int Checked, int Flagged);

public sealed record ConversationMessageEvent(ConversationMessageDto Message, string ConversationKind);

public static class ChatErrors
{
    public static readonly Error NotFound = new("CONVERSATION_NOT_FOUND", "This conversation was not found.", ErrorType.NotFound);
    public static readonly Error PersonNotFound = new("PERSON_NOT_FOUND", "This person was not found.", ErrorType.NotFound);
    public static readonly Error MessageNotFound = new("MESSAGE_NOT_FOUND", "This message was not found.", ErrorType.NotFound);
    public static readonly Error ReadOnly = new("CONVERSATION_READ_ONLY", "Only the admins write here. Reply to technical support instead.", ErrorType.Forbidden);
    public static readonly Error Empty = new("EMPTY_MESSAGE", "Write a message, pick a sticker or attach a file.", ErrorType.Validation);
    public static readonly Error TooLong = new("MESSAGE_TOO_LONG", $"A message can have up to {ChatMessage.TextMaxLength} characters.", ErrorType.Validation);
    public static readonly Error UnknownSticker = new("STICKER_UNKNOWN", "Choose one of the stickers on the list.", ErrorType.Validation);
    public static readonly Error Self = new("CHAT_WITH_SELF", "Choose someone else to message.", ErrorType.Validation);
    public static readonly Error NotYours = new("MESSAGE_NOT_YOURS", "You can only delete your own messages.", ErrorType.Forbidden);
    public static readonly Error GroupTooSmall = new("GROUP_TOO_SMALL", "Add at least two people to the group.", ErrorType.Validation);
    public static readonly Error TooManyFiles = new("TOO_MANY_FILES", $"Send up to {ChatFileRules.MaxFiles} files at once.", ErrorType.Validation);
    public static readonly Error AdminsOnly = new("ADMINS_ONLY", "Only the admins can do this.", ErrorType.Forbidden);
    public static readonly Error ReportNotFound = new("REPORT_NOT_FOUND", "This report was not found.", ErrorType.NotFound);

    public static Error FileTooLarge(string fileName, long maxBytes) =>
        new("FILE_TOO_LARGE", $"{fileName} is too large: up to {maxBytes / (1024 * 1024)} MB.", ErrorType.Validation);

    public static Error FileType(string fileName) =>
        new("FILE_TYPE_NOT_ALLOWED", $"{fileName} cannot be sent: send pictures (jpg, png, webp, gif), PDF, Office, text or zip files.", ErrorType.Validation);
}

public static class ChatNames
{
    public static string Role(UserRole role) => role.ToString().ToLowerInvariant();

    public static string Kind(ConversationKind kind) => kind.ToString().ToLowerInvariant();

    public static string Kind(ChatMessageKind kind) => kind.ToString().ToLowerInvariant();

    public static string Audience(BroadcastAudience audience) => audience.ToString().ToLowerInvariant();

    public static bool TryAudience(string? value, out BroadcastAudience audience) =>
        Enum.TryParse(value, ignoreCase: true, out audience) && Enum.IsDefined(audience);

    /// <summary>Whether a broadcast reaches this role. Admins read every broadcast.</summary>
    public static bool Reaches(BroadcastAudience audience, UserRole role) => role == UserRole.Admin || audience switch
    {
        BroadcastAudience.Everyone => true,
        BroadcastAudience.Students => role == UserRole.Student,
        BroadcastAudience.Mentors => role == UserRole.Mentor,
        BroadcastAudience.Teachers => role == UserRole.Teacher,
        _ => false,
    };

    /// <summary>The broadcast audiences a role hears.</summary>
    public static IReadOnlyList<BroadcastAudience> AudiencesOf(UserRole role) =>
        Enum.GetValues<BroadcastAudience>().Where(a => Reaches(a, role)).ToList();

    public static UserRole? RoleOf(BroadcastAudience audience) => audience switch
    {
        BroadcastAudience.Students => UserRole.Student,
        BroadcastAudience.Mentors => UserRole.Mentor,
        BroadcastAudience.Teachers => UserRole.Teacher,
        _ => null,
    };

    /// <summary>The messages page of each dashboard; the admin's is on the admin site.</summary>
    public static string Link(UserRole role, Guid conversationId) => role switch
    {
        UserRole.Mentor => $"/mentor/messages?c={conversationId}",
        UserRole.Teacher => $"/teacher/messages?c={conversationId}",
        UserRole.Admin => $"/admin/messages?c={conversationId}",
        _ => $"/learner/messages?c={conversationId}",
    };
}

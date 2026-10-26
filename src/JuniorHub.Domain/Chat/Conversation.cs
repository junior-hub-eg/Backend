using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.Chat;

// The one chat of every dashboard (27 Oct 2026): anyone on the platform can message anyone, squads and classes have their
// group conversation, the admin broadcasts to everyone or one role, and every user has a support conversation with the
// admins. It replaces the mentor/teacher-student messages, the squad chat and the class channels, whose rows are copied in.

public enum ConversationKind
{
    /// <summary>Two people.</summary>
    Direct,
    /// <summary>People someone picked, with a title.</summary>
    Group,
    /// <summary>A squad's members and its monitor.</summary>
    Squad,
    /// <summary>A school class: its students and teachers.</summary>
    Class,
    /// <summary>One user and every admin: the replies to broadcasts and any question for the admins.</summary>
    Support,
    /// <summary>The admins' messages to everyone or one role. Only admins write.</summary>
    Broadcast,
}

/// <summary>Who a broadcast conversation reaches.</summary>
public enum BroadcastAudience
{
    Everyone,
    Students,
    Mentors,
    Teachers,
}

public enum ChatMessageKind
{
    Text,
    /// <summary>One of the site's stickers, by its code (the cartoon avatars, e.g. "girl-1-happy").</summary>
    Sticker,
    Image,
    File,
}

public sealed class Conversation : Entity
{
    public const int TitleMaxLength = 120;

    public ConversationKind Kind { get; set; }
    public string? Title { get; set; }

    /// <summary>A direct conversation's two ids, lower first ("a:b"), so each pair has one conversation.</summary>
    public string? DirectKey { get; set; }

    public Guid? SquadId { get; set; }
    public Guid? ClassId { get; set; }
    public BroadcastAudience? Audience { get; set; }

    /// <summary>The user a support conversation belongs to.</summary>
    public Guid? SupportUserId { get; set; }

    public Guid? CreatedById { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime LastMessageUtc { get; set; }

    public static string DirectKeyOf(Guid a, Guid b)
    {
        var x = a.ToString("D");
        var y = b.ToString("D");
        return string.CompareOrdinal(x, y) <= 0 ? $"{x}:{y}" : $"{y}:{x}";
    }
}

/// <summary>A person in a conversation and up to when they read it. Squad, class and broadcast members are kept in sync.</summary>
public sealed class ConversationMember : Entity
{
    public Guid ConversationId { get; set; }
    public Guid UserId { get; set; }
    public DateTime JoinedUtc { get; set; }
    public DateTime? LastReadUtc { get; set; }

    /// <summary>Set when they leave the squad or class (or a group); they keep no access.</summary>
    public DateTime? LeftUtc { get; set; }

    public bool IsActive => LeftUtc is null;
}

public sealed class ChatMessage : Entity
{
    public const int TextMaxLength = 4000;
    public const int StickerMaxLength = 60;

    public Guid ConversationId { get; set; }
    public Guid SenderId { get; set; }
    public ChatMessageKind Kind { get; set; }
    public string? Text { get; set; }
    public string? StickerCode { get; set; }
    public Guid? ReplyToId { get; set; }
    public DateTime CreatedUtc { get; set; }

    /// <summary>The sender deleted it: it shows as deleted, without its text or files.</summary>
    public DateTime? DeletedUtc { get; set; }
}

/// <summary>A file or picture sent with a message. The bytes are on the server's disk, read only through the API.</summary>
public sealed class ChatAttachment : Entity
{
    public const int FileNameMaxLength = 200;

    public Guid MessageId { get; set; }
    public required string FileName { get; set; }
    public required string ContentType { get; set; }
    public long SizeBytes { get; set; }

    /// <summary>Where the file store keeps it, relative to its folder.</summary>
    public required string StoragePath { get; set; }

    public bool IsImage { get; set; }
}

/// <summary>A message someone reported to the admins (students are 12 to 18).</summary>
public sealed class ChatReport : Entity
{
    public const int ReasonMaxLength = 500;

    public Guid MessageId { get; set; }
    public Guid ConversationId { get; set; }
    public Guid ReporterId { get; set; }
    public string? Reason { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime? ResolvedUtc { get; set; }
    public Guid? ResolvedById { get; set; }
}

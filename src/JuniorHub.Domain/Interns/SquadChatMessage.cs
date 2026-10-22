using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.Interns;

/// <summary>
/// A chat message in a squad (decision of 22 Oct 2026): to the whole squad and its monitor (no recipient), or private to
/// one member or the monitor. Sender and recipient are a student's or the monitor's id.
/// </summary>
public sealed class SquadChatMessage : Entity
{
    public const int BodyMaxLength = 1000;

    public Guid SquadId { get; set; }
    public Guid SenderId { get; set; }

    /// <summary>Null for the squad's group chat.</summary>
    public Guid? RecipientId { get; set; }

    public required string Body { get; set; }
    public DateTime SentUtc { get; set; }
}

/// <summary>Up to when a person read one chat of the squad, for its unread count.</summary>
public sealed class SquadChatRead : Entity
{
    public Guid SquadId { get; set; }
    public Guid ReaderId { get; set; }

    /// <summary>The other person of a private chat, or <see cref="Guid.Empty"/> for the group chat.</summary>
    public Guid PartnerId { get; set; }

    public DateTime LastReadUtc { get; set; }
}

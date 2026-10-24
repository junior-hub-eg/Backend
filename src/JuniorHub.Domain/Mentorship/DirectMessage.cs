using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.Mentorship;

/// <summary>
/// A direct message between a mentor and a mentee student (mentor-dashboard, 24 Oct 2026).
/// </summary>
public sealed class DirectMessage : Entity
{
    private DirectMessage() { }

    public DirectMessage(Guid senderId, Guid recipientId, string senderRole, string text, DateTime createdUtc)
    {
        if (string.IsNullOrWhiteSpace(text)) throw new ArgumentException("Text is required.", nameof(text));
        if (string.IsNullOrWhiteSpace(senderRole)) throw new ArgumentException("Sender role is required.", nameof(senderRole));
        SenderId = senderId;
        RecipientId = recipientId;
        SenderRole = senderRole.Trim();
        Text = text.Trim();
        CreatedUtc = createdUtc;
    }

    public Guid SenderId { get; private set; }
    public Guid RecipientId { get; private set; }
    public string SenderRole { get; private set; } = "";
    public string Text { get; private set; } = "";
    public DateTime CreatedUtc { get; private set; }
    public DateTime? ReadUtc { get; private set; }

    public bool IsRead => ReadUtc is not null;

    public void MarkRead(DateTime nowUtc) => ReadUtc ??= nowUtc;
}

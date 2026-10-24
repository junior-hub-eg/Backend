using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.Platform;

/// <summary>
/// An in-app notification sent to one user (student, mentor or admin). Delivered via SignalR /hubs/live while the user
/// is online; persisted so they can read it later. The frontend looks up the display text in lib/i18n/ar using the Type
/// and shows the link as a navigation target.
/// </summary>
public sealed class Notification : Entity
{
    private Notification() { }

    public Notification(
        Guid recipientId,
        NotificationType type,
        string? link,
        string? extraText,
        DateTime createdUtc,
        string? textAr = null,
        string? textEn = null)
    {
        RecipientId = recipientId;
        Type = type;
        Link = link?.Trim();
        ExtraText = extraText?.Trim();
        CreatedUtc = createdUtc;
        TextAr = textAr?.Trim();
        TextEn = textEn?.Trim();
    }

    /// <summary>The user who should see this notification (student, mentor or admin id).</summary>
    public Guid RecipientId { get; private set; }

    /// <summary>Stable event code; the frontend maps it to an icon and a localised message.</summary>
    public NotificationType Type { get; private set; }

    /// <summary>Localized Arabic message text.</summary>
    public string? TextAr { get; private set; }

    /// <summary>Localized English message text.</summary>
    public string? TextEn { get; private set; }

    /// <summary>Optional in-app route (e.g. "/mentor/sessions/abc"). Null for informational notifications.</summary>
    public string? Link { get; private set; }

    /// <summary>Optional extra text the frontend may show in the notification body (e.g. a student name).</summary>
    public string? ExtraText { get; private set; }

    public DateTime CreatedUtc { get; private set; }
    public DateTime? ReadUtc { get; private set; }

    public bool IsRead => ReadUtc is not null;

    public void MarkRead(DateTime nowUtc)
    {
        ReadUtc ??= nowUtc;
    }
}

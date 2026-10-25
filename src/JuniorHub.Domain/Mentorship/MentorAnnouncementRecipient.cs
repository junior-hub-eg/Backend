using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.Mentorship;

/// <summary>A student a mentor announcement was sent to, with the notification that told them (its read state is the read share).</summary>
public sealed class MentorAnnouncementRecipient : Entity
{
    public Guid AnnouncementId { get; init; }
    public Guid StudentId { get; init; }
    public Guid? NotificationId { get; init; }
}

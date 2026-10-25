using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.Platform;

/// <summary>
/// A message the admin publishes for everyone or for one role (review notes of 25 Oct 2026). Students can be narrowed to
/// one track. It shows until it expires or is deleted; pinned ones come first.
/// </summary>
public sealed class Announcement : Entity
{
    public required string Title { get; set; }
    public required string Body { get; set; }
    public AnnouncementAudience Audience { get; set; }
    /// <summary>Only students learning this track; null for every student. Ignored for other audiences.</summary>
    public Guid? TrackId { get; set; }
    public bool IsPinned { get; set; }
    public DateTime? ExpiresUtc { get; set; }
    /// <summary>Saved but not published: only the admin sees it.</summary>
    public bool IsDraft { get; set; }
    /// <summary>Scheduled: people see it from this time on; null shows it right away.</summary>
    public DateTime? PublishAtUtc { get; set; }
    public Guid CreatedById { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime UpdatedUtc { get; set; }

    public bool IsVisible(DateTime nowUtc) =>
        !IsDraft && (PublishAtUtc is null || PublishAtUtc <= nowUtc) && (ExpiresUtc is null || ExpiresUtc > nowUtc);
}

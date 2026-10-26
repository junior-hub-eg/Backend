using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.Learning;

/// <summary>
/// How much XP one kind of action gives (admin rewards, 26 Oct 2026). One row per <see cref="XpReason"/>; a missing row
/// means the default from the settings. An inactive rule gives nothing; a daily limit caps how many awards of this reason
/// a student gets per school day.
/// </summary>
public sealed class XpRule : Entity
{
    public XpReason Reason { get; set; }

    /// <summary>Points per award; for the Quick Checks, per right answer.</summary>
    public int Points { get; set; }

    /// <summary>Most awards per student per day; null means no limit.</summary>
    public int? DailyLimit { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime UpdatedUtc { get; set; }
}

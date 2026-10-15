using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.Learning;

/// <summary>A badge earned by a student. Once per student and badge.</summary>
public sealed class StudentBadge : Entity
{
    private StudentBadge() { }

    public StudentBadge(Guid studentId, Guid badgeId, DateTime earnedUtc)
    {
        StudentId = studentId;
        BadgeId = badgeId;
        EarnedUtc = earnedUtc;
    }

    public Guid StudentId { get; private set; }
    public Guid BadgeId { get; private set; }
    public Badge Badge { get; private set; } = null!;
    public DateTime EarnedUtc { get; private set; }
}

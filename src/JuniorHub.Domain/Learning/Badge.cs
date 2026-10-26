using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.Learning;

/// <summary>A badge a student can earn. The admin manages them (rewards, 26 Oct 2026).</summary>
public sealed class Badge : Entity
{
    public const int NameMaxLength = 80;
    public const int DescriptionMaxLength = 300;
    public const int IconKeyMaxLength = 40;

    public required string Code { get; set; }

    /// <summary>For example "Linked to Math · Functions".</summary>
    public required string Name { get; set; }
    public BadgeType Type { get; set; }
    public required string IconKey { get; set; }

    public string? Description { get; set; }
    public BadgeRarity Rarity { get; set; } = BadgeRarity.Common;

    /// <summary>Extra XP the student gets once when they earn the badge (0 = none).</summary>
    public int XpBonus { get; set; }

    /// <summary>An inactive badge is no longer awarded; students who hold it keep it.</summary>
    public bool IsActive { get; set; } = true;
    public DateTime CreatedUtc { get; set; }
}

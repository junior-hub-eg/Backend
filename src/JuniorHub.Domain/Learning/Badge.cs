using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.Learning;

/// <summary>A badge a student can earn.</summary>
public sealed class Badge : Entity
{
    public required string Code { get; set; }

    /// <summary>For example "Linked to Math · Functions".</summary>
    public required string Name { get; set; }
    public BadgeType Type { get; set; }
    public required string IconKey { get; set; }
}

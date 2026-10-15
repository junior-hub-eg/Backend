using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.People;

/// <summary>A school using Junior Hub. Seeded.</summary>
public sealed class School : Entity
{
    public required string Name { get; set; }
    public string? City { get; set; }
    public Country Country { get; set; }
    public DateTime CreatedUtc { get; init; }
}

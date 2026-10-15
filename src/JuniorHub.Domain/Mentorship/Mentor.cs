using JuniorHub.Domain.Common;
using JuniorHub.Domain.Tracks;

namespace JuniorHub.Domain.Mentorship;

/// <summary>A mentor profile. Seeded, no login.</summary>
public sealed class Mentor : Entity
{
    public required string FullName { get; set; }

    /// <summary>For example "Senior Frontend Engineer".</summary>
    public required string Title { get; set; }
    public Guid TrackId { get; set; }
    public Track Track { get; private set; } = null!;
    public required string PhotoUrl { get; set; }
    public int YearsOfExperience { get; set; }

    /// <summary>1.0 to 5.0.</summary>
    public decimal Rating { get; set; }
    public required string Languages { get; set; }
    public required string Availability { get; set; }
    public required string Bio { get; set; }

    /// <summary>Comma separated.</summary>
    public required string Skills { get; set; }
    public bool IsActive { get; set; }
}

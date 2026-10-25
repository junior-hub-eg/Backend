using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;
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

    // Mentor-dashboard additions (24 Oct 2026)

    /// <summary>The level of students the mentor prefers (Beginner / Intermediate / All). Null if not set yet.</summary>
    public MentoringLevel? MentoringLevel { get; set; }

    /// <summary>Default meeting link (e.g. Google Meet URL) pre-filled into every session.</summary>
    public string? MeetingLink { get; set; }

    /// <summary>How many weeks in advance students can book (1, 2, or 4 weeks). Default 2.</summary>
    public int BookingWindowWeeks { get; set; } = 2;

    /// <summary>How many students and squads the admin lets the mentor take (design M9 "Capacity", 26 Oct 2026).</summary>
    public int MaxStudents { get; set; } = 40;
    public int MaxSquads { get; set; } = 5;
}

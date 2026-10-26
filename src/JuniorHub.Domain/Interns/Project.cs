using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.Interns;

/// <summary>
/// A project of the catalog, apart from the squads (decision of 27 Oct 2026): the admin writes its name, description, logo,
/// level, team and duration. A new squad of the level gets one at random; the squad copies the title and description.
/// </summary>
public sealed class Project : Entity
{
    public const int TitleMaxLength = 120;
    public const int DescriptionMaxLength = 1000;

    /// <summary>An image of up to about 100 KB as a data URL (the admin page shrinks it first), or a link to one.</summary>
    public const int LogoMaxLength = 150_000;

    public required string Title { get; set; }
    public required string Description { get; set; }

    /// <summary>A link (https or a site path) or a data:image URL; null shows the default project picture.</summary>
    public string? LogoUrl { get; set; }

    public TrackLevel Level { get; set; } = TrackLevel.Beginner;

    /// <summary>The team by role, as in <see cref="Squad.Seats"/>, for example "Frontend:2,Backend:1".</summary>
    public string Seats { get; set; } = "";

    /// <summary>How long the squad has to build it.</summary>
    public int DurationWeeks { get; set; } = 4;

    public DateTime CreatedUtc { get; set; }

    /// <summary>The links prepared for its squads (chat, meeting, Figma, ...), in order.</summary>
    public ICollection<ProjectLink> Links { get; } = new List<ProjectLink>();

    /// <summary>How many students the team has, every role together.</summary>
    public int TeamSize => Squad.ParseSeats(Seats).Values.Sum();
}

using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.People;

namespace JuniorHub.Domain.Interns;

/// <summary>A team of students working on one project.</summary>
public sealed class Squad : Entity
{
    public Guid SchoolId { get; set; }
    public School School { get; private set; } = null!;

    /// <summary>For example "Code Hunters".</summary>
    public required string Name { get; set; }
    public required string ProjectTitle { get; set; }
    public required string ProjectDescription { get; set; }

    /// <summary>
    /// The mentor who supervises the project (decision of 21 Oct 2026). Picked at random from the mentors when the
    /// squad is formed, since a squad has every track. Not the students' own mentors.
    /// </summary>
    public Guid? MonitorId { get; set; }

    /// <summary>The level every member finished before joining; the project fits it (decision of 21 Oct 2026).</summary>
    public TrackLevel Level { get; set; } = TrackLevel.Beginner;

    /// <summary>In progress until every member submitted, then in review, then completed by the monitor.</summary>
    public ProjectStatus ProjectStatus { get; set; } = ProjectStatus.InProgress;
    public DateTime? CompletedUtc { get; set; }

    public ICollection<SquadMember> Members { get; } = new List<SquadMember>();
    public ICollection<Sprint> Sprints { get; } = new List<Sprint>();
}

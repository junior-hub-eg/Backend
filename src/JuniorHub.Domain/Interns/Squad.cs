using JuniorHub.Domain.Common;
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

    public ICollection<SquadMember> Members { get; } = new List<SquadMember>();
    public ICollection<Sprint> Sprints { get; } = new List<Sprint>();
}

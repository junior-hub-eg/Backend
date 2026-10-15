using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.People;

namespace JuniorHub.Domain.Interns;

/// <summary>A student in a squad with a role. One squad per student in the demo (DR-10).</summary>
public sealed class SquadMember : Entity
{
    public Guid SquadId { get; set; }
    public Squad Squad { get; private set; } = null!;
    public Guid StudentId { get; set; }
    public Student Student { get; private set; } = null!;
    public SquadRole Role { get; set; }
    public DateTime JoinedUtc { get; set; }
}

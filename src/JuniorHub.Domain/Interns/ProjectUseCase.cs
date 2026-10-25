using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.Interns;

/// <summary>
/// One use case of a squad's project, written by the admin (review notes of 25 Oct 2026): who does what, the steps and how
/// the squad knows it is done. The squad sees them once the project is revealed.
/// </summary>
public sealed class ProjectUseCase : Entity
{
    public Guid SquadId { get; set; }
    /// <summary>For example "Post a lost item".</summary>
    public required string Title { get; set; }
    /// <summary>Who uses it, for example "Student" or "Teacher".</summary>
    public required string Actor { get; set; }
    public string Description { get; set; } = "";
    public string Preconditions { get; set; } = "";
    /// <summary>The main steps, one per line.</summary>
    public string MainFlow { get; set; } = "";
    /// <summary>How the squad knows it works, one point per line.</summary>
    public string AcceptanceCriteria { get; set; } = "";
    /// <summary>The role that mainly builds it; null for the whole squad.</summary>
    public SquadRole? Role { get; set; }
    public int SortOrder { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime UpdatedUtc { get; set; }
}

using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.People;

/// <summary>A parent or guardian of a student. Seeded, no login; shown in the parent view.</summary>
public sealed class Parent : Entity
{
    public Guid StudentId { get; set; }
    public Student Student { get; private set; } = null!;
    public required string FullName { get; set; }
    public ParentRelation Relation { get; set; }
}

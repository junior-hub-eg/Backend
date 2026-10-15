using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.Learning;

/// <summary>A lesson from the school curriculum, for example Grade 9 Math, Algebra, Functions.</summary>
public sealed class SchoolLesson : Entity
{
    public SchoolSubject Subject { get; set; }
    public int Grade { get; set; }
    public required string Unit { get; set; }
    public required string Title { get; set; }
}

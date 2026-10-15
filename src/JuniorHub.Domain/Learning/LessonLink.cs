using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.Learning;

/// <summary>The link between a coding lesson and a school lesson: the "Try on Subject" content.</summary>
public sealed class LessonLink : Entity
{
    public Guid LessonId { get; set; }
    public Guid SchoolLessonId { get; set; }
    public SchoolLesson SchoolLesson { get; private set; } = null!;

    /// <summary>"You saw this at school".</summary>
    public required string CardHeadline { get; set; }

    /// <summary>For example "f(x) = 2x + 3, so f(5) = 13".</summary>
    public required string SchoolExample { get; set; }
    public required string BridgeText { get; set; }

    /// <summary>Equation, axis ranges and labels, highlighted point. Stored as JSON; the frontend draws it.</summary>
    public string? GraphSpec { get; set; }

    /// <summary>Awarded when the lesson is passed.</summary>
    public Guid BadgeId { get; set; }
    public Badge Badge { get; private set; } = null!;

    /// <summary>BR-09: the link is shown only for students in the school lesson's grade.</summary>
    public bool AppliesToGrade(int grade) => SchoolLesson.Grade == grade;
}

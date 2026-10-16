using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.Learning;

/// <summary>A coding lesson.</summary>
public sealed class Lesson : Entity
{
    public Guid ModuleId { get; set; }
    public Module Module { get; private set; } = null!;
    public required string Title { get; set; }

    /// <summary>For example variables, functions, conditions.</summary>
    public required string Concept { get; set; }
    public required string VideoUrl { get; set; }
    public int DurationSeconds { get; set; }

    /// <summary>JavaScript shown in the Try it editor. Runs only in the browser (FR-LRN-05).</summary>
    public required string TryItStarterCode { get; set; }
    public required string TryItExpectedOutput { get; set; }
    public int XpReward { get; set; }

    /// <summary>The level this lesson is for. A student starts at the first lesson at or above their level.</summary>
    public TrackLevel Level { get; set; }
    public int SortOrder { get; set; }

    public ICollection<LessonQuestion> Questions { get; } = new List<LessonQuestion>();
    public ICollection<LessonLink> Links { get; } = new List<LessonLink>();
}

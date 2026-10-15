using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.Learning;

/// <summary>A question of a lesson quiz (2–4 per lesson).</summary>
public sealed class LessonQuestion : Entity
{
    public Guid LessonId { get; set; }
    public required string Prompt { get; set; }
    public required List<string> Options { get; set; }

    /// <summary>Never sent to the browser (DR-11).</summary>
    public int CorrectOptionIndex { get; set; }
    public required string HelpIfWrong { get; set; }

    /// <summary>True when the question uses the school subject.</summary>
    public bool IsSchoolLinked { get; set; }
    public int SortOrder { get; set; }
}

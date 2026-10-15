using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.Recruitment;

/// <summary>One of the 5 fixed interview questions of a job (BR-13).</summary>
public sealed class RecruitmentQuestion : Entity
{
    public Guid JobPostingId { get; set; }
    public required string Prompt { get; set; }
    public required List<string> Options { get; set; }

    /// <summary>Never sent to the browser (DR-11).</summary>
    public int CorrectOptionIndex { get; set; }

    /// <summary>Shown on the result.</summary>
    public required string Feedback { get; set; }

    /// <summary>1 to 5.</summary>
    public int SortOrder { get; set; }
}

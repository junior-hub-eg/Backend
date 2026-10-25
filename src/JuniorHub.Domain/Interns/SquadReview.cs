using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.Interns;

/// <summary>The monitor's review of a submitted project: approved, or sent back with what to change.</summary>
public sealed class SquadReview : Entity
{
    public const int FeedbackMaxLength = 2000;

    private SquadReview() { }

    public SquadReview(Guid squadId, Guid mentorId, ReviewDecision decision, string feedback, DateTime createdUtc)
    {
        if (string.IsNullOrWhiteSpace(feedback)) throw new DomainException("FEEDBACK_REQUIRED", "Write your review for the squad.");
        SquadId = squadId;
        MentorId = mentorId;
        Decision = decision;
        Feedback = feedback.Trim();
        CreatedUtc = createdUtc;
    }

    public Guid SquadId { get; private set; }
    public Guid MentorId { get; private set; }
    public ReviewDecision Decision { get; private set; }
    public string Feedback { get; private set; } = "";
    public DateTime CreatedUtc { get; private set; }

    /// <summary>1 for the first review of the project, 2 after changes were requested once, and so on (26 Oct 2026).</summary>
    public int Round { get; init; } = 1;

    /// <summary>The average of the students' overall scores in this round, when they were scored.</summary>
    public decimal? AverageScore { get; init; }

    /// <summary>When the last member submitted the work this round reviews, for the review turnaround.</summary>
    public DateTime? SubmittedUtc { get; init; }
}

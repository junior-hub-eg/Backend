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
}

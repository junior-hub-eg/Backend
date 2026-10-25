using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.Interns;

/// <summary>The squad decision and feedback the monitor saved without submitting ("Save draft", design M4).</summary>
public sealed class SquadReviewDraft : Entity
{
    private SquadReviewDraft() { }

    public SquadReviewDraft(Guid squadId, Guid mentorId)
    {
        SquadId = squadId;
        MentorId = mentorId;
    }

    public Guid SquadId { get; private set; }
    public Guid MentorId { get; private set; }
    public ReviewDecision? Decision { get; private set; }
    public string? Feedback { get; private set; }
    public DateTime UpdatedUtc { get; private set; }

    public void Save(ReviewDecision? decision, string? feedback, DateTime nowUtc)
    {
        feedback = string.IsNullOrWhiteSpace(feedback) ? null : feedback.Trim();
        if (feedback?.Length > SquadReview.FeedbackMaxLength)
            throw new DomainException("TEXT_TOO_LONG", $"Keep it under {SquadReview.FeedbackMaxLength} characters.");
        Decision = decision;
        Feedback = feedback;
        UpdatedUtc = nowUtc;
    }
}

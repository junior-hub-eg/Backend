using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.Interns;

/// <summary>
/// One squad member's evaluation of a teammate (phase E, 3 Dec 2026): teamwork, communication and delivery from 1 to 5,
/// and an optional comment. Optional, editable until the reviewer submits. Anonymous: only the monitor and the admin see
/// the averages and comments, never who wrote them; the student evaluated never sees them.
/// </summary>
public sealed class PeerReview : Entity
{
    public const int CommentMaxLength = 500;
    public const int MinScore = 1;
    public const int MaxScore = 5;

    private PeerReview() { }

    public PeerReview(Guid squadId, Guid reviewerId, Guid revieweeId, DateTime nowUtc)
    {
        if (reviewerId == revieweeId) throw new DomainException("PEER_REVIEW_SELF", "You cannot evaluate yourself.");
        SquadId = squadId;
        ReviewerId = reviewerId;
        RevieweeId = revieweeId;
        CreatedUtc = nowUtc;
        UpdatedUtc = nowUtc;
    }

    public Guid SquadId { get; private set; }
    public Guid ReviewerId { get; private set; }
    public Guid RevieweeId { get; private set; }
    public int Teamwork { get; private set; }
    public int Communication { get; private set; }
    public int Delivery { get; private set; }
    public string? Comment { get; private set; }
    public DateTime CreatedUtc { get; private set; }
    public DateTime UpdatedUtc { get; private set; }

    public static bool IsValidScore(int? score) => score is >= MinScore and <= MaxScore;

    public void Rate(int teamwork, int communication, int delivery, string? comment, DateTime nowUtc)
    {
        if (!IsValidScore(teamwork) || !IsValidScore(communication) || !IsValidScore(delivery))
            throw new DomainException("INVALID_PEER_REVIEW", $"Give each score from {MinScore} to {MaxScore}.");
        comment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
        if (comment?.Length > CommentMaxLength)
            throw new DomainException("INVALID_PEER_REVIEW", $"Keep the comment under {CommentMaxLength} characters.");
        (Teamwork, Communication, Delivery, Comment, UpdatedUtc) = (teamwork, communication, delivery, comment, nowUtc);
    }
}

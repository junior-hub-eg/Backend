using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.Tracks;

/// <summary>One submission of a track quiz.</summary>
public sealed class TrackQuizAttempt : Entity
{
    private TrackQuizAttempt() { }

    public TrackQuizAttempt(Guid studentId, Guid trackId, IReadOnlyList<int> answers, int score, int total, DateTime submittedUtc)
    {
        if (total <= 0) throw new ArgumentOutOfRangeException(nameof(total));
        if (score < 0 || score > total) throw new ArgumentOutOfRangeException(nameof(score));

        StudentId = studentId;
        TrackId = trackId;
        Answers = answers.ToList();
        Score = score;
        Total = total;
        Passed = score >= BusinessRules.TrackQuizPassScore;
        SubmittedUtc = submittedUtc;
    }

    public Guid StudentId { get; private set; }
    public Guid TrackId { get; private set; }
    public int Score { get; private set; }
    public int Total { get; private set; }

    /// <summary>Score of 2 of 3 or more (FR-TRK-04).</summary>
    public bool Passed { get; private set; }

    /// <summary>Chosen option per question. Stored as JSON (AnswersJson in JH-DCS).</summary>
    public List<int> Answers { get; private set; } = [];
    public DateTime SubmittedUtc { get; private set; }
}

using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.Learning;

/// <summary>A student's try at the exam that closes a course level. A pass (2 of 3) opens the next level.</summary>
public sealed class LevelExamAttempt : Entity
{
    /// <summary>The share of right answers a pass needs.</summary>
    public const double PassShare = 0.6;

    private LevelExamAttempt() { }

    public LevelExamAttempt(Guid studentId, Guid moduleId, TrackLevel level, int score, int total, DateTime submittedUtc)
    {
        if (total <= 0 || score < 0 || score > total) throw new DomainException("INVALID_SCORE", "The score must be between 0 and the number of questions.");
        StudentId = studentId;
        ModuleId = moduleId;
        Level = level;
        Score = score;
        Total = total;
        Passed = IsPass(score, total);
        SubmittedUtc = submittedUtc;
    }

    public Guid StudentId { get; private set; }
    public Guid ModuleId { get; private set; }
    public TrackLevel Level { get; private set; }
    public int Score { get; private set; }
    public int Total { get; private set; }
    public bool Passed { get; private set; }
    public DateTime SubmittedUtc { get; private set; }

    public static bool IsPass(int score, int total) => total > 0 && score >= Math.Ceiling(total * PassShare);
}

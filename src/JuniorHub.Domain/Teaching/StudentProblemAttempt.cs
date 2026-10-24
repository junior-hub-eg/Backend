using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.Teaching;

/// <summary>
/// Records each student attempt on a curriculum problem (steps, error step, score, time taken) (24 Oct 2026).
/// Powers the teacher dashboard hardest problems & common mistakes view and the gradebook.
/// </summary>
public sealed class StudentProblemAttempt : Entity
{
    private StudentProblemAttempt() { }

    public StudentProblemAttempt(
        Guid studentId,
        Guid problemId,
        string stepsJson,
        int? errorStep,
        int score,
        int timeSeconds,
        DateTime attemptedUtc)
    {
        StudentId = studentId;
        ProblemId = problemId;
        StepsJson = stepsJson.Trim();
        ErrorStep = errorStep;
        Score = score;
        TimeSeconds = timeSeconds;
        AttemptedUtc = attemptedUtc;
    }

    public Guid StudentId { get; private set; }
    public Guid ProblemId { get; private set; }
    public string StepsJson { get; private set; } = "[]";
    public int? ErrorStep { get; private set; }
    public int Score { get; private set; }
    public int TimeSeconds { get; private set; }
    public DateTime AttemptedUtc { get; private set; }
}

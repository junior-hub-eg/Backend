using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.Teaching;

/// <summary>A student's answer to an assignment; the student can change it until the teacher grades it.</summary>
public sealed class AssignmentSubmission : Entity
{
    private AssignmentSubmission() { }

    public AssignmentSubmission(Guid assignmentId, Guid studentId, string answer, DateTime nowUtc)
    {
        AssignmentId = assignmentId;
        StudentId = studentId;
        Answer = answer.Trim();
        SubmittedUtc = nowUtc;
    }

    public Guid AssignmentId { get; private set; }
    public Guid StudentId { get; private set; }
    public string Answer { get; private set; } = "";
    public DateTime SubmittedUtc { get; private set; }
    public decimal? Score { get; private set; }
    public string? Feedback { get; private set; }
    public DateTime? GradedUtc { get; private set; }

    public bool IsGraded => GradedUtc is not null;

    public void Resubmit(string answer, DateTime nowUtc)
    {
        if (IsGraded) throw new DomainException("ALREADY_GRADED", "Your teacher already graded this work.");
        Answer = answer.Trim();
        SubmittedUtc = nowUtc;
    }

    public void Grade(decimal score, int maxPoints, string? feedback, DateTime nowUtc)
    {
        if (score < 0 || score > maxPoints) throw new ArgumentOutOfRangeException(nameof(score));
        Score = score;
        Feedback = string.IsNullOrWhiteSpace(feedback) ? null : feedback.Trim();
        GradedUtc = nowUtc;
    }
}

using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.Recruitment;

/// <summary>A student's application to a practice job. Once per student and job (DR-05).</summary>
public sealed class JobApplication : Entity
{
    private readonly List<SimulationAttempt> _attempts = [];

    private JobApplication() { }

    public JobApplication(Guid studentId, Guid jobPostingId, DateTime appliedUtc)
    {
        StudentId = studentId;
        JobPostingId = jobPostingId;
        Status = ApplicationStatus.Applied;
        AppliedUtc = appliedUtc;
    }

    public Guid StudentId { get; private set; }
    public Guid JobPostingId { get; private set; }
    public JobPosting JobPosting { get; private set; } = null!;
    public ApplicationStatus Status { get; private set; }
    public DateTime AppliedUtc { get; private set; }

    public IReadOnlyList<SimulationAttempt> Attempts => _attempts;

    /// <summary>
    /// FR-REC-04: grades one attempt at the 5-question interview. A student who did not pass may
    /// try again (US-39); once passed, the simulation is complete.
    /// </summary>
    public SimulationAttempt RecordAttempt(IReadOnlyList<int> answers, int correctAnswers, DateTime nowUtc)
    {
        if (Status == ApplicationStatus.InterviewPassed)
            throw new DomainException("ALREADY_PASSED", "This practice interview has already been passed.");
        if (answers.Count != BusinessRules.RecruitmentQuestionCount)
            throw new DomainException("INVALID_ANSWERS", $"All {BusinessRules.RecruitmentQuestionCount} questions must be answered.");

        var attempt = new SimulationAttempt(Id, _attempts.Count + 1, answers, correctAnswers, nowUtc);
        _attempts.Add(attempt);
        Status = attempt.Passed ? ApplicationStatus.InterviewPassed : ApplicationStatus.InterviewNotPassed;
        return attempt;
    }
}

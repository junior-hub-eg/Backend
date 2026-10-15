using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.Recruitment;

/// <summary>One attempt at the practice interview. Created by <see cref="JobApplication.RecordAttempt"/>.</summary>
public sealed class SimulationAttempt : Entity
{
    private SimulationAttempt() { }

    internal SimulationAttempt(Guid jobApplicationId, int attemptNo, IReadOnlyList<int> answers, int correctAnswers, DateTime completedUtc)
    {
        if (correctAnswers < 0 || correctAnswers > answers.Count) throw new ArgumentOutOfRangeException(nameof(correctAnswers));

        JobApplicationId = jobApplicationId;
        AttemptNo = attemptNo;
        Answers = answers.ToList();
        ScorePercent = (int)Math.Round(correctAnswers * 100m / answers.Count, MidpointRounding.AwayFromZero);
        Passed = ScorePercent >= BusinessRules.RecruitmentPassPercent;
        CompletedUtc = completedUtc;
    }

    public Guid JobApplicationId { get; private set; }
    public int AttemptNo { get; private set; }

    /// <summary>0 to 100.</summary>
    public int ScorePercent { get; private set; }

    /// <summary>60% or more (BR-13).</summary>
    public bool Passed { get; private set; }

    /// <summary>Chosen option per question. Stored as JSON (AnswersJson in JH-DCS).</summary>
    public List<int> Answers { get; private set; } = [];
    public DateTime CompletedUtc { get; private set; }
    public SimulationCertificate? Certificate { get; private set; }

    /// <summary>FR-REC-05: only a passed attempt gets a certificate, and only one.</summary>
    public SimulationCertificate IssueCertificate(string certificateCode, DateTime nowUtc)
    {
        if (!Passed) throw new DomainException("NOT_PASSED", "A certificate is issued only for a passed attempt.");
        if (Certificate is not null) throw new DomainException("CERTIFICATE_EXISTS", "A certificate was already issued for this attempt.");
        Certificate = new SimulationCertificate(Id, certificateCode, nowUtc);
        return Certificate;
    }
}

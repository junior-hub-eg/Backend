using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Recruitment;

namespace JuniorHub.Tests.Domain;

public sealed class RecruitmentTests
{
    private static readonly DateTime Now = new(2026, 10, 17, 9, 0, 0, DateTimeKind.Utc);
    private static readonly int[] FiveAnswers = [0, 1, 2, 3, 0];

    [Theory]
    [InlineData(2, 40, false)]
    [InlineData(3, 60, true)]
    [InlineData(5, 100, true)]
    public void The_interview_passes_at_sixty_percent(int correct, int percent, bool passed)
    {
        var attempt = new JobApplication(Guid.NewGuid(), Guid.NewGuid(), Now).RecordAttempt(FiveAnswers, correct, Now);

        Assert.Equal(percent, attempt.ScorePercent);
        Assert.Equal(passed, attempt.Passed);
    }

    [Fact]
    public void A_student_who_did_not_pass_can_try_again_until_passing()
    {
        var application = new JobApplication(Guid.NewGuid(), Guid.NewGuid(), Now);

        application.RecordAttempt(FiveAnswers, 1, Now);
        Assert.Equal(ApplicationStatus.InterviewNotPassed, application.Status);

        var second = application.RecordAttempt(FiveAnswers, 4, Now);
        Assert.Equal(2, second.AttemptNo);
        Assert.Equal(ApplicationStatus.InterviewPassed, application.Status);

        var ex = Assert.Throws<DomainException>(() => application.RecordAttempt(FiveAnswers, 5, Now));
        Assert.Equal("ALREADY_PASSED", ex.Code);
    }

    [Fact]
    public void Only_a_passed_attempt_gets_one_certificate()
    {
        var application = new JobApplication(Guid.NewGuid(), Guid.NewGuid(), Now);
        var failed = application.RecordAttempt(FiveAnswers, 1, Now);
        Assert.Throws<DomainException>(() => failed.IssueCertificate("JH-SIM-4F7K2Q", Now));

        var passed = application.RecordAttempt(FiveAnswers, 5, Now);
        var certificate = passed.IssueCertificate("JH-SIM-4F7K2Q", Now);

        Assert.Equal("JH-SIM-4F7K2Q", certificate.CertificateCode);
        Assert.Throws<DomainException>(() => passed.IssueCertificate("JH-SIM-AAAAAA", Now));
    }

    [Fact]
    public void A_certificate_code_must_match_the_format()
    {
        var passed = new JobApplication(Guid.NewGuid(), Guid.NewGuid(), Now).RecordAttempt(FiveAnswers, 5, Now);
        Assert.Throws<ArgumentException>(() => passed.IssueCertificate("SIM-123", Now));
    }

    [Fact]
    public void Every_job_is_a_simulation()
    {
        var job = new JobPosting { CompanyName = "Demo Studio", Role = "Junior Frontend", Skills = "HTML", Description = "Practice" };
        Assert.True(job.IsSimulation);
    }
}

using System.Security.Cryptography;
using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Application.Learning;
using JuniorHub.Application.Students;
using JuniorHub.Domain.Activity;
using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Learning;
using JuniorHub.Domain.Recruitment;
using Microsoft.Extensions.Options;

namespace JuniorHub.Application.Recruitment;

/*
 * Recruitment Practice (US-36 to US-40): practice jobs at fictional companies, always labelled Simulation (BR-12).
 * The student applies once per job, answers its 5 fixed questions (no AI), passes with 60% or more, may try again
 * until they pass, gets XP the first time they complete a job's interview, and a certificate when they pass.
 */

public interface IRecruitmentRepository
{
    /// <summary>All practice jobs with their track, in display order.</summary>
    Task<IReadOnlyList<JobPosting>> GetJobsAsync(CancellationToken cancellationToken);

    /// <summary>A job with its track and questions, or null.</summary>
    Task<JobPosting?> GetJobAsync(Guid jobId, CancellationToken cancellationToken);

    /// <summary>The student's applications with their attempts and certificates.</summary>
    Task<IReadOnlyList<JobApplication>> GetApplicationsAsync(Guid studentId, CancellationToken cancellationToken);

    /// <summary>The student's application to a job, tracked, with attempts and certificates, or null.</summary>
    Task<JobApplication?> GetApplicationAsync(Guid studentId, Guid jobId, CancellationToken cancellationToken);

    Task<bool> CertificateCodeExistsAsync(string code, CancellationToken cancellationToken);

    /// <summary>The student's certificates, newest first.</summary>
    Task<IReadOnlyList<CertificateInfo>> GetCertificatesAsync(Guid studentId, CancellationToken cancellationToken);

    /// <summary>A certificate by its code (any case), or null.</summary>
    Task<CertificateInfo?> GetCertificateAsync(string code, CancellationToken cancellationToken);

    Task<bool> HasXpAsync(Guid studentId, XpReason reason, Guid sourceId, CancellationToken cancellationToken);

    void Add(JobApplication application);
    void Add(SimulationAttempt attempt);
    void Add(SimulationCertificate certificate);
    void Add(XpTransaction xp);
    void Add(ActivityEvent activity);
}

public sealed record CertificateInfo(
    string Code, string StudentName, string Role, string CompanyName, string TrackName, int ScorePercent, DateTime IssuedUtc);

public static class RecruitmentErrors
{
    public static readonly Error JobNotFound = new("JOB_NOT_FOUND", "We could not find this practice job.", ErrorType.NotFound);
    public static readonly Error NotInYourTracks = new(
        "JOB_NOT_IN_YOUR_TRACKS", "This practice job is for a track you are not learning. Start that track first.", ErrorType.Forbidden);
    public static readonly Error AlreadyApplied = new("ALREADY_APPLIED", "You already applied to this practice job.", ErrorType.Conflict);
    public static readonly Error NotApplied = new("NOT_APPLIED", "Apply to this practice job before the interview.", ErrorType.Conflict);
    public static readonly Error AlreadyPassed = new("ALREADY_PASSED", "You already passed this practice interview.", ErrorType.Conflict);
    public static readonly Error AnswersInvalid = new(
        "ANSWERS_INVALID", $"Answer all {BusinessRules.RecruitmentQuestionCount} questions with one of their options.", ErrorType.Validation);
    public static readonly Error CertificateNotFound = new("CERTIFICATE_NOT_FOUND", "We could not find a certificate with this code.", ErrorType.NotFound);
}

internal static class RecruitmentViews
{
    public const string Disclaimer = "Practice only. These are not real jobs.";

    public static string[] Skills(string list) => list.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public static MyApplicationDto? Application(JobApplication? a)
    {
        if (a is null) return null;
        var attempts = a.Attempts.OrderBy(t => t.AttemptNo).ToList();
        var certificate = attempts.Select(t => t.Certificate).LastOrDefault(c => c is not null);
        return new MyApplicationDto(a.Status.ToString(), a.AppliedUtc, attempts.Count,
            attempts.Count == 0 ? null : attempts.Max(t => t.ScorePercent),
            certificate is null ? null : new CertificateRefDto(certificate.CertificateCode, certificate.IssuedUtc));
    }

    public static JobSummaryDto Summary(JobPosting job, bool inMyTracks, JobApplication? application) => new(
        job.Id, job.CompanyName, job.Role, job.Track.Code, job.Track.Name, job.Level.ToString(), Skills(job.Skills), job.Description,
        job.IsSimulation, inMyTracks, Application(application));
}

/// <summary>US-36: the practice jobs of the tracks the student learns (decision of 21 Oct 2026), with their application.</summary>
public sealed class GetJobsHandler(ICurrentStudent currentStudent, IRecruitmentRepository recruitment, ILearningRepository learning)
{
    public async Task<Result<JobListDto>> HandleAsync(CancellationToken cancellationToken)
    {
        var myTracks = (await learning.GetActiveStudentTracksAsync(currentStudent.Id, cancellationToken)).Select(t => t.TrackId).ToHashSet();
        var applications = (await recruitment.GetApplicationsAsync(currentStudent.Id, cancellationToken)).ToDictionary(a => a.JobPostingId);
        var jobs = (await recruitment.GetJobsAsync(cancellationToken))
            .Where(j => myTracks.Contains(j.TrackId))
            .OrderBy(j => j.SortOrder)
            .Select(j => RecruitmentViews.Summary(j, true, applications.GetValueOrDefault(j.Id)))
            .ToList();
        return new JobListDto(true, "Simulation", RecruitmentViews.Disclaimer, jobs);
    }
}

/// <summary>Public practice jobs catalog (Section 6): all simulation jobs, without requiring student auth.</summary>
public sealed class GetPublicJobsHandler(IRecruitmentRepository recruitment)
{
    public async Task<JobListDto> HandleAsync(string? track, string? search, CancellationToken cancellationToken)
    {
        var jobs = await recruitment.GetJobsAsync(cancellationToken);
        if (!string.IsNullOrWhiteSpace(track))
        {
            jobs = jobs.Where(j => j.Track.Code.Equals(track, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            var q = search.Trim();
            jobs = jobs.Where(j =>
                j.Role.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                j.CompanyName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                j.Description.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                j.Skills.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        var summaries = jobs
            .OrderBy(j => j.SortOrder)
            .Select(j => RecruitmentViews.Summary(j, inMyTracks: true, application: null))
            .ToList();

        return new JobListDto(true, "Simulation", RecruitmentViews.Disclaimer, summaries);
    }
}

/// <summary>A practice job with the student's application, and its 5 questions (without answers) once they applied.</summary>
public sealed class GetJobHandler(ICurrentStudent currentStudent, IRecruitmentRepository recruitment, ILearningRepository learning)
{
    public async Task<Result<JobDetailDto>> HandleAsync(Guid jobId, CancellationToken cancellationToken)
    {
        var job = await recruitment.GetJobAsync(jobId, cancellationToken);
        if (job is null) return RecruitmentErrors.JobNotFound;
        // A job the student already applied to stays open (for its result and certificate) even after a track change.
        if (!await MyJobs.IsOpenAsync(currentStudent.Id, job, recruitment, learning, cancellationToken)) return RecruitmentErrors.NotInYourTracks;
        return await JobDetail.LoadAsync(currentStudent.Id, job, recruitment, learning, cancellationToken);
    }
}

internal static class MyJobs
{
    public static async Task<bool> InMyTracksAsync(Guid studentId, JobPosting job, ILearningRepository learning, CancellationToken cancellationToken) =>
        (await learning.GetActiveStudentTracksAsync(studentId, cancellationToken)).Any(t => t.TrackId == job.TrackId);

    public static async Task<bool> IsOpenAsync(
        Guid studentId, JobPosting job, IRecruitmentRepository recruitment, ILearningRepository learning, CancellationToken cancellationToken) =>
        await InMyTracksAsync(studentId, job, learning, cancellationToken)
        || await recruitment.GetApplicationAsync(studentId, job.Id, cancellationToken) is not null;
}

internal static class JobDetail
{
    public static async Task<JobDetailDto> LoadAsync(
        Guid studentId, JobPosting job, IRecruitmentRepository recruitment, ILearningRepository learning, CancellationToken cancellationToken)
    {
        var myTracks = (await learning.GetActiveStudentTracksAsync(studentId, cancellationToken)).Select(t => t.TrackId).ToHashSet();
        var application = await recruitment.GetApplicationAsync(studentId, job.Id, cancellationToken);
        // DR-11: the correct answers never leave the server.
        var questions = application is null
            ? []
            : job.Questions.OrderBy(q => q.SortOrder).Select(q => new InterviewQuestionDto(q.Id, q.Prompt, q.Options)).ToList();
        return new JobDetailDto(RecruitmentViews.Summary(job, myTracks.Contains(job.TrackId), application), RecruitmentViews.Disclaimer, questions);
    }
}

/// <summary>US-37: applies to a practice job, once per job (DR-05).</summary>
public sealed class ApplyToJobHandler(
    ICurrentStudent currentStudent, IRecruitmentRepository recruitment, ILearningRepository learning, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<JobDetailDto>> HandleAsync(Guid jobId, CancellationToken cancellationToken)
    {
        var job = await recruitment.GetJobAsync(jobId, cancellationToken);
        if (job is null) return RecruitmentErrors.JobNotFound;
        if (await recruitment.GetApplicationAsync(currentStudent.Id, jobId, cancellationToken) is not null) return RecruitmentErrors.AlreadyApplied;
        if (!await MyJobs.InMyTracksAsync(currentStudent.Id, job, learning, cancellationToken)) return RecruitmentErrors.NotInYourTracks;

        recruitment.Add(new JobApplication(currentStudent.Id, jobId, clock.GetUtcNow().UtcDateTime));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await JobDetail.LoadAsync(currentStudent.Id, job, recruitment, learning, cancellationToken);
    }
}

/// <summary>
/// US-38 and US-39: grades the 5 answers (60% passes). The first completed interview of a job gives XP once; a pass
/// issues a certificate (US-40). A student who did not pass may try again.
/// </summary>
public sealed class SubmitInterviewHandler(
    ICurrentStudent currentStudent,
    IRecruitmentRepository recruitment,
    IStudentRepository students,
    IUnitOfWork unitOfWork,
    IXpRules xpRules,
    TimeProvider clock)
{
    private const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public async Task<Result<InterviewResultDto>> HandleAsync(Guid jobId, InterviewAnswersRequest request, CancellationToken cancellationToken)
    {
        var job = await recruitment.GetJobAsync(jobId, cancellationToken);
        if (job is null) return RecruitmentErrors.JobNotFound;
        var application = await recruitment.GetApplicationAsync(currentStudent.Id, jobId, cancellationToken);
        if (application is null) return RecruitmentErrors.NotApplied;
        if (application.Status == ApplicationStatus.InterviewPassed) return RecruitmentErrors.AlreadyPassed;

        var questions = job.Questions.OrderBy(q => q.SortOrder).ToList();
        var answers = request.Answers;
        if (answers is null || answers.Count != BusinessRules.RecruitmentQuestionCount || questions.Count != answers.Count
            || answers.Where((a, i) => a < 0 || a >= questions[i].Options.Count).Any())
            return RecruitmentErrors.AnswersInvalid;
        var student = await students.GetWithUserAndSchoolAsync(currentStudent.Id, cancellationToken);
        if (student is null) return StudentErrors.NotFound;

        var now = clock.GetUtcNow().UtcDateTime;
        var results = questions.Select((q, i) => new InterviewAnswerDto(q.Id, q.Prompt, q.Options, answers[i], q.CorrectOptionIndex,
            answers[i] == q.CorrectOptionIndex, q.Feedback)).ToList();
        var attempt = application.RecordAttempt(answers, results.Count(r => r.Correct), now);
        recruitment.Add(attempt);

        var xpAwarded = 0;
        if (!await recruitment.HasXpAsync(student.Id, XpReason.SimulationCompleted, job.Id, cancellationToken))
        {
            xpAwarded = await xpRules.PointsAsync(student.Id, XpReason.SimulationCompleted, cancellationToken);
            if (xpAwarded > 0) recruitment.Add(student.AwardXp(XpReason.SimulationCompleted, job.Id, xpAwarded, now));
        }

        CertificateRefDto? certificate = null;
        if (attempt.Passed)
        {
            var issued = attempt.IssueCertificate(await NewCodeAsync(cancellationToken), now);
            recruitment.Add(issued);
            certificate = new CertificateRefDto(issued.CertificateCode, issued.IssuedUtc);
        }
        recruitment.Add(new ActivityEvent(student.Id, student.SchoolId, ActivityType.SimulationCompleted,
            attempt.Passed ? $"Passed the practice interview for {job.Role}" : $"Practised the interview for {job.Role}", job.Id, now));
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new InterviewResultDto(attempt.AttemptNo, attempt.ScorePercent, attempt.Passed, BusinessRules.RecruitmentPassPercent,
            xpAwarded, student.TotalXp, results, certificate, attempt.Passed ? SimulationCertificate.Disclaimer : null);
    }

    private async Task<string> NewCodeAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            var code = "JH-SIM-" + new string(Enumerable.Range(0, 6).Select(_ => CodeAlphabet[RandomNumberGenerator.GetInt32(CodeAlphabet.Length)]).ToArray());
            if (!await recruitment.CertificateCodeExistsAsync(code, cancellationToken)) return code;
        }
    }
}

/// <summary>The student's simulation certificates and issued track / capstone certificates (shown on Certification), newest first.</summary>
public sealed class GetMyCertificatesHandler(
    ICurrentStudent currentStudent, IRecruitmentRepository recruitment, Certificates.ITrackCertificateRepository trackCertificates)
{
    public async Task<Result<IReadOnlyList<CertificateDto>>> HandleAsync(CancellationToken cancellationToken)
    {
        var simulations = (await recruitment.GetCertificatesAsync(currentStudent.Id, cancellationToken)).Select(CertificateDto.From);
        var tracks = (await trackCertificates.GetIssuedForStudentAsync(currentStudent.Id, cancellationToken)).Select(CertificateDto.From);
        return simulations.Concat(tracks).OrderByDescending(c => c.IssuedUtc).ToList();
    }
}

/// <summary>
/// Anyone can check a certificate by its code: a simulation certificate (JH-SIM-..., always says it is not a job offer)
/// or a track / capstone certificate the admin signed (JH-CRT-..., a revoked one shows as Revoked).
/// </summary>
public sealed class VerifyCertificateHandler(IRecruitmentRepository recruitment, Certificates.ITrackCertificateRepository trackCertificates)
{
    public async Task<Result<CertificateDto>> HandleAsync(string code, CancellationToken cancellationToken)
    {
        var trimmed = code.Trim();
        if (trimmed.StartsWith("JH-CRT-", StringComparison.OrdinalIgnoreCase))
            return await trackCertificates.GetPublicAsync(trimmed, cancellationToken) is { } t ? CertificateDto.From(t) : RecruitmentErrors.CertificateNotFound;
        return await recruitment.GetCertificateAsync(trimmed, cancellationToken) is { } c ? CertificateDto.From(c) : RecruitmentErrors.CertificateNotFound;
    }
}

public sealed record JobListDto(bool IsSimulation, string Label, string Disclaimer, IReadOnlyList<JobSummaryDto> Jobs);

/// <param name="InMyTracks">The job is in a track the student learns (listed first).</param>
/// <param name="MyApplication">Null until the student applies.</param>
public sealed record JobSummaryDto(
    Guid Id, string CompanyName, string Role, string TrackCode, string TrackName, string Level, IReadOnlyList<string> Skills,
    string Description, bool IsSimulation, bool InMyTracks, MyApplicationDto? MyApplication);

/// <param name="Status">Applied, InterviewPassed or InterviewNotPassed.</param>
public sealed record MyApplicationDto(string Status, DateTime AppliedUtc, int Attempts, int? BestScorePercent, CertificateRefDto? Certificate);

public sealed record CertificateRefDto(string Code, DateTime IssuedUtc);

/// <param name="Questions">Empty until the student applies.</param>
public sealed record JobDetailDto(JobSummaryDto Job, string Disclaimer, IReadOnlyList<InterviewQuestionDto> Questions);

public sealed record InterviewQuestionDto(Guid Id, string Prompt, IReadOnlyList<string> Options);

/// <param name="Answers">One option index per question, in order.</param>
public sealed record InterviewAnswersRequest(List<int>? Answers);

public sealed record InterviewAnswerDto(
    Guid QuestionId, string Prompt, IReadOnlyList<string> Options, int Chosen, int CorrectOptionIndex, bool Correct, string Feedback);

/// <param name="Disclaimer">On a pass: "Simulation completed. This is not a job offer."</param>
public sealed record InterviewResultDto(
    int AttemptNo, int ScorePercent, bool Passed, int PassPercent, int XpAwarded, int TotalXp, IReadOnlyList<InterviewAnswerDto> Results,
    CertificateRefDto? Certificate, string? Disclaimer);

/// <param name="Kind">Simulation, TrackCompletion or Capstone (added 26 Oct 2026; the fields before it are unchanged).</param>
/// <param name="Status">Issued or Revoked.</param>
/// <param name="Title">The certificate's title (track / capstone certificates); for a simulation, the role.</param>
public sealed record CertificateDto(
    string Code, string StudentName, string Role, string CompanyName, string TrackName, int ScorePercent, DateTime IssuedUtc,
    bool IsSimulation, string Disclaimer,
    string Kind = "Simulation", string Status = "Issued", string? Title = null, string? TrackCode = null, DateTime? RevokedUtc = null,
    string? SignerName = null, string? SignerTitle = null)
{
    public const string TrackDisclaimer = "Issued and signed by Junior Hub.";
    public const string RevokedDisclaimer = "This certificate was revoked and is no longer valid.";

    internal static CertificateDto From(CertificateInfo c) =>
        new(c.Code, c.StudentName, c.Role, c.CompanyName, c.TrackName, c.ScorePercent, c.IssuedUtc, true, SimulationCertificate.Disclaimer,
            Title: c.Role);

    internal static CertificateDto From(Certificates.PublicTrackCertificate c)
    {
        var revoked = c.Status == Domain.Tracks.TrackCertificateStatus.Revoked;
        return new(c.CredentialId, c.StudentName, c.Title, "Junior Hub", c.TrackName, (int)Math.Round(c.Score ?? 0), c.IssuedUtc, false,
            revoked ? RevokedDisclaimer : TrackDisclaimer, c.Kind.ToString(), revoked ? "Revoked" : "Issued", c.Title, c.TrackCode, c.RevokedUtc,
            c.SignerName, c.SignerTitle);
    }
}

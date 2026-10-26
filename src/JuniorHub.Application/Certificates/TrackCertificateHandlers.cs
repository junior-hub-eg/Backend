using System.Security.Cryptography;
using FluentValidation;
using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Auth;
using JuniorHub.Application.Common;
using JuniorHub.Application.Platform;
using JuniorHub.Application.Students;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Tracks;

namespace JuniorHub.Application.Certificates;

/// <summary>Track completion and capstone certificates the admin signs (admin certificates, 26 Oct 2026).</summary>
public interface ITrackCertificateRepository
{
    /// <summary>One page of certificates, newest first, with the counts per status for the same filters.</summary>
    Task<AdminCertificatePageDto> SearchAsync(AdminCertificateFilter filter, int page, int pageSize, CancellationToken cancellationToken);

    Task<AdminCertificateStatsDto> GetStatsAsync(DateTime monthStartUtc, CancellationToken cancellationToken);

    Task<AdminCertificateDto?> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>The certificate, tracked, or null.</summary>
    Task<TrackCertificate?> FindAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> CredentialIdExistsAsync(string credentialId, CancellationToken cancellationToken);

    /// <summary>Whether the student has a pending or issued certificate of that kind in that track.</summary>
    Task<bool> HasActiveAsync(Guid studentId, Guid trackId, TrackCertificateKind kind, CancellationToken cancellationToken);

    /// <summary>
    /// Students who earned a certificate and have none for it yet (any status, so a revoked one is not made again):
    /// every lesson of a track done, or a completed squad project (one per squad). Optionally for one student.
    /// </summary>
    Task<IReadOnlyList<CertificateCandidate>> GetEligibleAsync(Guid? studentId, CancellationToken cancellationToken);

    /// <summary>The track by its code (any case), or null.</summary>
    Task<CertificateTrackRef?> GetTrackAsync(string code, CancellationToken cancellationToken);

    /// <summary>
    /// Each course level a student has started (or every student's when null): its lessons and how many are done,
    /// its best passed exam score, and whether a course level certificate exists for it already.
    /// </summary>
    Task<IReadOnlyList<CourseLevelProgress>> GetCourseLevelProgressAsync(Guid? studentId, CancellationToken cancellationToken);

    /// <summary>Lessons done in the track, in percent (0 to 100).</summary>
    Task<decimal> GetTrackProgressAsync(Guid studentId, Guid trackId, CancellationToken cancellationToken);

    /// <summary>The student's newest completed squad project, for a capstone issued by hand, or null.</summary>
    Task<CertificateSquadRef?> GetLatestCompletedSquadAsync(Guid studentId, CancellationToken cancellationToken);

    /// <summary>An issued or revoked certificate by its credential id (any case); a pending one is not public.</summary>
    Task<PublicTrackCertificate?> GetPublicAsync(string credentialId, CancellationToken cancellationToken);

    /// <summary>The student's issued certificates, newest first.</summary>
    Task<IReadOnlyList<PublicTrackCertificate>> GetIssuedForStudentAsync(Guid studentId, CancellationToken cancellationToken);

    void Add(TrackCertificate certificate);
}

public sealed record AdminCertificateFilter(TrackCertificateStatus? Status, string? TrackCode, TrackCertificateKind? Kind, string? Search);

public sealed record CertificateCandidate(
    Guid StudentId, Guid TrackId, string TrackName, TrackCertificateKind Kind, Guid? SquadId, string? ProjectTitle, decimal? Score,
    Guid? ModuleId = null, string? ModuleTitle = null, TrackLevel? Level = null);

/// <param name="ExamScore">The best passed exam score in percent; null when the exam is not passed.</param>
public sealed record CourseLevelProgress(
    Guid StudentId, Guid TrackId, string TrackName, Guid ModuleId, string ModuleTitle, TrackLevel Level, int Lessons, int LessonsDone,
    decimal? ExamScore, bool HasCertificate);

public sealed record CertificateTrackRef(Guid Id, string Code, string Name);

public sealed record CertificateSquadRef(Guid Id, string ProjectTitle, decimal? Score);

public sealed record PublicTrackCertificate(
    string CredentialId, string StudentName, string Title, string TrackCode, string TrackName, TrackCertificateKind Kind,
    TrackCertificateStatus Status, decimal? Score, DateTime IssuedUtc, DateTime? RevokedUtc, string? SignerName, string? SignerTitle);

/// <param name="Kind">TrackCompletion, Capstone or CourseLevel.</param>
/// <param name="Status">Pending, Issued or Revoked.</param>
/// <param name="Score">Track progress, the project's score or the level exam's score, in percent, when known.</param>
/// <param name="CourseTitle">The course of a CourseLevel certificate, for example "HTML".</param>
/// <param name="Level">The finished level of a CourseLevel certificate: Beginner, Intermediate or Advanced.</param>
public sealed record AdminCertificateDto(
    Guid Id, Guid StudentId, string StudentName, string? PhotoUrl, Guid TrackId, string TrackCode, string TrackName, string Kind,
    string Title, string CredentialId, string Status, DateTime RequestedUtc, DateTime? IssuedUtc, DateTime? RevokedUtc, string? RevokeReason,
    decimal? Score, Guid? SquadId, string? SquadName, string? SignerName, string? SignerTitle, string? CourseTitle = null, string? Level = null);

/// <summary>Counts per status for the tabs, with the same track, kind and search filters.</summary>
public sealed record AdminCertificateCountsDto(int All, int Pending, int Issued, int Revoked);

public sealed record AdminCertificatePageDto(
    IReadOnlyList<AdminCertificateDto> Items, int Total, int Page, int PageSize, AdminCertificateCountsDto Counts);

public sealed record CertificateTrackCountDto(string TrackCode, string TrackName, int Issued, int Pending, int Revoked);

public sealed record AdminCertificateStatsDto(
    int Issued, int Pending, int Revoked, int IssuedThisMonth, IReadOnlyList<CertificateTrackCountDto> ByTrack);

public sealed record CertificateScanResultDto(int Added);

/// <param name="Kind">TrackCompletion (default) or Capstone.</param>
/// <param name="Title">Optional; by default "{Track} Track Completion" or "Capstone Project: {project}".</param>
public sealed record IssueCertificateRequest(Guid? StudentId, string? TrackCode, string? Kind, string? Title);

public sealed record RevokeCertificateRequest(string? Reason);

public static class CertificateErrors
{
    public static readonly Error NotFound = new("CERTIFICATE_NOT_FOUND", "We could not find this certificate.", ErrorType.NotFound);
    public static readonly Error StudentNotFound = new("STUDENT_NOT_FOUND", "We could not find this student.", ErrorType.NotFound);
    public static readonly Error TrackNotFound = new("TRACK_NOT_FOUND", "We could not find this track.", ErrorType.NotFound);
    public static readonly Error NotPending = new("CERTIFICATE_NOT_PENDING", "Only a certificate awaiting approval can be approved.", ErrorType.Conflict);
    public static readonly Error AlreadyRevoked = new("CERTIFICATE_ALREADY_REVOKED", "This certificate is already revoked.", ErrorType.Conflict);
    public static readonly Error AlreadyExists = new(
        "CERTIFICATE_EXISTS", "The student already has a pending or issued certificate of this kind for this track.", ErrorType.Conflict);
}

internal static class CertificateTitles
{
    public static string For(TrackCertificateKind kind, string trackName, string? projectTitle) => kind == TrackCertificateKind.Capstone
        ? string.IsNullOrWhiteSpace(projectTitle) ? $"{trackName} Capstone Project" : $"Capstone Project: {projectTitle}"
        : $"{trackName} Track Completion";

    /// <summary>For example "HTML · Beginner Level".</summary>
    public static string ForLevel(string courseTitle, TrackLevel level) => $"{courseTitle} · {level} Level";

    public static AdminCertificateFilter? ParseFilter(string? status, string? trackCode, string? kind, string? search, out Error? error)
    {
        error = null;
        TrackCertificateStatus? s = null;
        TrackCertificateKind? k = null;
        var errors = new Dictionary<string, string[]>();
        if (!string.IsNullOrWhiteSpace(status) && !status.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            if (Enum.TryParse<TrackCertificateStatus>(status, true, out var parsed) && Enum.IsDefined(parsed)) s = parsed;
            else errors["status"] = ["Status must be Pending, Issued or Revoked."];
        }
        if (!string.IsNullOrWhiteSpace(kind) && !kind.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            if (Enum.TryParse<TrackCertificateKind>(kind, true, out var parsed) && Enum.IsDefined(parsed)) k = parsed;
            else errors["kind"] = ["Kind must be TrackCompletion, Capstone or CourseLevel."];
        }
        if (errors.Count > 0)
        {
            error = Error.Validation(errors);
            return null;
        }
        return new AdminCertificateFilter(s, string.IsNullOrWhiteSpace(trackCode) || trackCode.Equals("all", StringComparison.OrdinalIgnoreCase)
            ? null : trackCode.Trim(), k, string.IsNullOrWhiteSpace(search) ? null : search.Trim());
    }
}

/// <summary>Makes credential ids that are not used yet, for example "JH-CRT-4F7K2Q".</summary>
public sealed class CredentialIds(ITrackCertificateRepository certificates)
{
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private readonly HashSet<string> _taken = [];

    public async Task<string> NewAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            var code = "JH-CRT-" + new string(Enumerable.Range(0, 6).Select(_ => Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)]).ToArray());
            if (_taken.Add(code) && !await certificates.CredentialIdExistsAsync(code, cancellationToken)) return code;
        }
    }
}

/// <summary>
/// Finds the students who earned a certificate and adds a pending one for each (idempotent). Runs from the admin's
/// "Find eligible students" and at the moment a lesson or a level exam is passed or a squad project is approved.
/// </summary>
public sealed class TrackCertificateScanner(
    ITrackCertificateRepository certificates, IUnitOfWork unitOfWork, TimeProvider clock, Learning.ILevelExams? exams = null)
{
    public async Task<int> ScanAsync(Guid? studentId, CancellationToken cancellationToken) =>
        (await AddMissingAsync(studentId, cancellationToken)).Count;

    /// <summary>Adds a pending certificate for each one earned and not given yet, and returns them.</summary>
    public async Task<IReadOnlyList<CertificateCandidate>> AddMissingAsync(Guid? studentId, CancellationToken cancellationToken)
    {
        var eligible = (await certificates.GetEligibleAsync(studentId, cancellationToken)).ToList();
        eligible.AddRange(await FinishedLevelsAsync(studentId, cancellationToken));
        if (eligible.Count == 0) return eligible;

        var now = clock.GetUtcNow().UtcDateTime;
        var ids = new CredentialIds(certificates);
        foreach (var c in eligible)
            certificates.Add(new TrackCertificate(c.StudentId, c.TrackId, c.Kind,
                c.Kind == TrackCertificateKind.CourseLevel ? CertificateTitles.ForLevel(c.ModuleTitle!, c.Level!.Value) : CertificateTitles.For(c.Kind, c.TrackName, c.ProjectTitle),
                await ids.NewAsync(cancellationToken), now, c.SquadId, c.Score, c.ModuleId, c.Level));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return eligible;
    }

    /// <summary>
    /// Course levels finished with no certificate yet: every lesson done and the exam passed (a level with no exam
    /// needs its lessons only). A level skipped by the placement test has no lessons done, so it gets none.
    /// </summary>
    private async Task<IReadOnlyList<CertificateCandidate>> FinishedLevelsAsync(Guid? studentId, CancellationToken cancellationToken) =>
        (await certificates.GetCourseLevelProgressAsync(studentId, cancellationToken))
            .Where(p => !p.HasCertificate && p.Lessons > 0 && p.LessonsDone >= p.Lessons
                && (p.ExamScore is not null || (exams is not null && exams.For(p.ModuleId, p.Level).Count == 0)))
            .Select(p => new CertificateCandidate(p.StudentId, p.TrackId, p.TrackName, TrackCertificateKind.CourseLevel, null, null,
                p.ExamScore ?? 100m, p.ModuleId, p.ModuleTitle, p.Level))
            .ToList();

    /// <summary>For the learning and project hooks: never fails the action that triggered it.</summary>
    public async Task TryScanAsync(Guid studentId, CancellationToken cancellationToken)
    {
        try
        {
            await ScanAsync(studentId, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The admin's scan finds the student later.
        }
    }
}

/// <summary>GET /admin/certificates: paged, filtered by status, track, kind and a search on name, title or credential id.</summary>
public sealed class GetAdminCertificatesHandler(ITrackCertificateRepository certificates)
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;

    public async Task<Result<AdminCertificatePageDto>> HandleAsync(
        string? status, string? trackCode, string? kind, string? q, int? page, int? pageSize, CancellationToken cancellationToken)
    {
        var filter = CertificateTitles.ParseFilter(status, trackCode, kind, q, out var error);
        if (filter is null) return error!;
        var p = Math.Max(1, page ?? 1);
        var size = Math.Clamp(pageSize ?? DefaultPageSize, 1, MaxPageSize);
        return await certificates.SearchAsync(filter, p, size, cancellationToken);
    }
}

public sealed class GetAdminCertificateStatsHandler(ITrackCertificateRepository certificates, TimeProvider clock)
{
    public async Task<Result<AdminCertificateStatsDto>> HandleAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        return await certificates.GetStatsAsync(new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc), cancellationToken);
    }
}

public sealed class GetAdminCertificateHandler(ITrackCertificateRepository certificates)
{
    public async Task<Result<AdminCertificateDto>> HandleAsync(Guid id, CancellationToken cancellationToken) =>
        await certificates.GetAsync(id, cancellationToken) is { } c ? c : CertificateErrors.NotFound;
}

public sealed class ScanCertificatesHandler(TrackCertificateScanner scanner)
{
    public async Task<Result<CertificateScanResultDto>> HandleAsync(CancellationToken cancellationToken) =>
        new CertificateScanResultDto(await scanner.ScanAsync(null, cancellationToken));
}

/// <summary>Signs certificates and tells the student.</summary>
public sealed class CertificateSigner(
    ICurrentAdmin currentAdmin, IUserRepository users, IUnitOfWork unitOfWork, NotificationService notifications, TimeProvider clock)
{
    public async Task SignAsync(TrackCertificate certificate, CancellationToken cancellationToken)
    {
        var admin = await users.FindByIdAsync(currentAdmin.Id, cancellationToken);
        certificate.Issue(currentAdmin.Id, string.IsNullOrWhiteSpace(admin?.FullName) ? TrackCertificate.AdminSignerTitle : admin.FullName,
            clock.GetUtcNow().UtcDateTime);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await notifications.SendAsync(certificate.StudentId, NotificationType.CertificateIssued, "/learner/certification", certificate.CredentialId,
            $"مبروك! حصلت على شهادة: {certificate.Title}", $"Congratulations! You earned a certificate: {certificate.Title}", cancellationToken);
    }
}

/// <summary>POST /admin/certificates/{id}/approve: Pending to Issued, signed by the admin; the student is notified.</summary>
public sealed class ApproveCertificateHandler(ITrackCertificateRepository certificates, CertificateSigner signer)
{
    public async Task<Result<AdminCertificateDto>> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        var certificate = await certificates.FindAsync(id, cancellationToken);
        if (certificate is null) return CertificateErrors.NotFound;
        if (certificate.Status != TrackCertificateStatus.Pending) return CertificateErrors.NotPending;

        await signer.SignAsync(certificate, cancellationToken);
        return (await certificates.GetAsync(id, cancellationToken))!;
    }
}

internal sealed class RevokeCertificateRequestValidator : AbstractValidator<RevokeCertificateRequest>
{
    public RevokeCertificateRequestValidator()
    {
        RuleFor(x => x.Reason).Must(r => !string.IsNullOrWhiteSpace(r)).WithMessage("Write why the certificate is revoked.")
            .MaximumLength(TrackCertificate.ReasonMaxLength);
    }
}

/// <summary>POST /admin/certificates/{id}/revoke: verification then shows the certificate as revoked.</summary>
public sealed class RevokeCertificateHandler(
    IValidator<RevokeCertificateRequest> validator, ITrackCertificateRepository certificates, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<AdminCertificateDto>> HandleAsync(Guid id, RevokeCertificateRequest request, CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(request, cancellationToken) is { } invalid) return invalid;
        var certificate = await certificates.FindAsync(id, cancellationToken);
        if (certificate is null) return CertificateErrors.NotFound;
        if (certificate.Status == TrackCertificateStatus.Revoked) return CertificateErrors.AlreadyRevoked;

        certificate.Revoke(request.Reason!, clock.GetUtcNow().UtcDateTime);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return (await certificates.GetAsync(id, cancellationToken))!;
    }
}

internal sealed class IssueCertificateRequestValidator : AbstractValidator<IssueCertificateRequest>
{
    public IssueCertificateRequestValidator()
    {
        RuleFor(x => x.StudentId).NotNull().NotEqual(Guid.Empty);
        RuleFor(x => x.TrackCode).Must(c => !string.IsNullOrWhiteSpace(c)).WithMessage("Choose a track.");
        RuleFor(x => x.Kind)
            .Must(k => string.IsNullOrWhiteSpace(k) || (Enum.TryParse<TrackCertificateKind>(k, true, out var parsed) && Enum.IsDefined(parsed)))
            .WithMessage("Kind must be TrackCompletion or Capstone.")
            .Must(k => !string.Equals(k?.Trim(), nameof(TrackCertificateKind.CourseLevel), StringComparison.OrdinalIgnoreCase))
            .WithMessage("Kind must be TrackCompletion or Capstone: course level certificates come from the student's finished levels.");
        RuleFor(x => x.Title).MaximumLength(TrackCertificate.TitleMaxLength);
    }
}

/// <summary>POST /admin/certificates: the admin issues and signs a certificate by hand.</summary>
public sealed class IssueCertificateHandler(
    IValidator<IssueCertificateRequest> validator,
    ITrackCertificateRepository certificates,
    IStudentRepository students,
    CertificateSigner signer,
    TimeProvider clock)
{
    public async Task<Result<AdminCertificateDto>> HandleAsync(IssueCertificateRequest request, CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(request, cancellationToken) is { } invalid) return invalid;
        var student = await students.GetWithUserAndSchoolAsync(request.StudentId!.Value, cancellationToken);
        if (student is null) return CertificateErrors.StudentNotFound;
        var track = await certificates.GetTrackAsync(request.TrackCode!.Trim(), cancellationToken);
        if (track is null) return CertificateErrors.TrackNotFound;
        var kind = string.IsNullOrWhiteSpace(request.Kind) ? TrackCertificateKind.TrackCompletion : Enum.Parse<TrackCertificateKind>(request.Kind, true);
        if (await certificates.HasActiveAsync(student.Id, track.Id, kind, cancellationToken)) return CertificateErrors.AlreadyExists;

        CertificateSquadRef? squad = null;
        decimal? score;
        if (kind == TrackCertificateKind.Capstone)
        {
            squad = await certificates.GetLatestCompletedSquadAsync(student.Id, cancellationToken);
            score = squad?.Score;
        }
        else score = await certificates.GetTrackProgressAsync(student.Id, track.Id, cancellationToken);

        var title = string.IsNullOrWhiteSpace(request.Title) ? CertificateTitles.For(kind, track.Name, squad?.ProjectTitle) : request.Title.Trim();
        var certificate = new TrackCertificate(student.Id, track.Id, kind, title, await new CredentialIds(certificates).NewAsync(cancellationToken),
            clock.GetUtcNow().UtcDateTime, squad?.Id, score);
        certificates.Add(certificate);
        await signer.SignAsync(certificate, cancellationToken);
        return (await certificates.GetAsync(certificate.Id, cancellationToken))!;
    }
}

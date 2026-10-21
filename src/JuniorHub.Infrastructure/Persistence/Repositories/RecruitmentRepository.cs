using JuniorHub.Application.Recruitment;
using JuniorHub.Domain.Activity;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Learning;
using JuniorHub.Domain.Recruitment;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

internal sealed class RecruitmentRepository(JuniorHubDbContext db) : IRecruitmentRepository
{
    public async Task<IReadOnlyList<JobPosting>> GetJobsAsync(CancellationToken cancellationToken) =>
        await db.JobPostings.AsNoTracking().Include(j => j.Track).OrderBy(j => j.SortOrder).ToListAsync(cancellationToken);

    public Task<JobPosting?> GetJobAsync(Guid jobId, CancellationToken cancellationToken) =>
        db.JobPostings.AsNoTracking().Include(j => j.Track).Include(j => j.Questions).SingleOrDefaultAsync(j => j.Id == jobId, cancellationToken);

    public async Task<IReadOnlyList<JobApplication>> GetApplicationsAsync(Guid studentId, CancellationToken cancellationToken) =>
        await db.JobApplications.AsNoTracking()
            .Include(a => a.Attempts).ThenInclude(t => t.Certificate)
            .Where(a => a.StudentId == studentId)
            .ToListAsync(cancellationToken);

    public Task<JobApplication?> GetApplicationAsync(Guid studentId, Guid jobId, CancellationToken cancellationToken) =>
        db.JobApplications
            .Include(a => a.Attempts).ThenInclude(t => t.Certificate)
            .SingleOrDefaultAsync(a => a.StudentId == studentId && a.JobPostingId == jobId, cancellationToken);

    public Task<bool> CertificateCodeExistsAsync(string code, CancellationToken cancellationToken) =>
        db.SimulationCertificates.AnyAsync(c => c.CertificateCode == code, cancellationToken);

    public async Task<IReadOnlyList<CertificateInfo>> GetCertificatesAsync(Guid studentId, CancellationToken cancellationToken) =>
        await ToInfo(Certificates().Where(x => x.Application.StudentId == studentId).OrderByDescending(x => x.Certificate.IssuedUtc))
            .ToListAsync(cancellationToken);

    public Task<CertificateInfo?> GetCertificateAsync(string code, CancellationToken cancellationToken)
    {
        var upper = code.ToUpperInvariant();
        return ToInfo(Certificates().Where(x => x.Certificate.CertificateCode == upper)).SingleOrDefaultAsync(cancellationToken);
    }

    // Filters go on the joined entities before the projection, so SQL Server can translate them.
    private IQueryable<CertificateJoin> Certificates() =>
        from c in db.SimulationCertificates.AsNoTracking()
        join t in db.SimulationAttempts on c.SimulationAttemptId equals t.Id
        join a in db.JobApplications on t.JobApplicationId equals a.Id
        join s in db.Students on a.StudentId equals s.Id
        select new CertificateJoin { Certificate = c, Attempt = t, Application = a, Student = s };

    private static IQueryable<CertificateInfo> ToInfo(IQueryable<CertificateJoin> query) =>
        query.Select(x => new CertificateInfo(
            x.Certificate.CertificateCode, x.Student.User.FullName, x.Application.JobPosting.Role, x.Application.JobPosting.CompanyName,
            x.Application.JobPosting.Track.Name, x.Attempt.ScorePercent, x.Certificate.IssuedUtc));

    private sealed class CertificateJoin
    {
        public required SimulationCertificate Certificate { get; init; }
        public required SimulationAttempt Attempt { get; init; }
        public required JobApplication Application { get; init; }
        public required Domain.People.Student Student { get; init; }
    }

    public Task<bool> HasXpAsync(Guid studentId, XpReason reason, Guid sourceId, CancellationToken cancellationToken) =>
        db.XpTransactions.AnyAsync(x => x.StudentId == studentId && x.Reason == reason && x.SourceId == sourceId, cancellationToken);

    public void Add(JobApplication application) => db.JobApplications.Add(application);
    public void Add(SimulationAttempt attempt) => db.SimulationAttempts.Add(attempt);
    public void Add(SimulationCertificate certificate) => db.SimulationCertificates.Add(certificate);
    public void Add(XpTransaction xp) => db.XpTransactions.Add(xp);
    public void Add(ActivityEvent activity) => db.ActivityEvents.Add(activity);
}

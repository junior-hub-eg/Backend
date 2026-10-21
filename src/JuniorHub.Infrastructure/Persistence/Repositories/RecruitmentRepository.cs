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
        await Certificates().Where(c => c.StudentId == studentId).OrderByDescending(c => c.Info.IssuedUtc).Select(c => c.Info)
            .ToListAsync(cancellationToken);

    public Task<CertificateInfo?> GetCertificateAsync(string code, CancellationToken cancellationToken)
    {
        var upper = code.ToUpperInvariant();
        return Certificates().Where(c => c.Info.Code == upper).Select(c => c.Info).SingleOrDefaultAsync(cancellationToken);
    }

    private IQueryable<CertificateRow> Certificates() =>
        from c in db.SimulationCertificates.AsNoTracking()
        join t in db.SimulationAttempts on c.SimulationAttemptId equals t.Id
        join a in db.JobApplications on t.JobApplicationId equals a.Id
        join s in db.Students on a.StudentId equals s.Id
        select new CertificateRow(a.StudentId, new CertificateInfo(
            c.CertificateCode, s.User.FullName, a.JobPosting.Role, a.JobPosting.CompanyName, a.JobPosting.Track.Name, t.ScorePercent, c.IssuedUtc));

    private sealed record CertificateRow(Guid StudentId, CertificateInfo Info);

    public Task<bool> HasXpAsync(Guid studentId, XpReason reason, Guid sourceId, CancellationToken cancellationToken) =>
        db.XpTransactions.AnyAsync(x => x.StudentId == studentId && x.Reason == reason && x.SourceId == sourceId, cancellationToken);

    public void Add(JobApplication application) => db.JobApplications.Add(application);
    public void Add(SimulationAttempt attempt) => db.SimulationAttempts.Add(attempt);
    public void Add(SimulationCertificate certificate) => db.SimulationCertificates.Add(certificate);
    public void Add(XpTransaction xp) => db.XpTransactions.Add(xp);
    public void Add(ActivityEvent activity) => db.ActivityEvents.Add(activity);
}

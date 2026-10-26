using JuniorHub.Application.Certificates;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Tracks;
using JuniorHub.Infrastructure.Persistence;
using JuniorHub.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Seeding;

/// <summary>
/// Demo certificates (admin certificates, 26 Oct 2026): the demo students who earned one (their completed squad projects)
/// get it, about two in three signed by the admin and the rest waiting for approval. It only runs while there are no track
/// certificates at all, so it never touches what the admin did, and only for the given demo students.
/// </summary>
internal sealed class TrackCertificateSeed(JuniorHubDbContext db, TimeProvider clock, IReadOnlyCollection<Guid> demoStudents)
{
    public async Task FillAsync(CancellationToken cancellationToken)
    {
        if (demoStudents.Count == 0 || await db.TrackCertificates.AnyAsync(cancellationToken)) return;
        var admin = await db.Users.AsNoTracking().Where(u => u.Role == UserRole.Admin).OrderBy(u => u.CreatedUtc)
            .Select(u => new { u.Id, u.FullName }).FirstOrDefaultAsync(cancellationToken);

        var repository = new TrackCertificateRepository(db);
        var eligible = (await repository.GetEligibleAsync(null, cancellationToken))
            .Where(c => demoStudents.Contains(c.StudentId))
            .OrderBy(c => c.StudentId).ThenBy(c => c.TrackId)
            .ToList();
        if (eligible.Count == 0) return;

        var now = clock.GetUtcNow().UtcDateTime;
        var ids = new CredentialIds(repository);
        for (var i = 0; i < eligible.Count; i++)
        {
            var c = eligible[i];
            var requested = now.AddDays(-(eligible.Count - i) - 2);
            var title = c.Kind == TrackCertificateKind.Capstone
                ? string.IsNullOrWhiteSpace(c.ProjectTitle) ? $"{c.TrackName} Capstone Project" : $"Capstone Project: {c.ProjectTitle}"
                : $"{c.TrackName} Track Completion";
            var certificate = new TrackCertificate(c.StudentId, c.TrackId, c.Kind, title, await ids.NewAsync(cancellationToken), requested, c.SquadId, c.Score);
            if (admin is not null && i % 3 != 2) certificate.Issue(admin.Id, admin.FullName, requested.AddDays(1));
            db.TrackCertificates.Add(certificate);
        }
        await db.SaveChangesAsync(cancellationToken);
    }
}

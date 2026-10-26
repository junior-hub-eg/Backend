using JuniorHub.Application.Admin;
using JuniorHub.Application.Learning;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Tracks;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

/// <summary>Students' requests to change track (26 Oct 2026).</summary>
internal sealed class TrackChangeRequestRepository(JuniorHubDbContext db) : ITrackChangeRequests
{
    public void Add(TrackChangeRequest request) => db.TrackChangeRequests.Add(request);

    public Task<TrackChangeRequest?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        db.TrackChangeRequests.SingleOrDefaultAsync(r => r.Id == id, cancellationToken);

    public Task<TrackChangeRequest?> FindPendingAsync(Guid studentId, CancellationToken cancellationToken) =>
        db.TrackChangeRequests.Where(r => r.StudentId == studentId && r.Status == RequestStatus.Pending)
            .OrderByDescending(r => r.CreatedUtc).FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<AdminTrackChangeRequestDto>> GetPendingAsync(CancellationToken cancellationToken)
    {
        var rows = await (
            from r in db.TrackChangeRequests.AsNoTracking()
            where r.Status == RequestStatus.Pending
            join s in db.Students on r.StudentId equals s.Id
            join u in db.Users on s.Id equals u.Id
            join to in db.Tracks on r.RequestedTrackId equals to.Id
            orderby r.CreatedUtc
            select new
            {
                r.Id, r.CurrentTrackId, r.Level, r.CreatedUtc,
                StudentId = s.Id, StudentName = u.FullName, StudentPhoto = s.PhotoUrl,
                ToCode = to.Code, ToName = to.Name,
            }).ToListAsync(cancellationToken);

        var currentIds = rows.Where(r => r.CurrentTrackId != null).Select(r => r.CurrentTrackId!.Value).Distinct().ToList();
        var current = await db.Tracks.AsNoTracking().Where(t => currentIds.Contains(t.Id))
            .Select(t => new { t.Id, t.Code, t.Name }).ToDictionaryAsync(t => t.Id, cancellationToken);

        return rows.Select(r => new AdminTrackChangeRequestDto(
            r.Id,
            new AdminPersonDto(r.StudentId, r.StudentName, r.StudentPhoto),
            r.CurrentTrackId is { } c && current.TryGetValue(c, out var t) ? new TrackRefDto(t.Code, t.Name) : null,
            new TrackRefDto(r.ToCode, r.ToName),
            r.Level?.ToString(),
            r.CreatedUtc)).ToList();
    }
}

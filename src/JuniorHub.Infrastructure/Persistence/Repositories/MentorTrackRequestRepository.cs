using JuniorHub.Application.Admin;
using JuniorHub.Application.Mentorship;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Mentorship;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

internal sealed class MentorTrackRequestRepository(JuniorHubDbContext db) : IMentorTrackRequestRepository
{
    public async Task<IReadOnlyList<MentorTrackRequestDto>> GetForMentorAsync(Guid mentorId, CancellationToken cancellationToken) =>
        await (
            from r in db.MentorTrackRequests.AsNoTracking()
            where r.MentorId == mentorId
            join t in db.Tracks on r.TrackId equals t.Id
            orderby r.CreatedUtc descending
            select new MentorTrackRequestDto(r.Id, t.Code, t.Name, r.Note, r.Status, r.Reason, r.CreatedUtc, r.DecidedUtc))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<AdminTrackRequestDto>> GetPendingAsync(CancellationToken cancellationToken) =>
        await (
            from r in db.MentorTrackRequests.AsNoTracking()
            where r.Status == RequestStatus.Pending
            join m in db.Mentors on r.MentorId equals m.Id
            join t in db.Tracks on r.TrackId equals t.Id
            orderby r.CreatedUtc
            select new AdminTrackRequestDto(r.Id, new AdminPersonDto(m.Id, m.FullName, m.PhotoUrl), m.Track.Code, m.Track.Name, t.Code, t.Name,
                r.Note, r.CreatedUtc))
            .ToListAsync(cancellationToken);

    public Task<MentorTrackRequest?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        db.MentorTrackRequests.SingleOrDefaultAsync(r => r.Id == id, cancellationToken);

    public Task<bool> HasPendingAsync(Guid mentorId, Guid trackId, CancellationToken cancellationToken) =>
        db.MentorTrackRequests.AnyAsync(r => r.MentorId == mentorId && r.TrackId == trackId && r.Status == RequestStatus.Pending, cancellationToken);

    public async Task<bool> TeachesAsync(Guid mentorId, Guid trackId, CancellationToken cancellationToken) =>
        await db.Mentors.AnyAsync(m => m.Id == mentorId && m.TrackId == trackId, cancellationToken)
        || await db.MentorTracks.AnyAsync(t => t.MentorId == mentorId && t.TrackId == trackId, cancellationToken);

    public async Task<(Guid Id, string Code, string Name)?> FindTrackAsync(string code, CancellationToken cancellationToken)
    {
        var track = await db.Tracks.AsNoTracking().Where(t => t.Code == code).Select(t => new { t.Id, t.Code, t.Name }).SingleOrDefaultAsync(cancellationToken);
        return track is null ? null : (track.Id, track.Code, track.Name);
    }

    public Task<string?> TrackNameAsync(Guid trackId, CancellationToken cancellationToken) =>
        db.Tracks.Where(t => t.Id == trackId).Select(t => t.Name).SingleOrDefaultAsync(cancellationToken);

    public void Add(object entity) => db.Add(entity);
}

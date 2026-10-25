using JuniorHub.Application.Platform;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Platform;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

internal sealed class AnnouncementRepository(JuniorHubDbContext db) : IAnnouncementRepository
{
    private IQueryable<AnnouncementDto> Rows(IQueryable<Announcement> query) =>
        from a in query
        join t in db.Tracks on a.TrackId equals t.Id into tracks
        from t in tracks.DefaultIfEmpty()
        orderby a.IsPinned descending, a.CreatedUtc descending
        select new AnnouncementDto(a.Id, a.Title, a.Body, a.Audience, t == null ? null : t.Code, t == null ? null : t.Name, a.IsPinned,
            a.ExpiresUtc, a.CreatedUtc, a.UpdatedUtc);

    public async Task<IReadOnlyList<AnnouncementDto>> GetAllAsync(CancellationToken cancellationToken) =>
        await Rows(db.Announcements.AsNoTracking()).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<AnnouncementDto>> GetForAsync(
        AnnouncementAudience audience, Guid userId, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var query = db.Announcements.AsNoTracking().Where(a => a.ExpiresUtc == null || a.ExpiresUtc > nowUtc);
        if (audience == AnnouncementAudience.Students)
        {
            var myTracks = db.StudentTracks.Where(t => t.StudentId == userId && t.Status == StudentTrackStatus.Active).Select(t => t.TrackId);
            query = query.Where(a => a.Audience == AnnouncementAudience.Everyone
                || (a.Audience == AnnouncementAudience.Students && (a.TrackId == null || myTracks.Contains(a.TrackId.Value))));

            // And what the student's monitors and mentor sent them (26 Oct 2026).
            var fromMentors = await db.MentorAnnouncementRecipients.AsNoTracking().Where(r => r.StudentId == userId)
                .Join(db.MentorAnnouncements, r => r.AnnouncementId, m => m.Id, (r, m) => m)
                .Select(m => new AnnouncementDto(m.Id, m.Title, m.Link == null ? m.Body : m.Body + "\n" + m.Link, AnnouncementAudience.Students, null, null, false, null,
                    m.SentUtc ?? m.CreatedUtc, m.UpdatedUtc))
                .ToListAsync(cancellationToken);
            return (await Rows(query).ToListAsync(cancellationToken)).Concat(fromMentors)
                .OrderByDescending(a => a.IsPinned).ThenByDescending(a => a.CreatedUtc).ToList();
        }
        else if (audience != AnnouncementAudience.Everyone)
        {
            query = query.Where(a => a.Audience == AnnouncementAudience.Everyone || a.Audience == audience);
        }
        return await Rows(query).ToListAsync(cancellationToken);
    }

    public Task<AnnouncementDto?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        Rows(db.Announcements.AsNoTracking().Where(a => a.Id == id)).SingleOrDefaultAsync(cancellationToken);

    public Task<Announcement?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        db.Announcements.SingleOrDefaultAsync(a => a.Id == id, cancellationToken);

    public Task<Guid?> FindTrackIdAsync(string code, CancellationToken cancellationToken) =>
        db.Tracks.Where(t => t.Code == code).Select(t => (Guid?)t.Id).SingleOrDefaultAsync(cancellationToken);

    public void Add(Announcement announcement) => db.Announcements.Add(announcement);

    public void Remove(Announcement announcement) => db.Announcements.Remove(announcement);
}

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
            a.ExpiresUtc, a.CreatedUtc, a.UpdatedUtc, a.IsDraft, a.PublishAtUtc, 0);

    public async Task<IReadOnlyList<AnnouncementDto>> GetAllAsync(CancellationToken cancellationToken)
    {
        var rows = await Rows(db.Announcements.AsNoTracking()).ToListAsync(cancellationToken);
        if (rows.Count == 0) return rows;

        // Reach: active accounts of the audience; students of one track for a track announcement.
        var byRole = await db.Users.AsNoTracking().Where(u => u.Status == UserStatus.Active)
            .GroupBy(u => u.Role).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.Count, cancellationToken);
        var trackCodes = rows.Where(r => r.TrackCode != null).Select(r => r.TrackCode!).Distinct().ToList();
        var byTrack = trackCodes.Count == 0
            ? new Dictionary<string, int>()
            : await db.StudentTracks.AsNoTracking().Where(t => t.Status == StudentTrackStatus.Active && trackCodes.Contains(t.Track.Code))
                .GroupBy(t => t.Track.Code).Select(g => new { g.Key, Count = g.Select(t => t.StudentId).Distinct().Count() })
                .ToDictionaryAsync(g => g.Key, g => g.Count, cancellationToken);
        int Role(UserRole role) => byRole.GetValueOrDefault(role);

        return rows.Select(r => r with
        {
            Reach = r.Audience switch
            {
                AnnouncementAudience.Students => r.TrackCode is { } code ? byTrack.GetValueOrDefault(code) : Role(UserRole.Student),
                AnnouncementAudience.Mentors => Role(UserRole.Mentor),
                AnnouncementAudience.Teachers => Role(UserRole.Teacher),
                _ => Role(UserRole.Student) + Role(UserRole.Mentor) + Role(UserRole.Teacher),
            },
        }).ToList();
    }

    public async Task<IReadOnlyList<AnnouncementDto>> GetForAsync(
        AnnouncementAudience audience, Guid userId, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var query = db.Announcements.AsNoTracking().Where(a =>
            !a.IsDraft && (a.PublishAtUtc == null || a.PublishAtUtc <= nowUtc) && (a.ExpiresUtc == null || a.ExpiresUtc > nowUtc));
        if (audience == AnnouncementAudience.Students)
        {
            var myTracks = db.StudentTracks.Where(t => t.StudentId == userId && t.Status == StudentTrackStatus.Active).Select(t => t.TrackId);
            query = query.Where(a => a.Audience == AnnouncementAudience.Everyone
                || (a.Audience == AnnouncementAudience.Students && (a.TrackId == null || myTracks.Contains(a.TrackId.Value))));

            // And what the student's monitors and mentor sent them (26 Oct 2026).
            var fromMentors = await db.MentorAnnouncementRecipients.AsNoTracking().Where(r => r.StudentId == userId)
                .Join(db.MentorAnnouncements, r => r.AnnouncementId, m => m.Id, (r, m) => m)
                .Select(m => new AnnouncementDto(m.Id, m.Title, m.Link == null ? m.Body : m.Body + "\n" + m.Link, AnnouncementAudience.Students, null, null, false, null,
                    m.SentUtc ?? m.CreatedUtc, m.UpdatedUtc, false, null, 0))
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

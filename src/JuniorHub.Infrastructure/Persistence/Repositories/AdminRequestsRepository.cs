using JuniorHub.Application.Admin;
using JuniorHub.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

internal sealed class AdminRequestsRepository(JuniorHubDbContext db) : IAdminRequestsRepository
{
    public async Task<IReadOnlyList<AdminMentorRequestDto>> GetMentorChangeRequestsAsync(CancellationToken cancellationToken)
    {
        var rows = await (
            from r in db.MentorChangeRequests.AsNoTracking()
            where r.Status == RequestStatus.Pending
            join s in db.Students on r.StudentId equals s.Id
            join u in db.Users on s.Id equals u.Id
            join t in db.Tracks on r.TrackId equals t.Id
            join to in db.Mentors on r.RequestedMentorId equals to.Id
            orderby r.CreatedUtc
            select new
            {
                r.Id, r.CurrentMentorId, r.CreatedUtc,
                StudentId = s.Id, StudentName = u.FullName, StudentPhoto = s.PhotoUrl,
                TrackCode = t.Code, TrackName = t.Name,
                ToId = to.Id, ToName = to.FullName, ToPhoto = to.PhotoUrl,
            }).ToListAsync(cancellationToken);

        var currentIds = rows.Where(r => r.CurrentMentorId != null).Select(r => r.CurrentMentorId!.Value).Distinct().ToList();
        var current = await db.Mentors.AsNoTracking().Where(m => currentIds.Contains(m.Id))
            .Select(m => new { m.Id, m.FullName, m.PhotoUrl }).ToDictionaryAsync(m => m.Id, cancellationToken);

        return rows.Select(r => new AdminMentorRequestDto(
            r.Id,
            new AdminPersonDto(r.StudentId, r.StudentName, r.StudentPhoto),
            r.TrackCode,
            r.TrackName,
            r.CurrentMentorId is { } c && current.TryGetValue(c, out var m) ? new AdminPersonDto(m.Id, m.FullName, m.PhotoUrl) : null,
            new AdminPersonDto(r.ToId, r.ToName, r.ToPhoto),
            r.CreatedUtc)).ToList();
    }
}

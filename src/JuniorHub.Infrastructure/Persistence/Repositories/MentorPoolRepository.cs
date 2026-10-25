using JuniorHub.Application.Mentorship;
using JuniorHub.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

internal sealed class MentorPoolRepository(JuniorHubDbContext db) : IMentorPoolRepository
{
    public async Task<IReadOnlyList<UnassignedStudentDto>> GetUnassignedAsync(Guid? trackId, int limit, CancellationToken cancellationToken) =>
        await (
            from st in db.StudentTracks.AsNoTracking()
            where st.Status == StudentTrackStatus.Active && (trackId == null || st.TrackId == trackId)
            where !db.MentorAssignments.Any(a => a.StudentId == st.StudentId && a.TrackId == st.TrackId && a.EndedUtc == null)
            join s in db.Students on st.StudentId equals s.Id
            join u in db.Users on s.Id equals u.Id
            join t in db.Tracks on st.TrackId equals t.Id
            orderby st.SelectedUtc
            select new UnassignedStudentDto(s.Id, u.FullName, s.PhotoUrl, s.Gender, t.Code, t.Name, st.Level, st.SelectedUtc))
            .Take(limit)
            .ToListAsync(cancellationToken);
}

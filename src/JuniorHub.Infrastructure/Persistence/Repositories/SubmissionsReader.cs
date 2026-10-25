using JuniorHub.Application.Interns;
using JuniorHub.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

internal sealed class SubmissionsReader(JuniorHubDbContext db) : ISubmissionsReader
{
    private static string Status(ProjectStatus project) => project switch
    {
        ProjectStatus.Completed => "Approved",
        ProjectStatus.InReview => "InReview",
        _ => "Submitted",
    };

    public async Task<IReadOnlyList<MentorSubmissionRowDto>> GetForMonitorAsync(Guid mentorId, CancellationToken cancellationToken)
    {
        var rows = await (
            from m in db.SquadMembers.AsNoTracking()
            where m.SubmittedUtc != null && m.Squad.MonitorId == mentorId
            join u in db.Users on m.StudentId equals u.Id
            orderby m.SubmittedUtc descending
            select new
            {
                m.SquadId, SquadName = m.Squad.Name, m.Squad.ProjectTitle, m.Squad.ProjectStatus, m.StudentId, u.FullName,
                m.Student.PhotoUrl, m.Role, SubmittedUtc = m.SubmittedUtc!.Value,
            }).ToListAsync(cancellationToken);
        return rows.Select(r => new MentorSubmissionRowDto(r.SquadId, r.SquadName, r.ProjectTitle, r.StudentId, r.FullName, r.PhotoUrl, r.Role,
            Status(r.ProjectStatus), r.SubmittedUtc)).ToList();
    }

    public async Task<IReadOnlyList<TrackSubmissionsDto>> GetByTrackAsync(CancellationToken cancellationToken)
    {
        var tracks = await db.Tracks.AsNoTracking().OrderBy(t => t.SortOrder).Select(t => new { t.Code, t.Name }).ToListAsync(cancellationToken);
        var members = await db.SquadMembers.AsNoTracking()
            .Select(m => new { m.Role, m.SquadId, m.LeftUtc, Submitted = m.SubmittedUtc != null, m.Squad.ProjectStatus })
            .ToListAsync(cancellationToken);

        return tracks.Select(t =>
        {
            var role = SquadRoles.ForTrack(t.Code);
            var mine = members.Where(m => m.Role == role).ToList();
            return new TrackSubmissionsDto(t.Code, t.Name,
                mine.Where(m => m.LeftUtc == null).Select(m => m.SquadId).Distinct().Count(),
                mine.Count(m => m.Submitted && m.ProjectStatus == ProjectStatus.InProgress),
                mine.Count(m => m.ProjectStatus == ProjectStatus.InReview),
                mine.Count(m => m.ProjectStatus == ProjectStatus.Completed));
        }).ToList();
    }
}

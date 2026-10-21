using JuniorHub.Application.Hub;
using JuniorHub.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

/// <summary>Read-only queries for the services hub. Nothing is tracked or changed.</summary>
internal sealed class HubReader(JuniorHubDbContext db) : IHubReader
{
    public async Task<HubSnapshot?> GetAsync(Guid studentId, CancellationToken cancellationToken)
    {
        var student = await db.Students.AsNoTracking().Include(s => s.User)
            .SingleOrDefaultAsync(s => s.Id == studentId, cancellationToken);
        if (student is null) return null;

        var doneLessonIds = await db.LessonProgress.AsNoTracking()
            .Where(p => p.StudentId == studentId && p.CompletedUtc != null)
            .Select(p => p.LessonId)
            .ToListAsync(cancellationToken);

        ActiveTrackFacts? activeTrack = null;
        List<LinkedLessonFacts> linkedLessons = [];
        if (student.ActiveTrackId is { } trackId)
        {
            var track = await db.Tracks.AsNoTracking().SingleAsync(t => t.Id == trackId, cancellationToken);
            var level = await db.StudentTracks.AsNoTracking()
                .Where(t => t.StudentId == studentId && t.TrackId == trackId && t.Status == StudentTrackStatus.Active)
                .Select(t => (TrackLevel?)t.Level)
                .SingleOrDefaultAsync(cancellationToken) ?? TrackLevel.Beginner;
            var lessons = await db.Lessons.AsNoTracking()
                .Where(l => l.Module.TrackId == trackId)
                .OrderBy(l => l.Module.SortOrder).ThenBy(l => l.SortOrder)
                .Select(l => new
                {
                    l.Id,
                    l.Title,
                    l.Level,
                    // BR-09: only a link to a school lesson of the student's grade counts.
                    Link = l.Links.Where(k => k.SchoolLesson.Grade == student.Grade)
                        .Select(k => new { k.SchoolLesson.Subject, k.SchoolLesson.Title })
                        .FirstOrDefault(),
                })
                .ToListAsync(cancellationToken);

            var trackCount = await db.StudentTracks.AsNoTracking()
                .CountAsync(t => t.StudentId == studentId && t.Status == StudentTrackStatus.Active, cancellationToken);
            activeTrack = new ActiveTrackFacts(track.Code, track.Name, level, lessons.Count(l => doneLessonIds.Contains(l.Id)), lessons.Count,
                Math.Max(1, trackCount));
            linkedLessons = lessons.Where(l => l.Link is not null)
                .Select(l => new LinkedLessonFacts(l.Id, l.Title, l.Level, l.Link!.Subject, l.Link.Title, doneLessonIds.Contains(l.Id)))
                .ToList();
        }

        var mentor = await db.MentorAssignments.AsNoTracking()
            .Where(a => a.StudentId == studentId && a.EndedUtc == null)
            // Only mentors of the tracks the student learns, not an old assignment in another track.
            .Where(a => db.StudentTracks.Any(t => t.StudentId == studentId && t.TrackId == a.TrackId && t.Status == StudentTrackStatus.Active))
            // One mentor per track: the hub shows the one of the track in focus.
            .OrderByDescending(a => a.TrackId == student.ActiveTrackId).ThenByDescending(a => a.StartedUtc)
            .Select(a => new MentorFacts(a.Mentor.Id, a.Mentor.FullName, a.Mentor.Title, a.Mentor.PhotoUrl))
            .FirstOrDefaultAsync(cancellationToken);

        var squad = await db.SquadMembers.AsNoTracking()
            .Where(m => m.StudentId == studentId && m.LeftUtc == null)
            .Select(m => new
            {
                m.Squad.Id,
                m.Squad.Name,
                Sprint = m.Squad.Sprints.Where(s => s.Status == SprintStatus.Active)
                    .Select(s => new
                    {
                        s.Name,
                        Done = s.Tasks.Count(t => t.Status == SquadTaskStatus.Done),
                        Total = s.Tasks.Count,
                    })
                    .FirstOrDefault(),
            })
            .SingleOrDefaultAsync(cancellationToken);

        // Sorted before the record is built: SQL Server cannot order by a property of a constructed record.
        var lastSimulation = await db.JobApplications.AsNoTracking()
            .Where(a => a.StudentId == studentId)
            .SelectMany(a => a.Attempts, (a, attempt) => new { a.JobPosting.Role, a.JobPosting.CompanyName, attempt.ScorePercent, attempt.Passed, attempt.CompletedUtc })
            .OrderByDescending(s => s.CompletedUtc)
            .Select(s => new SimulationFacts(s.Role, s.CompanyName, s.ScorePercent, s.Passed, s.CompletedUtc))
            .FirstOrDefaultAsync(cancellationToken);

        return new HubSnapshot(
            student,
            student.User.FullName,
            activeTrack,
            mentor,
            squad is null ? null : new SquadFacts(squad.Id, squad.Name, squad.Sprint?.Name, squad.Sprint?.Done ?? 0, squad.Sprint?.Total ?? 0),
            lastSimulation,
            linkedLessons);
    }
}

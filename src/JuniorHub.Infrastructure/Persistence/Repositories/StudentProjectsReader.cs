using JuniorHub.Application.Interns;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

/// <summary>Reads a student's squads with their sprints, tasks, monitors and the student's links (a handful of rows each).</summary>
internal sealed class StudentProjectsReader(JuniorHubDbContext db) : IStudentProjectsReader
{
    public async Task<StudentProjectsData> GetAsync(Guid studentId, CancellationToken cancellationToken)
    {
        var memberships = await db.SquadMembers.AsNoTracking()
            // A squad still waiting for members has no project yet (decision of 22 Oct 2026).
            .Where(m => m.StudentId == studentId && m.Squad.ProjectRevealedUtc != null)
            .Select(m => new ProjectMembershipRow(m.SquadId, m.Squad.Name, m.Squad.ProjectTitle, m.Squad.ProjectDescription,
                m.Squad.ProjectStatus, m.Squad.Level, m.Role, m.JoinedUtc, m.LeftUtc, m.Squad.CompletedUtc, m.Squad.MonitorId,
                db.Projects.Where(p => p.Id == m.Squad.ProjectId).Select(p => p.LogoUrl).FirstOrDefault(),
                db.Projects.Where(p => p.Id == m.Squad.ProjectId).Select(p => (int?)p.DurationWeeks).FirstOrDefault(),
                m.Squad.ProjectId))
            .ToListAsync(cancellationToken);
        if (memberships.Count == 0) return new StudentProjectsData([], [], [], [], []);

        var squadIds = memberships.Select(m => m.SquadId).Distinct().ToList();
        var monitorIds = memberships.Where(m => m.MonitorId != null).Select(m => m.MonitorId!.Value).Distinct().ToList();

        var sprints = await db.Sprints.AsNoTracking().Where(s => squadIds.Contains(s.SquadId))
            .Select(s => new ProjectSprintRow(s.Id, s.SquadId, s.Name, s.StartDate, s.EndDate, s.Status))
            .ToListAsync(cancellationToken);
        var tasks = await db.SquadTasks.AsNoTracking()
            .Join(db.Sprints.Where(s => squadIds.Contains(s.SquadId)), t => t.SprintId, s => s.Id,
                (t, s) => new ProjectTaskRow(t.Id, s.SquadId, t.SprintId, t.Title, t.Status, t.StoryPoints, t.AssigneeStudentId))
            .ToListAsync(cancellationToken);
        var monitors = await db.Mentors.AsNoTracking().Where(x => monitorIds.Contains(x.Id))
            .Select(x => new ProjectMonitorRow(x.Id, x.FullName, x.Title, x.Track.Code, x.PhotoUrl, x.Skills))
            .ToListAsync(cancellationToken);
        var links = await db.SquadWorkLinks.AsNoTracking()
            .Where(l => l.StudentId == studentId && squadIds.Contains(l.SquadId))
            .OrderBy(l => l.Kind).ThenBy(l => l.UpdatedUtc)
            .Select(l => new ProjectLinkRow(l.SquadId, l.Kind, l.Url))
            .ToListAsync(cancellationToken);

        // The links the admin prepared with each catalog project (27 Oct 2026).
        var projectIds = memberships.Where(m => m.ProjectId != null).Select(m => m.ProjectId!.Value).Distinct().ToList();
        var projectLinks = (await db.ProjectLinks.AsNoTracking().Where(l => projectIds.Contains(l.ProjectId)).ToListAsync(cancellationToken))
            .GroupBy(l => l.ProjectId)
            .SelectMany(g => ProjectLinkDto.From(g).Select(link => new CatalogLinkRow(g.Key, link)))
            .ToList();

        return new StudentProjectsData(memberships, sprints, tasks, monitors, links, projectLinks);
    }
}

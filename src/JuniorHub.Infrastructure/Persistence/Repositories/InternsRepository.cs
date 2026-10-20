using JuniorHub.Application.Interns;
using JuniorHub.Domain.Activity;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;
using JuniorHub.Domain.Learning;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

internal sealed class InternsRepository(JuniorHubDbContext db) : IInternsRepository
{
    public async Task<IReadOnlyList<SquadWorkLink>> GetWorkLinksAsync(Guid squadId, CancellationToken cancellationToken) =>
        await db.SquadWorkLinks.Where(l => l.SquadId == squadId).ToListAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, int>> GetTotalXpAsync(IReadOnlyList<Guid> studentIds, CancellationToken cancellationToken) =>
        await db.Students.AsNoTracking().Where(s => studentIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.TotalXp, cancellationToken);

    public async Task<IReadOnlyList<OpenSquadInfo>> GetOpenSquadsAsync(Guid schoolId, TrackLevel level, CancellationToken cancellationToken)
    {
        var squads = await db.Squads.AsNoTracking()
            .Where(s => s.SchoolId == schoolId && s.Level == level && s.Sprints.Any(p => p.Status == SprintStatus.Active))
            .Select(s => new { s.Id, Roles = s.Members.Select(m => m.Role).ToList() })
            .ToListAsync(cancellationToken);
        return squads.Select(s => new OpenSquadInfo(s.Id, s.Roles)).ToList();
    }

    public async Task<IReadOnlyList<string>> GetSquadNamesAsync(Guid schoolId, CancellationToken cancellationToken) =>
        await db.Squads.AsNoTracking().Where(s => s.SchoolId == schoolId).Select(s => s.Name).ToListAsync(cancellationToken);

    public async Task<Guid?> GetAnySchoolIdAsync(CancellationToken cancellationToken) =>
        await db.Schools.AsNoTracking().OrderBy(s => s.Name).Select(s => (Guid?)s.Id).FirstOrDefaultAsync(cancellationToken);

    public void Add(Squad squad) => db.Squads.Add(squad);
    public void Add(Sprint sprint) => db.Sprints.Add(sprint);
    public void Add(SquadMember member) => db.SquadMembers.Add(member);
    public void Add(SquadTask task) => db.SquadTasks.Add(task);
    public void Add(SquadWorkLink link) => db.SquadWorkLinks.Add(link);

    public void Remove(SquadWorkLink link) => db.SquadWorkLinks.Remove(link);

    public async Task<SquadInfo?> GetSquadAsync(Guid studentId, CancellationToken cancellationToken)
    {
        var squad = await db.SquadMembers.AsNoTracking()
            .Where(m => m.StudentId == studentId)
            .Select(m => new { m.Squad.Id, m.Squad.SchoolId, m.Squad.Name, m.Squad.ProjectTitle, m.Squad.ProjectDescription, m.Squad.MonitorId })
            .SingleOrDefaultAsync(cancellationToken);
        if (squad is null) return null;

        var members = await db.SquadMembers.AsNoTracking()
            .Where(m => m.SquadId == squad.Id)
            .OrderBy(m => m.JoinedUtc).ThenBy(m => m.Student.User.FullName)
            .Select(m => new SquadMemberInfo(m.StudentId, m.Student.User.FullName, m.Student.PhotoUrl, m.Role))
            .ToListAsync(cancellationToken);

        var monitor = squad.MonitorId is { } monitorId
            ? await db.Mentors.AsNoTracking().Where(x => x.Id == monitorId)
                .Select(x => new SquadMonitorInfo(x.Id, x.FullName, x.Title, x.Track.Code, x.PhotoUrl))
                .SingleOrDefaultAsync(cancellationToken)
            : null;

        return new SquadInfo(squad.Id, squad.SchoolId, squad.Name, squad.ProjectTitle, squad.ProjectDescription, members, monitor);
    }

    public async Task<SprintInfo?> GetActiveSprintAsync(Guid squadId, CancellationToken cancellationToken)
    {
        var sprint = await db.Sprints.AsNoTracking()
            .Where(s => s.SquadId == squadId && s.Status == SprintStatus.Active)
            .Select(s => new { s.Id, s.Name, s.StartDate, s.EndDate })
            .SingleOrDefaultAsync(cancellationToken);
        if (sprint is null) return null;

        var tasks = await db.SquadTasks.AsNoTracking()
            .Where(t => t.SprintId == sprint.Id)
            .OrderBy(t => t.SortOrder)
            .Select(t => new SprintTaskInfo(t.Id, t.Title, t.Status, t.StoryPoints, t.AssigneeStudentId))
            .ToListAsync(cancellationToken);

        return new SprintInfo(sprint.Id, sprint.Name, sprint.StartDate, sprint.EndDate, tasks);
    }

    public Task<SquadTask?> GetActiveTaskAsync(Guid taskId, Guid squadId, CancellationToken cancellationToken) =>
        db.SquadTasks
            .Where(t => t.Id == taskId && db.Sprints.Any(s => s.Id == t.SprintId && s.SquadId == squadId && s.Status == SprintStatus.Active))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<(int Done, int Total)> CountTasksAsync(Guid sprintId, CancellationToken cancellationToken)
    {
        var counts = await db.SquadTasks.AsNoTracking()
            .Where(t => t.SprintId == sprintId)
            .GroupBy(t => t.SprintId)
            .Select(g => new { Done = g.Count(t => t.Status == SquadTaskStatus.Done), Total = g.Count() })
            .SingleOrDefaultAsync(cancellationToken);
        return counts is null ? (0, 0) : (counts.Done, counts.Total);
    }

    public async Task<IReadOnlyList<SquadStanding>> GetStandingsAsync(Guid schoolId, CancellationToken cancellationToken)
    {
        var squads = await db.Squads.AsNoTracking()
            .Where(s => s.SchoolId == schoolId)
            .Select(s => new
            {
                s.Id,
                s.Name,
                Sprint = s.Sprints.Where(p => p.Status == SprintStatus.Active)
                    .Select(p => new
                    {
                        Done = p.Tasks.Count(t => t.Status == SquadTaskStatus.Done),
                        Total = p.Tasks.Count,
                        TaskIds = p.Tasks.Select(t => t.Id).ToList(),
                    })
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        // XP the squad earned this sprint: the TaskDone awards for its sprint's tasks.
        var taskIds = squads.SelectMany(s => s.Sprint?.TaskIds ?? []).ToList();
        var xpByTask = await db.XpTransactions.AsNoTracking()
            .Where(x => x.Reason == XpReason.TaskDone && taskIds.Contains(x.SourceId))
            .GroupBy(x => x.SourceId)
            .Select(g => new { TaskId = g.Key, Points = g.Sum(x => x.Points) })
            .ToDictionaryAsync(x => x.TaskId, x => x.Points, cancellationToken);

        return squads
            .Select(s => new SquadStanding(s.Id, s.Name, s.Sprint?.Done ?? 0, s.Sprint?.Total ?? 0,
                s.Sprint?.TaskIds.Sum(id => xpByTask.GetValueOrDefault(id)) ?? 0))
            .ToList();
    }

    public Task<bool> HasXpAsync(Guid studentId, XpReason reason, Guid sourceId, CancellationToken cancellationToken) =>
        db.XpTransactions.AnyAsync(x => x.StudentId == studentId && x.Reason == reason && x.SourceId == sourceId, cancellationToken);

    public void AddXp(XpTransaction transaction) => db.XpTransactions.Add(transaction);

    public void AddActivity(ActivityEvent activity) => db.ActivityEvents.Add(activity);
}

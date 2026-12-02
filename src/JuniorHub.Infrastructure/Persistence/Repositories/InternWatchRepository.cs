using JuniorHub.Application.Interns;
using JuniorHub.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

internal sealed class InternWatchRepository(JuniorHubDbContext db) : IInternWatchRepository
{
    public async Task<IReadOnlyList<WatchedSquad>> LoadAsync(DateOnly today, CancellationToken cancellationToken)
    {
        var squads = await db.Squads
            .Where(s => s.ProjectStatus == ProjectStatus.InProgress && s.ProjectRevealedUtc != null)
            .ToListAsync(cancellationToken);
        if (squads.Count == 0) return [];
        var ids = squads.Select(s => s.Id).ToList();

        var sprints = await db.Sprints.Where(s => ids.Contains(s.SquadId)).ToListAsync(cancellationToken);
        var sprintIds = sprints.Select(s => s.Id).ToList();
        var tasks = await db.SquadTasks.Where(t => sprintIds.Contains(t.SprintId)).ToListAsync(cancellationToken);
        var members = await db.SquadMembers.Where(m => ids.Contains(m.SquadId) && m.LeftUtc == null).ToListAsync(cancellationToken);
        var studentIds = members.Select(m => m.StudentId).Distinct().ToList();
        var names = await db.Users.AsNoTracking().Where(u => studentIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);
        var work = await db.ProjectActivities.AsNoTracking()
            .Where(a => ids.Contains(a.SquadId) && a.StudentId != null)
            .GroupBy(a => new { a.SquadId, a.StudentId })
            .Select(g => new { g.Key.SquadId, g.Key.StudentId, Last = g.Max(a => a.CreatedUtc) })
            .ToListAsync(cancellationToken);
        var onLeave = (await db.LeaveRequests.AsNoTracking()
            .Where(l => studentIds.Contains(l.StudentId) && l.Status == LeaveStatus.Approved && l.StartDate <= today && l.EndDate >= today)
            .Select(l => l.StudentId)
            .ToListAsync(cancellationToken)).ToHashSet();

        var sprintSquad = sprints.ToDictionary(s => s.Id, s => s.SquadId);
        return squads.Select(squad =>
        {
            var squadTasks = tasks.Where(t => sprintSquad[t.SprintId] == squad.Id).ToList();
            var active = sprints.Where(s => s.SquadId == squad.Id && s.Status == SprintStatus.Active).OrderBy(s => s.StartDate).LastOrDefault();
            var watched = members.Where(m => m.SquadId == squad.Id).Select(m =>
            {
                var times = new List<DateTime> { m.JoinedUtc };
                if (m.SubmittedUtc is { } submitted) times.Add(submitted);
                times.AddRange(squadTasks.Where(t => t.AssigneeStudentId == m.StudentId).Select(t => t.UpdatedUtc));
                times.AddRange(work.Where(w => w.SquadId == squad.Id && w.StudentId == m.StudentId).Select(w => w.Last));
                return new WatchedMember(m, names.GetValueOrDefault(m.StudentId, ""), times.Max(), onLeave.Contains(m.StudentId));
            }).ToList();
            return new WatchedSquad(squad, active, squadTasks, watched);
        }).ToList();
    }
}

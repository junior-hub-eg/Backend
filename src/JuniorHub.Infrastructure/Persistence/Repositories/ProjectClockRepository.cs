using JuniorHub.Application.Interns;
using JuniorHub.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

/// <summary>
/// The project clock (phase F). Commits, pull requests, Figma versions and their XP go to the sprint they happened in: the
/// last sprint that had started by then (or the first, for anything earlier). Project reviews and the monitor's scores come
/// at submission, so they sit on the last sprint.
/// </summary>
internal sealed class ProjectClockRepository(JuniorHubDbContext db) : IProjectClockRepository
{
    private static int Percent(int done, int total) => total == 0 ? 0 : (int)Math.Round(100.0 * done / total);

    public Task<ClockSquad?> GetSquadAsync(Guid squadId, CancellationToken cancellationToken) =>
        db.Squads.AsNoTracking().Where(s => s.Id == squadId).Select(s => new ClockSquad(s.Id, s.MonitorId)).SingleOrDefaultAsync(cancellationToken);

    public Task<bool> WasMemberAsync(Guid squadId, Guid studentId, CancellationToken cancellationToken) =>
        db.SquadMembers.AsNoTracking().AnyAsync(m => m.SquadId == squadId && m.StudentId == studentId, cancellationToken);

    public async Task<ProjectClockDto?> GetClockAsync(Guid squadId, CancellationToken cancellationToken)
    {
        var squad = await db.Squads.AsNoTracking().Where(s => s.Id == squadId)
            .Select(s => new { s.Id, s.Name, s.ProjectTitle, s.ProjectStatus, s.CompletedUtc })
            .SingleOrDefaultAsync(cancellationToken);
        if (squad is null) return null;

        var sprints = await db.Sprints.AsNoTracking().Where(p => p.SquadId == squadId)
            .OrderBy(p => p.StartDate).ThenBy(p => p.EndDate)
            .Select(p => new { p.Id, p.Name, p.StartDate, p.EndDate, p.Status })
            .ToListAsync(cancellationToken);
        var ids = sprints.Select(p => p.Id).ToList();
        var tasks = await db.SquadTasks.AsNoTracking().Where(t => ids.Contains(t.SprintId))
            .Select(t => new { t.SprintId, Done = t.Status == SquadTaskStatus.Done, t.StoryPoints })
            .ToListAsync(cancellationToken);

        var rows = sprints.Select(p =>
        {
            var mine = tasks.Where(t => t.SprintId == p.Id).ToList();
            var done = mine.Count(t => t.Done);
            return new ClockSprintDto(p.Id, p.Name, p.StartDate, p.EndDate, p.Status.ToString(), Percent(done, mine.Count), done, mine.Count,
                mine.Where(t => t.Done).Sum(t => t.StoryPoints), mine.Sum(t => t.StoryPoints));
        }).ToList();

        return new ProjectClockDto(squad.Id, squad.Name, squad.ProjectTitle, squad.ProjectStatus.ToString(), squad.CompletedUtc,
            Percent(tasks.Count(t => t.Done), tasks.Count), rows);
    }

    public async Task<SprintReportDto?> GetSprintAsync(Guid squadId, Guid sprintId, ClockViewer viewer, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var squad = await db.Squads.AsNoTracking().Where(s => s.Id == squadId).Select(s => new { s.Id, s.Name }).SingleOrDefaultAsync(cancellationToken);
        if (squad is null) return null;
        var sprints = await db.Sprints.AsNoTracking().Where(p => p.SquadId == squadId)
            .OrderBy(p => p.StartDate).ThenBy(p => p.EndDate)
            .Select(p => new { p.Id, p.Name, p.StartDate, p.EndDate, p.Status })
            .ToListAsync(cancellationToken);
        var index = sprints.FindIndex(p => p.Id == sprintId);
        if (index < 0) return null;
        var sprint = sprints[index];
        var isFirst = index == 0;
        var isLast = index == sprints.Count - 1;

        // The sprint's window: from its start (or forever before, for the first) until the next sprint starts (or forever after, for the last).
        DateTime? from = isFirst ? null : sprint.StartDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        DateTime? until = isLast ? null : sprints[index + 1].StartDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);

        var completedUtc = await db.Squads.AsNoTracking().Where(s => s.Id == squadId).Select(s => s.CompletedUtc).SingleOrDefaultAsync(cancellationToken);
        var people = await (
            from m in db.SquadMembers.AsNoTracking()
            where m.SquadId == squadId
            join st in db.Students on m.StudentId equals st.Id
            join u in db.Users on st.Id equals u.Id
            select new { m.StudentId, u.FullName, st.PhotoUrl, m.Role, m.JoinedUtc, m.LeftUtc })
            .ToListAsync(cancellationToken);

        var tasks = await db.SquadTasks.AsNoTracking().Where(t => t.SprintId == sprintId)
            .OrderBy(t => t.SortOrder)
            .Select(t => new
            {
                t.Id, t.Title, t.Status, t.StoryPoints, t.DueUtc, t.CompletedUtc, t.ExtensionUsed, t.ReturnCount, t.EvidenceUrl,
                t.AssigneeStudentId,
            })
            .ToListAsync(cancellationToken);
        var taskIds = tasks.Select(t => t.Id).ToList();

        var activityQuery = db.ProjectActivities.AsNoTracking().Where(a => a.SquadId == squadId && a.StudentId != null);
        if (from is { } start) activityQuery = activityQuery.Where(a => a.OccurredUtc >= start);
        if (until is { } end) activityQuery = activityQuery.Where(a => a.OccurredUtc < end);
        var activity = await activityQuery.Select(a => new { StudentId = a.StudentId!.Value, a.Kind, a.XpAwarded }).ToListAsync(cancellationToken);

        var xp = await db.XpTransactions.AsNoTracking()
            .Where(x => (x.Reason == XpReason.TaskDone && taskIds.Contains(x.SourceId)) || (isLast && x.Reason == XpReason.ProjectCompleted && x.SourceId == squadId))
            .Select(x => new { x.StudentId, x.Points })
            .ToListAsync(cancellationToken);

        var reviews = isLast
            ? await db.SquadReviews.AsNoTracking().Where(r => r.SquadId == squadId).OrderBy(r => r.Round).ThenBy(r => r.CreatedUtc)
                .Select(r => new SprintReviewDto(r.Round, r.Decision.ToString(), r.Feedback, r.CreatedUtc, r.AverageScore))
                .ToListAsync(cancellationToken)
            : [];

        // The monitor's latest submitted review of each student; on the last sprint only.
        var scores = new Dictionary<Guid, double>();
        if (isLast)
        {
            var sheets = await db.StudentReviews.AsNoTracking()
                .Where(r => r.SquadId == squadId && r.SubmittedUtc != null && (viewer.IsStaff || (r.StudentId == viewer.StudentId && r.ShareWithStudent)))
                .Select(r => new { r.StudentId, r.Round, r.QualityOfWork, r.DeliveredOnTime, r.Teamwork, r.Communication, r.RoleSkills })
                .ToListAsync(cancellationToken);
            foreach (var sheet in sheets.GroupBy(r => r.StudentId).Select(g => g.OrderByDescending(r => r.Round).First()))
            {
                int?[] values = [sheet.QualityOfWork, sheet.DeliveredOnTime, sheet.Teamwork, sheet.Communication, sheet.RoleSkills];
                var given = values.Where(v => v.HasValue).Select(v => v!.Value).ToList();
                if (given.Count > 0) scores[sheet.StudentId] = Math.Round(given.Average(), 1);
            }
        }

        var delays = await db.SquadDelays.AsNoTracking().CountAsync(d => d.SquadId == squadId && d.SprintId == sprintId, cancellationToken);

        bool IsLate(SquadTaskStatus status, DateTime? due) => status != SquadTaskStatus.Done && due is { } d && d < nowUtc;

        // 3 Dec 2026: each student once, in their latest role. A current member is listed (on a finished project everyone
        // "left" when it was approved); someone who left is listed only in a sprint that ended while they were in the
        // squad, or one they finished a task, pushed work or earned XP in.
        bool Stays(DateTime? left) => left is null || (completedUtc is { } done && left >= done);
        var members = people.GroupBy(p => p.StudentId)
            .Select(g => g.OrderByDescending(p => p.JoinedUtc).First())
            .Where(p =>
                (Stays(p.LeftUtc) && (until is null || p.JoinedUtc < until))
                || (until is { } end && p.JoinedUtc < end && p.LeftUtc >= end)
                || tasks.Any(t => t.AssigneeStudentId == p.StudentId && t.Status == SquadTaskStatus.Done)
                || activity.Any(a => a.StudentId == p.StudentId)
                || xp.Any(x => x.StudentId == p.StudentId))
            .OrderBy(p => people.Where(q => q.StudentId == p.StudentId).Min(q => q.JoinedUtc))
            .ToList();

        var rows = members.Select(p =>
        {
            var own = tasks.Where(t => t.AssigneeStudentId == p.StudentId).ToList();
            var acts = activity.Where(a => a.StudentId == p.StudentId).ToList();
            return new MemberSprintDto(
                p.StudentId, p.FullName, p.PhotoUrl, p.Role.ToString(),
                own.Count(t => t.Status == SquadTaskStatus.Done), own.Count,
                own.Where(t => t.Status == SquadTaskStatus.Done).Sum(t => t.StoryPoints),
                own.Count(t => IsLate(t.Status, t.DueUtc)), own.Count(t => t.ExtensionUsed), own.Sum(t => t.ReturnCount),
                acts.Count(a => a.Kind == WorkActivityKind.Commit), acts.Count(a => a.Kind == WorkActivityKind.PullRequestMerged),
                acts.Count(a => a.Kind == WorkActivityKind.FigmaVersion),
                xp.Where(x => x.StudentId == p.StudentId).Sum(x => x.Points) + acts.Sum(a => a.XpAwarded),
                scores.TryGetValue(p.StudentId, out var score) ? score : null,
                own.Select(t => new SprintTaskDto(t.Id, t.Title, t.Status.ToString(), t.StoryPoints,
                    t.DueUtc is { } due ? DateOnly.FromDateTime(due) : null, t.CompletedUtc, IsLate(t.Status, t.DueUtc), t.ExtensionUsed,
                    t.ReturnCount, t.EvidenceUrl)).ToList());
        }).ToList();

        var done = tasks.Count(t => t.Status == SquadTaskStatus.Done);
        return new SprintReportDto(squad.Id, squad.Name, sprint.Id, sprint.Name, sprint.StartDate, sprint.EndDate, sprint.Status.ToString(),
            Percent(done, tasks.Count), done, tasks.Count, tasks.Where(t => t.Status == SquadTaskStatus.Done).Sum(t => t.StoryPoints),
            tasks.Sum(t => t.StoryPoints), delays, rows, reviews);
    }

    public async Task<IReadOnlyList<MyProjectDto>> GetStudentProjectsAsync(Guid studentId, CancellationToken cancellationToken)
    {
        var rows = await (
            from m in db.SquadMembers.AsNoTracking()
            where m.StudentId == studentId
            join s in db.Squads on m.SquadId equals s.Id
            orderby m.JoinedUtc descending
            select new { s.Id, s.Name, s.ProjectTitle, s.Level, s.ProjectStatus, m.JoinedUtc, s.CompletedUtc })
            .ToListAsync(cancellationToken);
        return rows.DistinctBy(r => r.Id)
            .Select(r => new MyProjectDto(r.Id, r.Name, r.ProjectTitle, r.Level.ToString(), r.ProjectStatus.ToString(), false, r.JoinedUtc, r.CompletedUtc))
            .ToList();
    }
}

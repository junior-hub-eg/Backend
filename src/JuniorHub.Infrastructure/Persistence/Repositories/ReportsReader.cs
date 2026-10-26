using JuniorHub.Application.Reports;
using JuniorHub.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

/// <summary>The events behind the report trends; each query reads only the dates (and who) of one kind of event.</summary>
internal sealed class ReportsReader(JuniorHubDbContext db) : IReportsReader
{
    public async Task<Guid?> FindTrackIdAsync(string code, CancellationToken cancellationToken)
    {
        var upper = code.ToUpperInvariant();
        return await db.Tracks.AsNoTracking().Where(t => t.Code.ToUpper() == upper).Select(t => (Guid?)t.Id).FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<MetricEvent>> GetAdminEventsAsync(DateTime fromUtc, DateTime toUtc, Guid? trackId, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var ct = cancellationToken;
        var events = new List<MetricEvent>();
        var inTrack = db.StudentTracks.Where(t => t.TrackId == trackId && t.Status == StudentTrackStatus.Active).Select(t => t.StudentId);
        var all = trackId is null;

        var active = await db.ActivityEvents.AsNoTracking()
            .Where(e => e.CreatedUtc >= fromUtc && e.CreatedUtc < toUtc && (all || inTrack.Contains(e.StudentId)))
            .Select(e => new { e.CreatedUtc, e.StudentId }).ToListAsync(ct);
        events.AddRange(active.Select(e => new MetricEvent("activeStudents", e.CreatedUtc, e.StudentId)));

        var joined = await (from s in db.Students.AsNoTracking()
                            join u in db.Users on s.Id equals u.Id
                            where u.CreatedUtc >= fromUtc && u.CreatedUtc < toUtc && (all || inTrack.Contains(s.Id))
                            select new { u.CreatedUtc, s.Id }).ToListAsync(ct);
        events.AddRange(joined.Select(e => new MetricEvent("newStudents", e.CreatedUtc, e.Id)));

        var lessons = await db.LessonProgress.AsNoTracking()
            .Where(p => p.CompletedUtc != null && p.CompletedUtc >= fromUtc && p.CompletedUtc < toUtc && (all || p.Lesson.Module.TrackId == trackId))
            .Select(p => new { p.CompletedUtc, p.StudentId }).ToListAsync(ct);
        events.AddRange(lessons.Select(e => new MetricEvent("lessonsPassed", e.CompletedUtc!.Value, e.StudentId)));

        var tasks = await db.SquadTasks.AsNoTracking()
            .Where(t => t.Status == SquadTaskStatus.Done && t.CompletedUtc != null && t.CompletedUtc >= fromUtc && t.CompletedUtc < toUtc
                && (all || (t.AssigneeStudentId != null && inTrack.Contains(t.AssigneeStudentId.Value))))
            .Select(t => new { t.CompletedUtc, t.AssigneeStudentId }).ToListAsync(ct);
        events.AddRange(tasks.Select(e => new MetricEvent("tasksDone", e.CompletedUtc!.Value, e.AssigneeStudentId)));

        // Submissions: school assignments handed in and squad projects submitted.
        var assignments = await db.AssignmentSubmissions.AsNoTracking()
            .Where(s => s.SubmittedUtc >= fromUtc && s.SubmittedUtc < toUtc && (all || inTrack.Contains(s.StudentId)))
            .Select(s => new { s.SubmittedUtc, s.StudentId }).ToListAsync(ct);
        events.AddRange(assignments.Select(e => new MetricEvent("submissions", e.SubmittedUtc, e.StudentId)));
        var projects = await db.SquadMembers.AsNoTracking()
            .Where(m => m.SubmittedUtc != null && m.SubmittedUtc >= fromUtc && m.SubmittedUtc < toUtc && (all || inTrack.Contains(m.StudentId)))
            .Select(m => new { m.SubmittedUtc, m.StudentId }).ToListAsync(ct);
        events.AddRange(projects.Select(e => new MetricEvent("submissions", e.SubmittedUtc!.Value, e.StudentId)));

        var sessions = await db.MentorSessions.AsNoTracking()
            .Where(s => s.CancelledUtc == null && !s.IsNoShow && s.StartsUtc <= nowUtc && s.StartsUtc >= fromUtc && s.StartsUtc < toUtc
                && (all || inTrack.Contains(s.StudentId)))
            .Select(s => new { s.StartsUtc, s.StudentId }).ToListAsync(ct);
        events.AddRange(sessions.Select(e => new MetricEvent("sessionsCompleted", e.StartsUtc, e.StudentId)));

        var xp = await db.XpTransactions.AsNoTracking()
            .Where(x => x.CreatedUtc >= fromUtc && x.CreatedUtc < toUtc && (all || inTrack.Contains(x.StudentId)))
            .Select(x => new { x.CreatedUtc, x.StudentId, x.Points }).ToListAsync(ct);
        events.AddRange(xp.Select(e => new MetricEvent("xpAwarded", e.CreatedUtc, e.StudentId, e.Points)));

        return events;
    }

    public async Task<(bool Exists, Guid? MonitorId)> GetSquadMonitorAsync(Guid squadId, CancellationToken cancellationToken)
    {
        var squad = await db.Squads.AsNoTracking().Where(s => s.Id == squadId).Select(s => new { s.MonitorId }).FirstOrDefaultAsync(cancellationToken);
        return (squad is not null, squad?.MonitorId);
    }

    public async Task<IReadOnlyList<Guid>> GetMonitoredSquadIdsAsync(Guid mentorId, CancellationToken cancellationToken) =>
        await db.Squads.AsNoTracking().Where(s => s.MonitorId == mentorId).Select(s => s.Id).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<MetricEvent>> GetMentorEventsAsync(
        Guid mentorId, IReadOnlyCollection<Guid> squadIds, bool allSessions, DateTime fromUtc, DateTime toUtc, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var ct = cancellationToken;
        var ids = squadIds.ToList();
        var events = new List<MetricEvent>();
        var members = db.SquadMembers.Where(m => ids.Contains(m.SquadId) && m.LeftUtc == null).Select(m => m.StudentId);

        var tasks = await (from t in db.SquadTasks.AsNoTracking()
                           join sp in db.Sprints on t.SprintId equals sp.Id
                           where ids.Contains(sp.SquadId) && t.Status == SquadTaskStatus.Done && t.CompletedUtc != null
                               && t.CompletedUtc >= fromUtc && t.CompletedUtc < toUtc
                           select new { t.CompletedUtc, t.AssigneeStudentId, t.StoryPoints }).ToListAsync(ct);
        events.AddRange(tasks.Select(t => new MetricEvent("tasksDone", t.CompletedUtc!.Value, t.AssigneeStudentId)));
        events.AddRange(tasks.Select(t => new MetricEvent("storyPoints", t.CompletedUtc!.Value, t.AssigneeStudentId, t.StoryPoints)));

        var active = await db.ActivityEvents.AsNoTracking()
            .Where(e => e.CreatedUtc >= fromUtc && e.CreatedUtc < toUtc && members.Contains(e.StudentId))
            .Select(e => new { e.CreatedUtc, e.StudentId }).ToListAsync(ct);
        events.AddRange(active.Select(e => new MetricEvent("activeMembers", e.CreatedUtc, e.StudentId)));

        var reviews = await db.StudentReviews.AsNoTracking()
            .Where(r => r.MentorId == mentorId && ids.Contains(r.SquadId) && r.SubmittedUtc != null && r.SubmittedUtc >= fromUtc && r.SubmittedUtc < toUtc)
            .Select(r => new { r.SubmittedUtc, r.StudentId }).ToListAsync(ct);
        events.AddRange(reviews.Select(r => new MetricEvent("reviews", r.SubmittedUtc!.Value, r.StudentId)));

        var sessions = await db.MentorSessions.AsNoTracking()
            .Where(s => s.MentorId == mentorId && s.CancelledUtc == null && !s.IsNoShow && s.StartsUtc <= nowUtc && s.StartsUtc >= fromUtc && s.StartsUtc < toUtc
                && (allSessions || members.Contains(s.StudentId)))
            .Select(s => new { s.StartsUtc, s.StudentId }).ToListAsync(ct);
        events.AddRange(sessions.Select(s => new MetricEvent("sessionsCompleted", s.StartsUtc, s.StudentId)));

        // The squads' conversations of the one chat (27 Oct 2026).
        var squadConversations = db.Conversations.Where(c => c.SquadId != null && ids.Contains(c.SquadId.Value)).Select(c => c.Id);
        var chat = await db.ChatMessages.AsNoTracking()
            .Where(m => squadConversations.Contains(m.ConversationId) && m.CreatedUtc >= fromUtc && m.CreatedUtc < toUtc)
            .Select(m => new { m.CreatedUtc, m.SenderId }).ToListAsync(ct);
        events.AddRange(chat.Select(m => new MetricEvent("chatMessages", m.CreatedUtc, m.SenderId)));

        return events;
    }

    public async Task<IReadOnlyList<MetricEvent>> GetLearningEventsAsync(
        IReadOnlyCollection<Guid> studentIds, DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken)
    {
        var ids = studentIds.ToList();
        if (ids.Count == 0) return [];
        var active = await db.ActivityEvents.AsNoTracking()
            .Where(e => e.CreatedUtc >= fromUtc && e.CreatedUtc < toUtc && ids.Contains(e.StudentId))
            .Select(e => new { e.CreatedUtc, e.StudentId }).ToListAsync(cancellationToken);
        var lessons = await db.LessonProgress.AsNoTracking()
            .Where(p => p.CompletedUtc != null && p.CompletedUtc >= fromUtc && p.CompletedUtc < toUtc && ids.Contains(p.StudentId))
            .Select(p => new { p.CompletedUtc, p.StudentId }).ToListAsync(cancellationToken);
        return active.Select(e => new MetricEvent("activeStudents", e.CreatedUtc, e.StudentId))
            .Concat(lessons.Select(e => new MetricEvent("lessonsPassed", e.CompletedUtc!.Value, e.StudentId)))
            .ToList();
    }

    public async Task<IReadOnlyList<MonitorMemberRow>> GetMonitorMembersAsync(
        IReadOnlyCollection<Guid> squadIds, DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken)
    {
        var ct = cancellationToken;
        var ids = squadIds.ToList();
        var members = await (from m in db.SquadMembers.AsNoTracking()
                             join sq in db.Squads on m.SquadId equals sq.Id
                             join st in db.Students on m.StudentId equals st.Id
                             join u in db.Users on st.Id equals u.Id
                             where ids.Contains(m.SquadId) && m.LeftUtc == null
                             select new { m.SquadId, SquadName = sq.Name, m.StudentId, u.FullName, m.Role, st.TotalXp, st.LastActiveDate })
            .ToListAsync(ct);

        var done = await (from t in db.SquadTasks.AsNoTracking()
                          join sp in db.Sprints on t.SprintId equals sp.Id
                          where ids.Contains(sp.SquadId) && t.Status == SquadTaskStatus.Done && t.AssigneeStudentId != null
                              && t.CompletedUtc != null && t.CompletedUtc >= fromUtc && t.CompletedUtc < toUtc
                          select new { sp.SquadId, Student = t.AssigneeStudentId!.Value, t.StoryPoints }).ToListAsync(ct);

        var reviews = await db.StudentReviews.AsNoTracking()
            .Where(r => ids.Contains(r.SquadId) && r.SubmittedUtc != null)
            .Select(r => new { r.SquadId, r.StudentId, r.QualityOfWork, r.DeliveredOnTime, r.Teamwork, r.Communication, r.RoleSkills })
            .ToListAsync(ct);

        return members.Select(m =>
            {
                var mine = done.Where(d => d.SquadId == m.SquadId && d.Student == m.StudentId).ToList();
                var scores = reviews.Where(r => r.SquadId == m.SquadId && r.StudentId == m.StudentId)
                    .Select(r => new[] { r.QualityOfWork, r.DeliveredOnTime, r.Teamwork, r.Communication, r.RoleSkills }.Where(x => x is not null).ToList())
                    .ToList();
                var overall = scores.Where(s => s.Count > 0).Select(s => (decimal)s.Average(x => x!.Value)).ToList();
                return new MonitorMemberRow(m.StudentId, m.FullName, m.SquadName, m.Role.ToString(), mine.Count, mine.Sum(d => d.StoryPoints), m.TotalXp,
                    m.LastActiveDate, overall.Count == 0 ? null : Math.Round(overall.Average(), 1), scores.Count);
            })
            .OrderBy(r => r.SquadName).ThenBy(r => r.FullName).ToList();
    }

    public async Task<IReadOnlyList<MonitorSprintRow>> GetMonitorSprintsAsync(
        IReadOnlyCollection<Guid> squadIds, DateOnly fromDay, DateOnly toDay, CancellationToken cancellationToken)
    {
        var ids = squadIds.ToList();
        var sprints = await (from sp in db.Sprints.AsNoTracking()
                             join sq in db.Squads on sp.SquadId equals sq.Id
                             where ids.Contains(sp.SquadId) && sp.EndDate >= fromDay && sp.StartDate <= toDay
                             select new
                             {
                                 SquadName = sq.Name, sp.Name, sp.StartDate, sp.EndDate, sp.Status,
                                 Tasks = sp.Tasks.Select(t => new { t.Status, t.StoryPoints }).ToList(),
                             }).ToListAsync(cancellationToken);
        return sprints
            .Select(s => new MonitorSprintRow(s.SquadName, s.Name, s.StartDate, s.EndDate, s.Status.ToString(),
                s.Tasks.Count(t => t.Status == SquadTaskStatus.Done), s.Tasks.Count,
                s.Tasks.Where(t => t.Status == SquadTaskStatus.Done).Sum(t => t.StoryPoints), s.Tasks.Sum(t => t.StoryPoints)))
            .OrderBy(s => s.SquadName).ThenBy(s => s.StartDate).ToList();
    }
}

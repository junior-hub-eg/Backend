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

    public Task<SquadWorkLink?> FindWorkLinkAsync(Guid linkId, CancellationToken cancellationToken) =>
        db.SquadWorkLinks.SingleOrDefaultAsync(l => l.Id == linkId, cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, string?>> GetGithubUsernamesAsync(IReadOnlyList<Guid> studentIds, CancellationToken cancellationToken) =>
        await db.Students.AsNoTracking().Where(s => studentIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.GithubUsername, cancellationToken);

    public async Task<IReadOnlyList<SquadLinkPerson>> GetSquadLinkPeopleAsync(Guid squadId, CancellationToken cancellationToken)
    {
        var rows = await (
            from m in db.SquadMembers.AsNoTracking()
            where m.SquadId == squadId
            join st in db.Students on m.StudentId equals st.Id
            join u in db.Users on st.Id equals u.Id
            select new { m.StudentId, u.FullName, st.PhotoUrl, m.Role, m.JoinedUtc, m.LeftUtc, st.GithubUsername, st.FigmaEmail })
            .ToListAsync(cancellationToken);
        return rows.GroupBy(r => r.StudentId)
            .Select(g => g.OrderByDescending(r => r.LeftUtc == null).ThenByDescending(r => r.JoinedUtc).First())
            .OrderBy(r => r.LeftUtc != null).ThenBy(r => r.JoinedUtc)
            .Select(r => new SquadLinkPerson(r.StudentId, r.FullName, r.PhotoUrl, r.Role, r.LeftUtc == null, r.GithubUsername, r.FigmaEmail))
            .ToList();
    }

    public async Task<IReadOnlyDictionary<Guid, int>> GetTotalXpAsync(IReadOnlyList<Guid> studentIds, CancellationToken cancellationToken) =>
        await db.Students.AsNoTracking().Where(s => studentIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.TotalXp, cancellationToken);

    public async Task<IReadOnlyList<OpenSquadInfo>> GetOpenSquadsAsync(Guid schoolId, TrackLevel level, CancellationToken cancellationToken)
    {
        var squads = await db.Squads.AsNoTracking()
            .Where(s => s.SchoolId == schoolId && s.Level == level && s.ProjectStatus == ProjectStatus.InProgress && s.ProjectRevealedUtc == null)
            .Select(s => new { s.Id, s.Seats, Roles = s.Members.Where(m => m.LeftUtc == null).Select(m => m.Role).ToList() })
            .ToListAsync(cancellationToken);
        return squads.Select(s => new OpenSquadInfo(s.Id, s.Roles, s.Seats)).ToList();
    }

    public async Task<IReadOnlyList<string>> GetSquadNamesAsync(Guid schoolId, CancellationToken cancellationToken) =>
        await db.Squads.AsNoTracking().Where(s => s.SchoolId == schoolId).Select(s => s.Name).ToListAsync(cancellationToken);

    public async Task<Guid?> GetAnySchoolIdAsync(CancellationToken cancellationToken) =>
        await db.Schools.AsNoTracking().OrderBy(s => s.Name).Select(s => (Guid?)s.Id).FirstOrDefaultAsync(cancellationToken);

    public Task<Squad?> GetSquadEntityAsync(Guid squadId, CancellationToken cancellationToken) =>
        db.Squads.SingleOrDefaultAsync(s => s.Id == squadId, cancellationToken);

    public async Task<IReadOnlyList<SquadMember>> GetCurrentMembersAsync(Guid squadId, CancellationToken cancellationToken) =>
        await db.SquadMembers.Where(m => m.SquadId == squadId && m.LeftUtc == null).ToListAsync(cancellationToken);

    public Task<Sprint?> GetActiveSprintEntityAsync(Guid squadId, CancellationToken cancellationToken) =>
        db.Sprints.SingleOrDefaultAsync(s => s.SquadId == squadId && s.Status == SprintStatus.Active, cancellationToken);

    public async Task<IReadOnlyList<SquadReviewInfo>> GetReviewsAsync(Guid squadId, CancellationToken cancellationToken) =>
        await db.SquadReviews.AsNoTracking().Where(r => r.SquadId == squadId).OrderByDescending(r => r.CreatedUtc)
            .Join(db.Mentors, r => r.MentorId, m => m.Id, (r, m) => new SquadReviewInfo(r.Decision, r.Feedback, m.FullName, r.CreatedUtc))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Guid>> GetMonitoredSquadIdsAsync(Guid mentorId, CancellationToken cancellationToken) =>
        await db.Squads.AsNoTracking().Where(s => s.MonitorId == mentorId)
            .OrderBy(s => s.ProjectStatus == ProjectStatus.InReview ? 0 : s.ProjectStatus == ProjectStatus.InProgress ? 1 : 2).ThenBy(s => s.Name)
            .Select(s => s.Id).ToListAsync(cancellationToken);

    public async Task<Guid?> GetLastCompletedSquadIdAsync(Guid studentId, CancellationToken cancellationToken) =>
        await db.SquadMembers.AsNoTracking().Where(m => m.StudentId == studentId && m.LeftUtc != null)
            .OrderByDescending(m => m.LeftUtc).Select(m => (Guid?)m.SquadId).FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<ChatMessageInfo>> GetChatMessagesAsync(
        Guid squadId, Guid me, Guid? with, DateTime? before, int take, CancellationToken cancellationToken) =>
        await Chat(squadId, me, with)
            .Where(m => before == null || m.SentUtc < before)
            .OrderByDescending(m => m.SentUtc)
            .Take(take)
            .Select(m => new ChatMessageInfo(m.Id, m.SenderId, m.RecipientId, m.Body, m.SentUtc))
            .ToListAsync(cancellationToken);

    public async Task<ChatSummaryInfo> GetChatSummaryAsync(Guid squadId, Guid me, Guid? with, CancellationToken cancellationToken)
    {
        var partner = with ?? Guid.Empty;
        var readUntil = await db.SquadChatReads.AsNoTracking()
            .Where(r => r.SquadId == squadId && r.ReaderId == me && r.PartnerId == partner)
            .MaxAsync(r => (DateTime?)r.LastReadUtc, cancellationToken);
        var unread = await Chat(squadId, me, with)
            .CountAsync(m => m.SenderId != me && (readUntil == null || m.SentUtc > readUntil), cancellationToken);
        var last = await Chat(squadId, me, with)
            .OrderByDescending(m => m.SentUtc)
            .Select(m => new ChatMessageInfo(m.Id, m.SenderId, m.RecipientId, m.Body, m.SentUtc))
            .FirstOrDefaultAsync(cancellationToken);
        return new ChatSummaryInfo(unread, last);
    }

    // Two pages marking the same chat read at once can leave two rows; the newest one is used.
    public Task<SquadChatRead?> GetChatReadAsync(Guid squadId, Guid readerId, Guid partnerId, CancellationToken cancellationToken) =>
        db.SquadChatReads.Where(r => r.SquadId == squadId && r.ReaderId == readerId && r.PartnerId == partnerId)
            .OrderByDescending(r => r.LastReadUtc).FirstOrDefaultAsync(cancellationToken);

    /// <summary>The group chat (no recipient) or the private chat between the two people.</summary>
    private IQueryable<SquadChatMessage> Chat(Guid squadId, Guid me, Guid? with) =>
        with is { } other
            ? db.SquadChatMessages.AsNoTracking().Where(m => m.SquadId == squadId
                && ((m.SenderId == me && m.RecipientId == other) || (m.SenderId == other && m.RecipientId == me)))
            : db.SquadChatMessages.AsNoTracking().Where(m => m.SquadId == squadId && m.RecipientId == null);

    public void Add(SquadChatMessage message) => db.SquadChatMessages.Add(message);
    public void Add(SquadChatRead read) => db.SquadChatReads.Add(read);

    public void Add(SquadReview review) => db.SquadReviews.Add(review);
    public void Add(Squad squad) => db.Squads.Add(squad);
    public void Add(Sprint sprint) => db.Sprints.Add(sprint);
    public void Add(SquadMember member) => db.SquadMembers.Add(member);
    public void Add(SquadTask task) => db.SquadTasks.Add(task);
    public void Add(SquadWorkLink link) => db.SquadWorkLinks.Add(link);

    public void Remove(SquadWorkLink link) => db.SquadWorkLinks.Remove(link);
    public Task<Squad?> GetSquadByNameAsync(
    Guid? schoolId,
    string name,
    CancellationToken cancellationToken) =>
    db.Squads.SingleOrDefaultAsync(
        s => (schoolId == null || s.SchoolId == schoolId) && s.Name == name,
        cancellationToken);

    public Task<SquadMember?> GetCurrentMemberByStudentIdAsync(
        Guid studentId,
        CancellationToken cancellationToken) =>
        db.SquadMembers.SingleOrDefaultAsync(
            m => m.StudentId == studentId && m.LeftUtc == null,
            cancellationToken);

    public async Task<SquadInfo?> GetSquadAsync(Guid studentId, CancellationToken cancellationToken)
    {
        var squadId = await db.SquadMembers.AsNoTracking()
            .Where(m => m.StudentId == studentId && m.LeftUtc == null)
            .Select(m => (Guid?)m.SquadId)
            .SingleOrDefaultAsync(cancellationToken);
        return squadId is { } id ? await GetSquadByIdAsync(id, cancellationToken) : null;
    }

    public async Task<SquadInfo?> GetSquadByIdAsync(Guid squadId, CancellationToken cancellationToken)
    {
        var squad = await db.Squads.AsNoTracking()
            .Where(s => s.Id == squadId)
            .Select(s => new { s.Id, s.SchoolId, s.Name, s.ProjectTitle, s.ProjectDescription, s.MonitorId, s.Level, s.ProjectStatus, s.ProjectRevealedUtc, s.Seats, s.ProjectId })
            .SingleOrDefaultAsync(cancellationToken);
        if (squad is null) return null;

        // The current members; after completion, the members who did the project.
        var current = await db.SquadMembers.AnyAsync(m => m.SquadId == squad.Id && m.LeftUtc == null, cancellationToken);
        var members = await db.SquadMembers.AsNoTracking()
            .Where(m => m.SquadId == squad.Id && (m.LeftUtc == null || !current))
            .OrderBy(m => m.JoinedUtc).ThenBy(m => m.Student.User.FullName)
            .Select(m => new SquadMemberInfo(m.StudentId, m.Student.User.FullName, m.Student.PhotoUrl, m.Role, m.SubmittedUtc))
            .ToListAsync(cancellationToken);

        var monitor = squad.MonitorId is { } monitorId
            ? await db.Mentors.AsNoTracking().Where(x => x.Id == monitorId)
                .Select(x => new SquadMonitorInfo(x.Id, x.FullName, x.Title, x.Track.Code, x.PhotoUrl))
                .SingleOrDefaultAsync(cancellationToken)
            : null;

        var catalogProject = squad.ProjectId is { } projectId
            ? await db.Projects.AsNoTracking().Include(p => p.Links).SingleOrDefaultAsync(p => p.Id == projectId, cancellationToken)
            : null;
        var project = catalogProject is null
            ? null
            : new SquadProjectInfo(catalogProject.Id, catalogProject.LogoUrl, catalogProject.DurationWeeks, ProjectLinkDto.From(catalogProject.Links));

        return new SquadInfo(squad.Id, squad.SchoolId, squad.Name, squad.ProjectTitle, squad.ProjectDescription, members, monitor,
            squad.Level, squad.ProjectStatus, squad.ProjectRevealedUtc, squad.Seats, project);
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
            .Select(t => new SprintTaskInfo(t.Id, t.Title, t.Status, t.StoryPoints, t.AssigneeStudentId,
                t.DueUtc, t.ExtensionUsed, t.EvidenceUrl, t.EvidenceImagePath, t.ReturnComment, t.Description, t.BlockedReason, t.BlockedUtc))
            .ToListAsync(cancellationToken);

        return new SprintInfo(sprint.Id, sprint.Name, sprint.StartDate, sprint.EndDate, tasks);
    }

    public Task<SquadTask?> FindTaskAsync(Guid taskId, CancellationToken cancellationToken) =>
        db.SquadTasks.SingleOrDefaultAsync(t => t.Id == taskId, cancellationToken);

    public async Task<Guid?> GetTaskSquadIdAsync(Guid taskId, CancellationToken cancellationToken) =>
        await db.SquadTasks.AsNoTracking().Where(t => t.Id == taskId)
            .Join(db.Sprints, t => t.SprintId, s => s.Id, (t, s) => (Guid?)s.SquadId)
            .SingleOrDefaultAsync(cancellationToken);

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
        // Only squads working in a sprint now: completed projects leave the board.
        var squads = await db.Squads.AsNoTracking()
            .Where(s => s.SchoolId == schoolId && s.Sprints.Any(p => p.Status == SprintStatus.Active))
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

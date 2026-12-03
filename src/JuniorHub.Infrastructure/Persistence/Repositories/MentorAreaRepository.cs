using JuniorHub.Application.MentorArea;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;
using JuniorHub.Domain.Mentorship;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

/// <summary>The mentor area (26 Oct 2026): a mentor monitors a few squads, so each read loads their rows at once.</summary>
internal sealed class MentorAreaRepository(JuniorHubDbContext db) : IMentorAreaRepository
{
    public Task<IReadOnlyList<SquadSnapshot>> GetSquadsAsync(Guid mentorId, Guid? onlySquadId, CancellationToken cancellationToken) =>
        LoadSquadsAsync(mentorId, onlySquadId, cancellationToken);

    public async Task<SquadSnapshot?> GetSquadAsync(Guid squadId, CancellationToken cancellationToken)
    {
        var (exists, monitorId) = await GetMonitorAsync(squadId, cancellationToken);
        return exists ? (await LoadSquadsAsync(monitorId, squadId, cancellationToken)).SingleOrDefault() : null;
    }

    /// <summary>The mentor's squads; with no mentor (an admin reading one squad), the squad whatever its monitor.</summary>
    private async Task<IReadOnlyList<SquadSnapshot>> LoadSquadsAsync(Guid? mentorId, Guid? onlySquadId, CancellationToken cancellationToken)
    {
        var squads = await db.Squads.AsNoTracking()
            .Where(s => (mentorId == null || s.MonitorId == mentorId) && (onlySquadId == null || s.Id == onlySquadId))
            .Select(s => new { s.Id, s.Name, s.ProjectTitle, s.ProjectDescription, s.Level, s.ProjectStatus, s.CompletedUtc, s.ProjectRevealedUtc, s.Goals, s.TechStack, s.AtRiskSinceUtc, s.RiskReasons })
            .ToListAsync(cancellationToken);
        if (squads.Count == 0) return [];
        var ids = squads.Select(s => s.Id).ToList();
        var monitorName = mentorId is { } id ? await GetMentorNameAsync(id, cancellationToken) : null;

        // The current members; after completion, the members who did the project.
        var memberRows = await db.SquadMembers.AsNoTracking().Where(m => ids.Contains(m.SquadId))
            .OrderBy(m => m.JoinedUtc).ThenBy(m => m.Student.User.FullName)
            .Select(m => new
            {
                m.SquadId, m.StudentId, m.Student.User.FullName, m.Student.PhotoUrl, m.Role, m.JoinedUtc, m.SubmittedUtc, m.LeftUtc,
                m.Student.User.LastLoginUtc,
            })
            .ToListAsync(cancellationToken);
        var sprintRows = await db.Sprints.AsNoTracking().Where(s => ids.Contains(s.SquadId))
            .Select(s => new { s.Id, s.SquadId, s.Name, s.StartDate, s.EndDate, s.Status }).ToListAsync(cancellationToken);
        var sprintIds = sprintRows.Select(s => s.Id).ToList();
        var taskRows = await db.SquadTasks.AsNoTracking().Where(t => sprintIds.Contains(t.SprintId)).OrderBy(t => t.SortOrder)
            .Select(t => new { t.SprintId, t.Id, t.Title, t.Status, t.StoryPoints, t.AssigneeStudentId, t.UpdatedUtc, t.CompletedUtc, t.DueUtc, t.ExtensionUsed, t.EvidenceUrl, t.EvidenceImagePath, t.ReturnComment, t.Description, t.BlockedReason, t.BlockedUtc })
            .ToListAsync(cancellationToken);
        var links = await db.SquadWorkLinks.AsNoTracking().Where(l => ids.Contains(l.SquadId))
            .Select(l => new { l.SquadId, Link = new LinkSnapshot(l.Id, l.StudentId, l.Kind, l.Url, l.UpdatedUtc, l.CheckStatus, l.CheckedUtc) })
            .ToListAsync(cancellationToken);
        var reviews = await db.SquadReviews.AsNoTracking().Where(r => ids.Contains(r.SquadId)).OrderBy(r => r.CreatedUtc)
            .Select(r => new { r.SquadId, r.Round, r.Decision, r.Feedback, r.AverageScore, r.CreatedUtc, r.SubmittedUtc })
            .ToListAsync(cancellationToken);
        var delays = await db.SquadDelays.AsNoTracking().Where(d => ids.Contains(d.SquadId))
            .Select(d => new { d.SquadId, Delay = new DelaySnapshot(d.Id, d.SprintId, d.Reason, d.Note, d.CreatedUtc) })
            .ToListAsync(cancellationToken);
        var deliverables = await db.ProjectDeliverables.AsNoTracking().Where(d => ids.Contains(d.SquadId)).OrderBy(d => d.SortOrder)
            .Select(d => new { d.SquadId, Item = new DeliverableSnapshot(d.Title, d.Status) }).ToListAsync(cancellationToken);
        var changes = await db.SprintDateChangeRequests.AsNoTracking().Where(c => ids.Contains(c.SquadId) && c.Status == RequestStatus.Pending)
            .Select(c => new { c.SquadId, Change = new DateChangeSnapshot(c.Id, c.CurrentEndDate, c.ProposedEndDate, c.Reason, c.CreatedUtc) })
            .ToListAsync(cancellationToken);

        // The group chat: what students wrote after the monitor last read or wrote, and each student's last message.
        // Two pages marking the chat read at once can leave two rows: the latest counts.
        // The squads' conversations of the one chat (27 Oct 2026).
        var squadOf = await db.Conversations.AsNoTracking().Where(c => c.SquadId != null && ids.Contains(c.SquadId.Value))
            .ToDictionaryAsync(c => c.Id, c => c.SquadId!.Value, cancellationToken);
        var conversationIds = squadOf.Keys.ToList();
        var reads = (await db.ConversationMembers.AsNoTracking()
                .Where(m => conversationIds.Contains(m.ConversationId) && m.UserId == mentorId && m.LastReadUtc != null)
                .Select(m => new { m.ConversationId, m.LastReadUtc }).ToListAsync(cancellationToken))
            .ToDictionary(r => squadOf[r.ConversationId], r => r.LastReadUtc!.Value);
        var chat = (await db.ChatMessages.AsNoTracking().Where(m => conversationIds.Contains(m.ConversationId) && m.DeletedUtc == null)
                .GroupBy(m => new { m.ConversationId, m.SenderId })
                .Select(g => new { g.Key.ConversationId, g.Key.SenderId, Last = g.Max(m => m.CreatedUtc) })
                .ToListAsync(cancellationToken))
            .Select(g => new { SquadId = squadOf[g.ConversationId], g.SenderId, g.Last }).ToList();
        var recent = (await db.ChatMessages.AsNoTracking()
                .Where(m => conversationIds.Contains(m.ConversationId) && m.SenderId != mentorId && m.DeletedUtc == null)
                .Select(m => new { m.ConversationId, m.CreatedUtc })
                .ToListAsync(cancellationToken))
            .Select(m => new { SquadId = squadOf[m.ConversationId], SentUtc = m.CreatedUtc }).ToList();

        return squads.Select(s =>
        {
            // The current members; after completion, the members who did the project (not those who left before the
            // end), once each with their last role (3 Dec 2026).
            var members = memberRows.Where(m => m.SquadId == s.Id
                    && (m.LeftUtc == null || (s.CompletedUtc is { } done && m.LeftUtc >= done)))
                .GroupBy(m => m.StudentId).Select(g => g.OrderByDescending(m => m.JoinedUtc).First()).OrderBy(m => m.JoinedUtc)
                .Select(m => new MemberSnapshot(m.StudentId, m.FullName, m.PhotoUrl, m.Role, m.JoinedUtc, m.SubmittedUtc, m.LastLoginUtc)).ToList();
            var sprints = sprintRows.Where(x => x.SquadId == s.Id).OrderBy(x => x.StartDate)
                .Select(x => new SprintSnapshot(x.Id, x.Name, x.StartDate, x.EndDate, x.Status,
                    taskRows.Where(t => t.SprintId == x.Id)
                        .Select(t => new TaskSnapshot(t.Id, t.Title, t.Status, t.StoryPoints, t.AssigneeStudentId, t.UpdatedUtc, t.CompletedUtc,
                            t.DueUtc, t.ExtensionUsed, t.EvidenceUrl, t.EvidenceImagePath, t.ReturnComment, t.Description, t.BlockedReason, t.BlockedUtc)).ToList()))
                .ToList();

            var mine = chat.Where(c => c.SquadId == s.Id).ToList();
            var monitorLast = mine.Where(c => c.SenderId == mentorId).Max(c => (DateTime?)c.Last);
            var readUntil = new[] { reads.TryGetValue(s.Id, out var read) ? read : (DateTime?)null, monitorLast }.Max();
            var fromStudents = recent.Where(m => m.SquadId == s.Id).ToList();
            var snapshot = new ChatSnapshot(
                fromStudents.Count(m => readUntil == null || m.SentUtc > readUntil),
                fromStudents.Max(m => (DateTime?)m.SentUtc),
                mine.Where(c => c.SenderId != mentorId).ToDictionary(c => c.SenderId, c => c.Last));

            return new SquadSnapshot(
                s.Id, s.Name, s.ProjectTitle, s.ProjectDescription, s.Level, s.ProjectStatus, s.CompletedUtc, s.ProjectRevealedUtc, s.Goals, s.TechStack,
                monitorName, members, sprints,
                links.Where(l => l.SquadId == s.Id).Select(l => l.Link).ToList(),
                reviews.Where(r => r.SquadId == s.Id).Select(r => new ReviewSnapshot(r.Round, r.Decision, r.Feedback, r.AverageScore, r.CreatedUtc, r.SubmittedUtc)).ToList(),
                delays.Where(d => d.SquadId == s.Id).Select(d => d.Delay).ToList(),
                deliverables.Where(d => d.SquadId == s.Id).Select(d => d.Item).ToList(),
                changes.Where(c => c.SquadId == s.Id).Select(c => c.Change).FirstOrDefault(),
                snapshot, s.AtRiskSinceUtc, s.RiskReasons);
        }).ToList();
    }

    public async Task<(bool Exists, Guid? MonitorId)> GetMonitorAsync(Guid squadId, CancellationToken cancellationToken)
    {
        var row = await db.Squads.AsNoTracking().Where(s => s.Id == squadId).Select(s => new { s.MonitorId }).SingleOrDefaultAsync(cancellationToken);
        return row is null ? (false, null) : (true, row.MonitorId);
    }

    public async Task<IReadOnlyList<StudentReview>> GetStudentReviewsAsync(Guid squadId, int? round, CancellationToken cancellationToken) =>
        await db.StudentReviews.Where(r => r.SquadId == squadId && (round == null || r.Round == round)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<StudentReview>> GetMentorStudentReviewsAsync(Guid mentorId, CancellationToken cancellationToken) =>
        await db.StudentReviews.AsNoTracking().Where(r => r.MentorId == mentorId).ToListAsync(cancellationToken);

    public Task<SquadReviewDraft?> GetDraftAsync(Guid squadId, Guid mentorId, CancellationToken cancellationToken) =>
        db.SquadReviewDrafts.SingleOrDefaultAsync(d => d.SquadId == squadId && d.MentorId == mentorId, cancellationToken);

    public async Task<IReadOnlyList<SquadReviewDraft>> GetDraftsAsync(Guid mentorId, CancellationToken cancellationToken) =>
        await db.SquadReviewDrafts.AsNoTracking().Where(d => d.MentorId == mentorId).ToListAsync(cancellationToken);

    public Task<Sprint?> GetActiveSprintAsync(Guid squadId, CancellationToken cancellationToken) =>
        db.Sprints.FirstOrDefaultAsync(s => s.SquadId == squadId && s.Status == SprintStatus.Active, cancellationToken);

    public Task<Sprint?> GetSprintAsync(Guid sprintId, CancellationToken cancellationToken) =>
        db.Sprints.SingleOrDefaultAsync(s => s.Id == sprintId, cancellationToken);

    public async Task<IReadOnlyList<SquadWorkLink>> GetLinksAsync(Guid squadId, CancellationToken cancellationToken) =>
        await db.SquadWorkLinks.Where(l => l.SquadId == squadId).ToListAsync(cancellationToken);

    public Task<SprintDateChangeRequest?> GetDateChangeAsync(Guid id, CancellationToken cancellationToken) =>
        db.SprintDateChangeRequests.SingleOrDefaultAsync(c => c.Id == id, cancellationToken);

    public async Task<IReadOnlyList<DateChangeRowDto>> GetDateChangesAsync(RequestStatus? status, CancellationToken cancellationToken) =>
        await db.SprintDateChangeRequests.AsNoTracking()
            .Where(c => status == null || c.Status == status)
            .OrderByDescending(c => c.CreatedUtc)
            .Select(c => new DateChangeRowDto(
                c.Id, c.SquadId, db.Squads.Where(s => s.Id == c.SquadId).Select(s => s.Name).First(),
                c.MentorId, db.Mentors.Where(m => m.Id == c.MentorId).Select(m => m.FullName).First(),
                db.Sprints.Where(s => s.Id == c.SprintId).Select(s => s.Name).First(),
                c.CurrentEndDate, c.ProposedEndDate, c.Reason, c.Status.ToString(), c.CreatedUtc, c.DecidedUtc, c.DecisionNote))
            .ToListAsync(cancellationToken);

    public Task<MentorReport?> GetReportAsync(Guid id, CancellationToken cancellationToken) =>
        db.MentorReports.SingleOrDefaultAsync(r => r.Id == id, cancellationToken);

    public async Task<IReadOnlyList<MentorReportDto>> GetReportsAsync(Guid? mentorId, bool? answered, CancellationToken cancellationToken) =>
        await Reports(db.MentorReports.AsNoTracking()
                .Where(r => (mentorId == null || r.MentorId == mentorId) && (answered == null || (r.RepliedUtc != null) == answered))
                .OrderByDescending(r => r.CreatedUtc))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<MentorReportDto>> GetAnsweredReportsAsync(Guid mentorId, DateTime sinceUtc, CancellationToken cancellationToken) =>
        await Reports(db.MentorReports.AsNoTracking().Where(r => r.MentorId == mentorId && r.RepliedUtc >= sinceUtc).OrderByDescending(r => r.RepliedUtc))
            .ToListAsync(cancellationToken);

    private IQueryable<MentorReportDto> Reports(IQueryable<MentorReport> reports) =>
        reports.Select(r => new MentorReportDto(
            r.Id, r.MentorId, db.Mentors.Where(m => m.Id == r.MentorId).Select(m => m.FullName).First(),
            r.SquadId, db.Squads.Where(s => s.Id == r.SquadId).Select(s => s.Name).FirstOrDefault(),
            r.StudentId, db.Students.Where(s => s.Id == r.StudentId).Select(s => s.User.FullName).FirstOrDefault(),
            r.Category.ToString(), r.Message, r.CreatedUtc, r.RepliedUtc != null ? "Answered" : "Open", r.AdminReply, r.RepliedUtc));

    public async Task<IReadOnlyList<Guid>> GetCurrentMemberIdsAsync(Guid squadId, CancellationToken cancellationToken) =>
        await db.SquadMembers.AsNoTracking().Where(m => m.SquadId == squadId && m.LeftUtc == null).Select(m => m.StudentId).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<SessionSnapshot>> GetSessionsAsync(Guid mentorId, DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken) =>
        await db.MentorSessions.AsNoTracking()
            .Where(s => s.MentorId == mentorId && s.CancelledUtc == null && s.StartsUtc >= fromUtc && s.StartsUtc < toUtc)
            .OrderBy(s => s.StartsUtc)
            .Select(s => new SessionSnapshot(s.Id, s.StudentId, db.Students.Where(x => x.Id == s.StudentId).Select(x => x.User.FullName).First(), s.Type, s.StartsUtc))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<PersonRefDto>> GetMenteesAsync(Guid mentorId, CancellationToken cancellationToken) =>
        await db.MentorAssignments.AsNoTracking().Where(a => a.MentorId == mentorId && a.EndedUtc == null)
            .Join(db.Students, a => a.StudentId, s => s.Id, (a, s) => new PersonRefDto(s.Id, s.User.FullName, s.PhotoUrl))
            .Distinct()
            .ToListAsync(cancellationToken);

    public Task<string?> GetMentorNameAsync(Guid mentorId, CancellationToken cancellationToken) =>
        db.Mentors.AsNoTracking().Where(m => m.Id == mentorId).Select(m => m.FullName).SingleOrDefaultAsync(cancellationToken);

    public void Add(object entity) => db.Add(entity);
}

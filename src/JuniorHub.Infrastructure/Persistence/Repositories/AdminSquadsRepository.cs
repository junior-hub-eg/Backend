using JuniorHub.Application.Admin;
using JuniorHub.Application.Chat;
using JuniorHub.Application.Interns;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

internal sealed class AdminSquadsRepository(JuniorHubDbContext db, IChatLinkSigner signer, TimeProvider clock) : IAdminSquadsRepository
{
    public async Task<AdminSquadFullDto?> GetSquadDetailAsync(Guid squadId, CancellationToken cancellationToken)
    {
        var squad = await db.Squads.AsNoTracking().Where(s => s.Id == squadId)
            .Select(s => new
            {
                s.Id, s.Name, s.ProjectTitle, s.ProjectDescription, s.Level, s.ProjectStatus, s.Seats, s.MonitorId,
                s.ProjectRevealedUtc, s.CompletedUtc, s.AtRiskSinceUtc, s.RiskReasons,
            })
            .SingleOrDefaultAsync(cancellationToken);
        if (squad is null) return null;

        // The current members; once the project is completed, the members who did it (3 Dec 2026), once each.
        var completedUtc = squad.CompletedUtc;
        var members = (await (
            from m in db.SquadMembers.AsNoTracking()
            where m.SquadId == squadId && (m.LeftUtc == null || (completedUtc != null && m.LeftUtc >= completedUtc))
            join st in db.Students on m.StudentId equals st.Id
            join u in db.Users on st.Id equals u.Id
            orderby m.JoinedUtc
            select new { m.StudentId, u.FullName, st.PhotoUrl, m.Role, m.JoinedUtc, m.SubmittedUtc, st.TotalXp, st.LastActiveDate })
            .ToListAsync(cancellationToken))
            .GroupBy(m => m.StudentId).Select(g => g.OrderByDescending(m => m.JoinedUtc).First()).OrderBy(m => m.JoinedUtc).ToList();

        var sprints = await db.Sprints.AsNoTracking().Where(p => p.SquadId == squadId).OrderBy(p => p.StartDate)
            .Select(p => new { p.Id, p.Name, p.StartDate, p.EndDate, p.Status })
            .ToListAsync(cancellationToken);
        var sprintIds = sprints.Select(p => p.Id).ToList();
        var tasks = await db.SquadTasks.AsNoTracking().Where(t => sprintIds.Contains(t.SprintId))
            .Select(t => new { t.Id, t.SprintId, t.AssigneeStudentId, t.Status, t.StoryPoints, t.Title, t.Description, t.SortOrder, t.UpdatedUtc, t.CompletedUtc, t.DueUtc, t.ExtensionUsed, t.EvidenceUrl, t.EvidenceImagePath, t.ReturnComment, t.BlockedReason, t.BlockedUtc })
            .ToListAsync(cancellationToken);

        AdminPersonDto? monitor = null;
        if (squad.MonitorId is { } monitorId)
            monitor = await db.Mentors.AsNoTracking().Where(m => m.Id == monitorId)
                .Select(m => new AdminPersonDto(m.Id, m.FullName, m.PhotoUrl)).SingleOrDefaultAsync(cancellationToken);

        var useCases = await GetUseCasesAsync(squadId, cancellationToken);

        var activeSprint = sprints.FirstOrDefault(p => p.Status == SprintStatus.Active);
        var activeTasks = tasks.Where(t => t.SprintId == activeSprint?.Id).ToList();
        var boardSprint = activeSprint ?? sprints.LastOrDefault();
        var names = members.ToDictionary(m => m.StudentId, m => m.FullName);
        var now = clock.GetUtcNow().UtcDateTime;
        var today = DateOnly.FromDateTime(now);
        var board = tasks.Where(t => t.SprintId == boardSprint?.Id).OrderBy(t => t.SortOrder)
            .Select(t =>
            {
                DateOnly? due = t.DueUtc is { } d ? DateOnly.FromDateTime(d) : null;
                var late = t.DueUtc is { } dueUtc && now > dueUtc && t.Status is SquadTaskStatus.ToDo or SquadTaskStatus.InProgress;
                return new AdminSquadTaskDto(t.Id, t.Title, t.Description, t.Status, t.StoryPoints, t.AssigneeStudentId,
                    t.AssigneeStudentId is { } a && names.TryGetValue(a, out var n) ? n : null, t.UpdatedUtc, t.CompletedUtc,
                    due, due is { } day ? day.DayNumber - today.DayNumber : null, late, late && !t.ExtensionUsed, t.ExtensionUsed,
                    t.EvidenceUrl, t.EvidenceImagePath is null ? null : TaskViews.EvidenceImageUrl(t.Id, signer, now), t.ReturnComment,
                    t.BlockedReason, t.BlockedUtc);
            })
            .ToList();
        var progress = squad.ProjectStatus == ProjectStatus.Completed
            ? 100m
            : Sprint.CalculateProgressPercent(activeTasks.Count(t => t.Status == SquadTaskStatus.Done), activeTasks.Count);

        var seatCounts = Squad.ParseSeats(squad.Seats);
        var seats = seatCounts.Select(s => new AdminSeatDto(s.Key, s.Value, members.Count(m => m.Role == s.Key))).ToList();

        return new AdminSquadFullDto(
            squad.Id, squad.Name, squad.ProjectTitle, squad.ProjectDescription, squad.Level,
            AdminRules.SquadStatus(squad.ProjectStatus, seatCounts.Count > 0, squad.ProjectRevealedUtc != null),
            monitor, progress, seats,
            members.Select(m =>
            {
                var mine = tasks.Where(t => t.AssigneeStudentId == m.StudentId).ToList();
                var done = mine.Count(t => t.Status == SquadTaskStatus.Done);
                return new AdminSquadMemberDto(m.StudentId, m.FullName, m.PhotoUrl, m.Role, m.JoinedUtc, m.SubmittedUtc,
                    done, mine.Count, Sprint.CalculateProgressPercent(done, mine.Count),
                    mine.Where(t => t.Status == SquadTaskStatus.Done).Sum(t => t.StoryPoints), m.TotalXp, m.LastActiveDate);
            }).ToList(),
            sprints.Select(p =>
            {
                var sprintTasks = tasks.Where(t => t.SprintId == p.Id).ToList();
                var done = sprintTasks.Count(t => t.Status == SquadTaskStatus.Done);
                return new AdminSprintDto(p.Id, p.Name, p.StartDate, p.EndDate, p.Status, done, sprintTasks.Count,
                    Sprint.CalculateProgressPercent(done, sprintTasks.Count));
            }).ToList(),
            useCases.Select(UseCaseDto.From).ToList(),
            squad.ProjectRevealedUtc, squad.CompletedUtc, board, squad.AtRiskSinceUtc, SquadRisk.Parse(squad.RiskReasons));
    }

    public Task<Squad?> FindSquadAsync(Guid squadId, CancellationToken cancellationToken) =>
        db.Squads.Include(s => s.Members.Where(m => m.LeftUtc == null)).SingleOrDefaultAsync(s => s.Id == squadId, cancellationToken);

    public Task<SquadMember?> FindCurrentMembershipAsync(Guid studentId, CancellationToken cancellationToken) =>
        db.SquadMembers.SingleOrDefaultAsync(m => m.StudentId == studentId && m.LeftUtc == null, cancellationToken);

    public Task<Sprint?> FindActiveSprintAsync(Guid squadId, CancellationToken cancellationToken) =>
        db.Sprints.Include(p => p.Tasks).FirstOrDefaultAsync(p => p.SquadId == squadId && p.Status == SprintStatus.Active, cancellationToken);

    public async Task<IReadOnlyList<SheetMember>> GetSheetMembersAsync(Guid squadId, CancellationToken cancellationToken) =>
        await (
            from m in db.SquadMembers.AsNoTracking()
            where m.SquadId == squadId && m.LeftUtc == null
            join u in db.Users on m.StudentId equals u.Id
            orderby m.JoinedUtc
            select new SheetMember(m.StudentId, u.FullName, u.Email, m.Role))
            .ToListAsync(cancellationToken);

    public Task<int> CountSprintsAsync(Guid squadId, CancellationToken cancellationToken) =>
        db.Sprints.CountAsync(p => p.SquadId == squadId, cancellationToken);

    public Task<ProjectUseCase?> FindUseCaseAsync(Guid useCaseId, CancellationToken cancellationToken) =>
        db.ProjectUseCases.SingleOrDefaultAsync(u => u.Id == useCaseId, cancellationToken);

    public async Task<IReadOnlyList<ProjectUseCase>> GetUseCasesAsync(Guid squadId, CancellationToken cancellationToken) =>
        await db.ProjectUseCases.AsNoTracking().Where(u => u.SquadId == squadId)
            .OrderBy(u => u.SortOrder).ThenBy(u => u.CreatedUtc).ToListAsync(cancellationToken);

    public Task<Guid?> FindStudentSchoolAsync(Guid studentId, CancellationToken cancellationToken) =>
        db.Students.Where(s => s.Id == studentId).Select(s => s.SchoolId).SingleOrDefaultAsync(cancellationToken);

    public Task<bool> StudentExistsAsync(Guid studentId, CancellationToken cancellationToken) =>
        db.Students.AnyAsync(s => s.Id == studentId, cancellationToken);

    public void Add(object entity) => db.Add(entity);

    public void Remove(object entity) => db.Remove(entity);

    public Task<SquadTask?> FindTaskAsync(Guid taskId, CancellationToken cancellationToken) =>
        db.SquadTasks.SingleOrDefaultAsync(t => t.Id == taskId, cancellationToken);

    public Task<Sprint?> FindSprintAsync(Guid sprintId, CancellationToken cancellationToken) =>
        db.Sprints.SingleOrDefaultAsync(p => p.Id == sprintId, cancellationToken);
}

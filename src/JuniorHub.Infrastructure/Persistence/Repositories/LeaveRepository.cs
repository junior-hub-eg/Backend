using JuniorHub.Application.Interns;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

internal sealed class LeaveRepository(JuniorHubDbContext db) : ILeaveRepository
{
    private const int Listed = 200;

    public void Add(LeaveRequest leave) => db.LeaveRequests.Add(leave);

    public Task<LeaveRequest?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        db.LeaveRequests.SingleOrDefaultAsync(l => l.Id == id, cancellationToken);

    public Task<bool> OverlapsAsync(Guid studentId, DateOnly start, DateOnly end, CancellationToken cancellationToken) =>
        db.LeaveRequests.AnyAsync(l => l.StudentId == studentId && (l.Status == LeaveStatus.Pending || l.Status == LeaveStatus.Approved)
            && l.StartDate <= end && l.EndDate >= start, cancellationToken);

    public async Task<IReadOnlyList<LeaveRow>> ListAsync(Guid? studentId, Guid? monitorId, CancellationToken cancellationToken) =>
        await (
            from l in db.LeaveRequests.AsNoTracking()
            join s in db.Squads on l.SquadId equals s.Id
            join u in db.Users on l.StudentId equals u.Id
            where (studentId == null || l.StudentId == studentId) && (monitorId == null || s.MonitorId == monitorId)
                && l.Status != LeaveStatus.Cancelled
            orderby l.CreatedUtc descending
            select new LeaveRow(l, s.Name, u.FullName))
            .Take(Listed)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<SquadTask>> GetOpenTasksAsync(Guid squadId, Guid studentId, CancellationToken cancellationToken) =>
        await db.SquadTasks
            .Where(t => t.AssigneeStudentId == studentId && (t.Status == SquadTaskStatus.ToDo || t.Status == SquadTaskStatus.InProgress)
                && db.Sprints.Any(s => s.Id == t.SprintId && s.SquadId == squadId))
            .ToListAsync(cancellationToken);
}

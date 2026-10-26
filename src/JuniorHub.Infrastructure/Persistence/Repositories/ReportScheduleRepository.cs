using JuniorHub.Application.Reports;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Platform;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

internal sealed class ReportScheduleRepository(JuniorHubDbContext db) : IReportScheduleRepository
{
    public Task<ReportSchedule?> GetAsync(Guid userId, CancellationToken cancellationToken) =>
        db.ReportSchedules.SingleOrDefaultAsync(s => s.UserId == userId, cancellationToken);

    public void Add(ReportSchedule schedule) => db.ReportSchedules.Add(schedule);

    public async Task<IReadOnlyList<ReportSchedule>> GetEnabledAsync(CancellationToken cancellationToken) =>
        await db.ReportSchedules.Where(s => s.Enabled).ToListAsync(cancellationToken);

    public Task<ReportRecipient?> GetRecipientAsync(Guid userId, CancellationToken cancellationToken) =>
        db.Users.AsNoTracking().Where(u => u.Id == userId)
            .Select(u => new ReportRecipient(u.Id, u.Email, u.FullName, u.Role, u.Status == UserStatus.Active))
            .SingleOrDefaultAsync(cancellationToken);
}

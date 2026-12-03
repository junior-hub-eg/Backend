using JuniorHub.Application.MentorArea;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

internal sealed class MonitorSquadLookup(JuniorHubDbContext db) : IMonitorSquadLookup
{
    public async Task<(bool Exists, Guid? MonitorId)> GetMonitorAsync(Guid squadId, CancellationToken cancellationToken)
    {
        var squad = await db.Squads.AsNoTracking().Where(s => s.Id == squadId).Select(s => new { s.MonitorId }).SingleOrDefaultAsync(cancellationToken);
        return (squad is not null, squad?.MonitorId);
    }

    public Task<Guid?> SquadOfTaskAsync(Guid taskId, CancellationToken cancellationToken) =>
        (from t in db.SquadTasks.AsNoTracking()
         where t.Id == taskId
         join s in db.Sprints on t.SprintId equals s.Id
         select (Guid?)s.SquadId).SingleOrDefaultAsync(cancellationToken);

    public Task<Guid?> SquadOfSprintAsync(Guid sprintId, CancellationToken cancellationToken) =>
        db.Sprints.AsNoTracking().Where(s => s.Id == sprintId).Select(s => (Guid?)s.SquadId).SingleOrDefaultAsync(cancellationToken);

    public Task<Guid?> SquadOfUseCaseAsync(Guid useCaseId, CancellationToken cancellationToken) =>
        db.ProjectUseCases.AsNoTracking().Where(u => u.Id == useCaseId).Select(u => (Guid?)u.SquadId).SingleOrDefaultAsync(cancellationToken);

    public Task<Guid?> SquadOfLinkAsync(Guid linkId, CancellationToken cancellationToken) =>
        db.SquadWorkLinks.AsNoTracking().Where(l => l.Id == linkId).Select(l => (Guid?)l.SquadId).SingleOrDefaultAsync(cancellationToken);
}

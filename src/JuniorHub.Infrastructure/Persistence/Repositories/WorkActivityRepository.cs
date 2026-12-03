using JuniorHub.Application.Interns;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

internal sealed class WorkActivityRepository(JuniorHubDbContext db) : IWorkActivityRepository
{
    public async Task<IReadOnlyList<SquadWorkLink>> FindLinksAsync(WorkLinkKind kind, string lowerText, CancellationToken cancellationToken) =>
        await db.SquadWorkLinks.AsNoTracking()
            .Where(l => l.Kind == kind && l.Url.ToLower().Contains(lowerText))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<string>> ActiveFigmaUrlsAsync(CancellationToken cancellationToken) =>
        await (
            from l in db.SquadWorkLinks.AsNoTracking()
            where l.Kind == WorkLinkKind.Figma
            join s in db.Squads on l.SquadId equals s.Id
            where s.ProjectStatus != ProjectStatus.Completed
            select l.Url)
            .Distinct()
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlySet<string>> ExistingIdsAsync(
        Guid squadId, WorkActivitySource source, IReadOnlyList<string> externalIds, CancellationToken cancellationToken) =>
        (await db.ProjectActivities.AsNoTracking()
            .Where(a => a.SquadId == squadId && a.Source == source && externalIds.Contains(a.ExternalId))
            .Select(a => a.ExternalId)
            .ToListAsync(cancellationToken)).ToHashSet();

    public void Add(ProjectActivity activity) => db.ProjectActivities.Add(activity);

    public async Task<IReadOnlyList<WorkActivityRow>> RecentAsync(Guid squadId, int take, CancellationToken cancellationToken) =>
        await (
            from a in db.ProjectActivities.AsNoTracking()
            where a.SquadId == squadId
            join u in db.Users on a.StudentId equals u.Id into users
            from u in users.DefaultIfEmpty()
            orderby a.OccurredUtc descending, a.CreatedUtc descending
            select new WorkActivityRow(a, u == null ? null : u.FullName))
            .Take(take)
            .ToListAsync(cancellationToken);

    public async Task<int> XpSinceAsync(Guid studentId, DateTime sinceUtc, CancellationToken cancellationToken) =>
        await db.ProjectActivities.AsNoTracking()
            .Where(a => a.StudentId == studentId && a.CreatedUtc >= sinceUtc)
            .SumAsync(a => a.XpAwarded, cancellationToken);
}
